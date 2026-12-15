# Headless runner: implementation plan

Goal: run games of The Low Age without Godot, as fast as `dotnet test`, to verify gameplay automatically. Acceptance
criteria: cover as many as possible of the manual verification steps written in the PRs (#6–#78 collected and
deduplicated below; every new PR adds its steps, see the "scenario coverage check" in CLAUDE.md's definition of done;
once the runner's scenario tests exist, that check targets them instead of this catalogue). Items the runner cannot cover are listed for review: either UI-only, or a piece
still to migrate into the core. Decisions taken on the open questions are in section 6; what the review of
2026-12-11 left open is in section 7.

## 1. Envisioned architecture

```
            ┌──────────────────────── in-process session (pure .NET) ───────────────────────┐
 scenario ─►│ Relay (server side): ordered event log, TurnCoordinator, initialization        │
 or save    │   (all peers initialized → InitializationCompletedEvent with seed and game id)  │
            │        ▲ requests                          │ every event, in order              │
            │        │                                   ▼                                    │
            │ Peer 1: Game(for player 1) + RecordingHost (IGameHost) + RecordingMapView       │
            │ Peer 2: Game(for player 2) + …                       each with its own queue     │
            └──────────────────────────────────────────────────────────────────────────────┘
                  ▲ LocalPlayer commands and queries (scenario steps, assertions, bot)
```

- **`runner/LowAgeRunner`** (new pure .NET project, references core and data; no Godot):
  - `Session`: the relay (ordered event log, `TurnCoordinator`, the initialization handshake) plus one `Peer` per
    player. A peer's requests go to the relay: `Game.EventRequested` and, until P3 routes them through it, the turn
    flow's own requests (`TurnFlow.PlanningPhaseEndRequested`/`PlanningPhaseEndResolved`/`ActionEndRequested`/
    `ActionEndResolved`, which `ClientGame` subscribes to separately). The relay works like `ServerGame`: it drops
    duplicate ids, appends the event to the log, delivers it to every peer's queue, then lets the coordinator react
    (what it raises is appended after it). Every peer applies the same order, the order a save records. Like the
    network, it serializes each event once and every peer (and the coordinator) gets its own deserialized copy, so no
    peer shares an object carried by an event (e.g. an ability focus) with another.
  - Delivery order: requests a peer raises while applying an event are relayed after that event. Over the network,
    the order of requests that different peers raise at the same time depends on timing; the relay uses a fixed
    order by default (peer order) and has a seeded mode that shuffles them and varies how many events a peer applies
    before its requests arrive (the headless counterpart of the replay tool's `-CheckLiveDelivery`).
  - `Peer`: a `Game` for one perspective (with its own `Player` objects until P1 moves defeat into the game), an
    event queue applied in order (the core version of `GameNode`'s queue, see P7), a `RecordingHost : IGameHost` and
    a `RecordingMapView : IMapView`. These record what the engine would show (placed, dropped, revealed, lost, …) so
    tests can assert on it.
  - `Scenario`: builds a session from the **gameplay test blueprint** (section 1.1), players and factions, a map
    written as a **text grid** (section 1.2), options and optional pre-placed entities (raised by the session as
    server-confirmed placements, so every peer and the save have them). It drives the game through each peer's
    `LocalPlayer` (place, build, move, attack, use abilities, end turn) and runs until a phase, an action or a
    condition.
  - `GameSnapshot` (core): the shared state of a game (turn, phase, actor in action, initiative, players, resources,
    research, entities with stats, behaviours, abilities and foci, occupation, high ground) and the per-perspective
    part (vision). Identities come from the event stream only (not locally generated ids such as income providers').
    The Godot replay tool uses it since milestone 3 (the app-side `GameStateSnapshot` is gone), so both replays write
    one format against one set of baselines.
  - **Consistency check** (built into the session): peers legitimately differ while a player's own plans are
    pending. The owner pays an activation's consumable cost and reserves the ability action, "working on", build
    helpers and "targeted by" marks when activating, the other peers when its execution arrives
    (`ActiveAbilityLifecycle`, `Target`/`Build` `IsReservedFor`); requeued focuses are re-reserved by their owner
    only; candidates, the tiles they occupy and the entity being placed exist only on their owner's peer. So the
    check compares the peers' shared snapshots (core `GameSnapshot`, like the replay tool's `--shared-snapshot`:
    during planning without the reservations of queued plans, never candidates or the entity being placed) at the
    sync points where no plan can be pending: right after `ActionPhaseStartedEvent` and after each
    `ActionEndedResponseEvent` (milestone 1; comparing a projection after every other event was dropped as not
    needed so far). Every "on both clients" step becomes an automatic check in every scenario.
  - `SaveReplay`: loads a `.save` and replays it for a perspective (one `Game`, requests dropped while loading), with
    the real content (`data/data.json`) and the save's options (P10). Its baseline tests bridged the transition and
    were removed in milestone 7; the bot games use it to replay their own saves.
  - `Bot` (milestone 5): picks random legal commands through `LocalPlayer` queries, only commands a human could issue
    (visible targets, own actors, their turn: P9, P11). It plays many seeded games on the **current real content**
    (`data/data.json`), so data-only changes that break the game are found. Invariants: no exceptions, peers
    consistent, a game's save replays to the same state, games make progress (turns advance, combat happens, the game
    ends: P11). "Replays to the same state" means equal shared snapshots at a sync point: rules guarded by "loading a
    saved game" (focus clean-up and requeues, passives) run differently while loading, and a live game has never
    been compared with its loaded replay.
  - Metrics: the core collects the game's statistics (P8) and raises a "metrics published" notification; a
    `RecordingHost` keeps them, so scenarios can assert on them.
- Tests live in `tests/core-tests/Runner/…` (the pure .NET test project, `LowAgeCoreTests`). One scenario test per verification item ID below (e.g. `C4_…`); the IDs are the
  acceptance checklist.

### 1.1 Gameplay test blueprint

Scenarios do not read the real content. They use a **gameplay test blueprint**: a copy of the data blueprint
generalized to the gameplay concepts the real content uses, kept in the tests (C#, built with `TestContent`) and
changed only when a concept changes. Changing details in `data/` (numbers, names, which unit has which ability) does
not break the scenarios, while the scenarios still prove the mechanics work. New concepts are added when content
needs them. The concepts, taken from the catalogue below:

- **Factions:** two test factions with different starting entities and starting bonuses (incl. a second consumable
  resource, like melee weapons); a faction resource with income effects that modify the player (like Faith →
  initiative); resources with limits and storage (like weapons stored as weapon storage); a key structure whose
  destruction loses the game.
- **Entities:** builder unit; melee unit; ranged unit; armoured and shielded actor; a size-2 unit; a multi-tile
  structure with walkable areas (rotatable, back side); a high-ground structure; an ascendable (incl. closing for
  enemies); a production structure building units into its walkable area; an income structure (cost, diminishing
  return); a structure with a helper limit; an entity without cost.
- **Abilities:** instant self-buff with a cooldown; instant with a non-consumable cost; targeted damage (flat,
  health-scaled, special damage types, bonus against an attribute); targeted heal; build with helpers and help
  efficiency; research (consumable and non-consumable cost) gating an ability and a build item; an ability that
  consumes the caster's action; passives: on-hit damage, aura (periodic search applying a behaviour), on-birth,
  on-build buildable; effects that silence (abilities disabled), block healing, destroy, apply behaviours, modify
  resources, and lose the game (like *All for One*).
- **Behaviours:** timed buff (phase, action and death durations, stat and flag changes, final effects); stackable
  debuff; non-stackable buff resetting its duration; damage interception; extra attack; income; high-ground buff;
  triggers (phase start like a spreading disease, origin destroyed, resource stockpile updated); conditions and
  filters; build placement validators (on a resource tile, near an entity).

The faction-specific steps of the catalogue (H11) map onto these concepts, e.g. *Manual Labour* → "a unit's ability
applies a buff to a structure every turn while working", *Menacing Presence* → aura.

The blueprint also needs what the core refers to by id: the high-ground tile (`TileId.HighGround`) and the
starting entities' buildable (`BehaviourId.Shared.StartingEntityBuildable`); data `HighGround` behaviours refer to
the shared high ground search by default (`EffectId.Shared.HighGroundSearch`, its apply effect and
`BehaviourId.Shared.HighGroundBuff`), so the blueprint has those too.

Built in milestone 2: `tests/core-tests/Runner/GameplayTestBlueprint.cs` (content, ids and `Scenario(startingEntities)` to start
both factions with other entities), checked by `GameplayTestBlueprintTests` (every referenced id exists, every
definition creates its core object for both factions, a game starts) and one smoke scenario per concept group
(`BlueprintSmokeScenarios`). Faction A (Revelators' id): leader (the game is lost when it dies; aura, heal, silence,
resources, a spreading plague), builder, fighter; material and weapons stored in the leader's stash. Faction B (UEE's
id): core (the game is lost when it is destroyed; research), builder, fighter; material and a faith-like morale. Further
entities: archer (targeted damage: flat with a bonus against armoured, health-scaled, a special damage type), brute
(size 2, armoured and shielded, interception), hall (multi-tile, walkable area, production), tower (high ground with a
closing ascendable path), mine (on a material tile, helper limit, income with a cost and diminishing return), shrine
(morale income), marker (no cost).

### 1.2 Maps

Maps are text grids, one character per tile (e.g. `.` grass, `^` mountains, `~` marsh, `s` scraps, `c` celestium,
digits for player start areas). The standard runner map is **20×20** with some terrain variance and start areas
close to each other, so random play reaches combat reliably. Scenarios may use smaller ad-hoc grids. The core reads
text grids into a `MapDefinition` (tiles and start areas, P4); the engine keeps reading its map images into the
same definition.

Start tiles are grass. A digit reserves a start area for that player: the bounding box of its tiles (scenarios). The
free start marker `*` forms square areas (`ToSquareRects` in `common`), assigned the way the `Creator` does it,
shuffled with the session's seed (the standard map, the bot). The session turns the definition into the same `MapCreatedEvent` the
server sends (size, tiles, a start area per player), so peers and saves see no difference.

## 2. Verification steps, deduplicated

Legend: **S** headless scenario (one game is enough) · **S+M** scenario checked on every peer through the relay ·
**R** headless save replay · **U** UI/view only (not coverable) · **T** tooling, editor or build (not coverable by the
runner) · **Pn** coverable once prerequisite *n* (section 3) is done. Mixed items list the coverable part and the UI
part.

### A. Session, startup and tooling
| ID | Step (source PRs) | Coverage |
|---|---|---|
| A1 | Project opens and builds, no missing scripts/autoloads, server export works (#6, #11, #15, #32, #53) | T |
| A2 | Godot-hosted tests run, no parallel-run issues (#6) | T |
| A3 | Data generator regenerates `data.json` without a diff; only `RealContentTests` notices content changes (#15, #73) | T (a test could regenerate and diff) |
| A4 | Lobby, two clients, DebugQuickStart, Settings screens, menus (#14, #15, #21, #32, #43) | U (network transport and menus) |
| A5 | A second game in the same session starts fresh, no carry-over (#14, #16, #17, #19, #80) | S for the core (sessions run many games per process), **P1**; app statics: U |
| A6 | The map loads (terrain, mountains, fog), pathfinding is ready right away (#52, #69) | S for map data; visuals and loading time: U |
| A7 | UI builds as before: panels, icons, pips, arrows, buffs, health and shield bars, entity panel stats, tile hover panel, flatten and movement/attack toggles, a validation message shown once (#17, #21, #22, #33) | U |
| A8 | Gameplay options (line of sight, same-team combat, deterministic initiative, research) are the starting player's, the same on every client and kept in the save; other settings stay each player's; older saves keep each player's own options (#89) | S+M (the options in `InitializationCompletedEvent`); the Settings and lobby screens: U |

### B. Saves and replay
| ID | Step | Coverage |
|---|---|---|
| B1 | Saves record game version and data hash; old saves load with a version note (#7, #18, #40, #86) | S (**P2** ✔: the save model is core); the note in the log and the menu's version: U |
| B2 | Saved events use stable type names without the assembly (#18) | S (serializer is core; unit-tested already) |
| B3 | Saves load and continue normally, reliably, including older saves ; no request is sent while a save loads, and the turn can be ended after loading (#8, #9, #11, #14, #16, #18, #32, #40, #84, #85, #86, #87) | R, **P2**, **P7**; continuing with every peer also needs the server side of loading (**P4**) |
| B4 | "Save and load: it replays identically" (most PRs) | R for every perspective, **P2**, **P7**, **P10** (the options the game was played with); plus S (a scenario saves its own event log and replays it, compared at a sync point, see section 1) |
| B5 | Reconnected players keep their resources and research after loading (#12, #13) | R (player identity by stable id); reconnecting in the lobby: U |
| B6 | The game auto-saves at the start of each planning phase (#7, #8, #86) | S once the save writer and when to save are core (**P2**) |
| B7 | Save replay tool classifies saves, saves folder unchanged (#8, #9, #21) | T (superseded by R) |

### C. Turn flow and multiplayer coordination
| ID | Step | Coverage |
|---|---|---|
| C1 | The first planning phase starts on its own after loading (#20, #54, #85, #87) | S+M (**P3** ✔, **P4** ✔: the game start and the session are core) |
| C2 | The planning phase ends only when every player pressed next turn; pressing again while waiting does nothing (#20, #75) | S+M |
| C3 | Overlapping candidates of two players are both cancelled and refunded; others are built (#20, #54) | S+M |
| C4 | Initiative: same queue on every client; higher first, ties alternate between players; actors building with their action and unfinished structures are left out; a buff ending at the action phase's start no longer counts; deterministic option (#20, #34, #48, #68) | S+M (randomness **P1**; the deterministic option **P10**) |
| C5 | Only the owner of the actor in action ends its action; next turn only for own actors; moving or attacking outside the actor's turn: "It is not your turn!"; acting with another player's entity: "Cannot execute actions for another player." ; a repeated end request ends the action only once (#20, #75, #82) | S (**P11** ✔: the core refuses another player's action); the messages: S; button state: U |
| C6 | Planning abilities execute on every client before the action phase; nothing waits forever for acknowledgements ; an execution whose source was destroyed before it arrived is still acknowledged (#20, #63, #66, #90) | S+M, incl. an execution whose source was destroyed before it arrived (`TurnFlowScenarios`) |
| C7 | A destroyed actor leaves the queue; if it was in action, its owner ends the action and the next actor starts ; an actor destroyed during the planning phase ends no action (#20, #34, #50, #71, #90) | S+M |
| C8 | A turn where no actor can act goes straight to the next planning phase (#48) | S |
| C9 | Turn and phase shown; camera jumps to own actor in action (#49, #75) | S for turn/phase values; display and camera: U |
| C10 | No visible input lag from the event queue (#10) | U |
| C11 | Identical resources, buffs, HP on every client after each action and phase (#10, and "on both clients" everywhere) | S+M (the consistency check) |

### D. Resources and research
| ID | Step | Coverage |
|---|---|---|
| D1 | Starting bonus per faction (Revelators 17 scraps + 4 melee weapons, UEE 17 scraps) (#19) | S (test factions' bonuses) (`ResourceAndResearchScenarios`) |
| D2 | Payments, refunds on cancel, "Not enough resources" (#17, #19, #30, #40, #41, #44, #56, #58) | S (`ResourceAndResearchScenarios`) |
| D3 | Income each planning phase (cost, diminishing return), stops with the provider; "Currently paid" (#17, #19, #29, #39, #44, #48, #49, #66, #67, #71, #74) | S (amounts: `ResourceAndResearchScenarios`); the description text: U |
| D4 | Income effects and player modifications (e.g. UEE positive Faith → +1 initiative) (#22, #26, #37, #66) | S (faction resource concept) (`ResourceAndResearchScenarios`) |
| D5 | Resource panel tooltips (stockpile, income, storage) (#16, #44) | S for the values (`ResourceAndResearchScenarios`); tooltips: U |
| D6 | Research is per player, completes on every client and its effect applies (#19, #58, #61) | S+M (`ResourceAndResearchScenarios`) |
| D7 | Research tooltips; greyed-out items; research toggle (#58, #77) | S (availability, the research option **P10** ✔: `ResourceAndResearchScenarios`: locked while research is played until researched, refused when activated anyway; a build item greying out once it exists is locked only while the player has one; fixed in #94); tooltip and grey look: U |

### E. Entities, placement and building
| ID | Step | Coverage |
|---|---|---|
| E1 | Starting entities in their start areas, facing the map centre, not overlapping, complete with full vitals and working passives ; each player in a different starting area (#45, #62, #64, #68, #74, #85, #87) | S+M, **P3** ✔, **P4** ✔ (`PlacementAndBuildingScenarios`: they grow around the start area and may reach past it, as intended) |
| E2 | Placement preview: valid inside the build area on free visible tiles, invalid on units/mountains/outside; rotate; repeat; confirming outside the area is refused and keeps placing, nothing paid; cancel (#24, #35, #45, #46, #76) | S (validity, rotation, confirm, cancel: `PlacementAndBuildingScenarios`); green/red tint, cursor and keys: U |
| E3 | A candidate is placed after the planning phase and the other player sees it at the same place and rotation (#24, #45, #64, #68) | S+M (visibility query, **P9** ✔: `PlacementAndBuildingScenarios`) |
| E4 | Entities without a cost are complete at once (#24, #64) | S (`PlacementAndBuildingScenarios`: without a build time; a selection without any cost can't be built, section 3) |
| E5 | Rotating multi-tile structures: footprint and walkable tiles follow; units walk only on walkable areas (#24, #33, #47) | S (`PlacementAndBuildingScenarios`); sprites (front/back, flips): U |
| E6 | Build progress: vitals grow, vision 1 then full, completes after the predicted turns; helpers, diminishing efficiency, helper limit, "Already working on this", refused when 1 turn is enough; stop and resume; enemy sees fewer details (#22, #25, #30, #41, #59, #62, #64) | S (values incl. turns estimate: `PlacementAndBuildingScenarios`; "Already working on this" can't show for a builder whose build takes its action, the action check comes first); descriptions: U |
| E7 | Cancelling the only builder removes the candidate and refunds; destroying an entity being built cancels the builders' activations and refunds (#50, #59) | S (`PlacementAndBuildingScenarios`) |
| E8 | Producing a unit from a structure (walkable area, not on mountains) (#45, #59) | S (`PlacementAndBuildingScenarios`) |
| E9 | On completion the build progress disappears, on-birth passives trigger, the unit acts next phase (#27, #62) | S (`PlacementAndBuildingScenarios`) |
| E10 | Flattened view switches sprites of completed entities (#17, #24) | U |
| E11 | Cancelling a candidate: it disappears, the server gets exactly one cancellation and does not confirm it at the planning end (#45, #50, #72, #74) | S+M (the relay's log: `PlacementAndBuildingScenarios`) |

### F. Movement, map, vision and high ground
| ID | Step | Coverage |
|---|---|---|
| F1 | Move cost (diagonals, terrain), remaining movement, moving while ≥ 1 left, restored next phase, new units start with full movement, structures can't move, same tile and movement on every client (#11, #33, #42, #66, #72) | S+M (`MovementAndVisionScenarios`; structures can't move by type: only units get move requests) |
| F2 | Move targets for size 1 and larger units around enemies and structures; occupied tiles refused; "outside of the available movement range"; "Can't move!" (#17, #46, #72, #78) | S (`MovementAndVisionScenarios`); overlay drawing: U |
| F3 | Pass through allies, not enemies; structures block except their walkable areas (#47, #52) | S (`MovementAndVisionScenarios`; walkable areas: E5) |
| F4 | High ground and ascendables (rotated), closing ascendables block enemies, High Ground Buff (+1 range and vision), targetable high-ground tiles (#22, #29, #35, #42, #47, #52, #67) | S (climbing by the path, closed for enemies: `MovementAndVisionScenarios`); the High Ground Buff once collision effects are implemented (never were, section 3); elevation look: U |
| F5 | Destroying a high-ground structure drops units (half max vitals as pure damage), frees tiles, updates pathfinding (#38, #46, #47, #50, #52, #71, #74) | S (`MovementAndVisionScenarios`: the fall, half the maximum health as pure damage, the tile below) |
| F6 | Vision: around own entities, along paths, enemies appear and hide; seen anew at the action phase start and after each action; line of sight option ; a seen enemy structure stays shown (#35, #46, #53, #65, #83) | S (tile and entity visibility per player, **P9** ✔; the line of sight option **P10** ✔: `MovementAndVisionScenarios`); fog drawing: U |
| F7 | A moving selected unit is deselected; move animation; the other client sees it arrive (#53, #54) | S+M for arrival (`MovementAndVisionScenarios`, F1); deselection and animation: U |
| F8 | Reach preview when hovering an enemy unit (#70, #78, #81) | S (**P12** ✔: `Movement.GetReach`, `MovementAndVisionScenarios`); drawing: U |
| F9 | Circle and line areas highlight the same tiles (#35) | S (shape positions: `IShapeExtensionsTests`) |

### G. Combat and damage
| ID | Step | Coverage |
|---|---|---|
| G1 | Melee and ranged attacks; preview equals damage dealt; armour keeps ≥ 1; shields first; lethal kills (#22, #38, #54) | S for the damage dealt, the preview: **P5** ✔ (`CombatScenarios`) (its on-hit part, and a preview must leave the target's interceptions untouched) |
| G2 | On-hit passives apply and are in the preview (#37, #38, #60, #70, #81) | S, **P5** ✔ (`CombatScenarios`) |
| G3 | Targeting: melee adjacent and climbable high ground, ranged not below itself; an entity being built can be attacked; out of range, same team (unless option), no action, not your turn; only what the player sees (#24, #70, #75, #78, #83) | S (range, same team, no action, not the player's turn, unseen; the same-team option **P10** ✔; visible targets only **P9** ✔: `CombatScenarios`); melee onto high ground only where the attacker could climb, a ranged unit not targeting what's right below it, attacking an entity being built: `CombatScenarios` G3) |
| G4 | Special damage types (current, override, target), health-scaled damage, bonus vs attributes (#24, #28, #37) | S (`CombatScenarios`: current ranged adds the source's attack, health-scaled, bonus against an attribute) |
| G5 | Damage interception replaces damage, ends after the last interception ; a preview (hover) leaves the interceptions untouched, so both clients stay equal (#28, #29, #38, #39, #81) | S+M (`CombatScenarios`) |
| G6 | Healing up to max; "cannot be healed" (#22, #33) | S (`CombatScenarios`) |
| G7 | Metrics: raw/final damage done and received (incl. after shields), healing, kills, moved amount, a row per turn ; one row per player per turn (#23, #38, #44, #49, #50, #53, #88) | S (**P8** ✔: `CombatScenarios`, damage by type and one row per player per turn); the CSV file: U |
| G8 | Parabolic arrow for ranged attacks (#21) | U |

### H. Abilities
| ID | Step | Coverage |
|---|---|---|
| H1 | Ability buttons in order, cooldown counters, "working on" tint, arrows to focused targets (#55, #57, #61) | S (order, cooldowns, working on, foci: `AbilityScenarios`); visuals: U |
| H2 | Instant: refused in the wrong phase, without action, on cooldown (messages); effects at the phase end on every client; cooldown starts; waits for non-consumable cost; cancel refunds (#30, #56, #61, #76) | S+M (`AbilityScenarios`) |
| H3 | Targeted: area, outside refused, executes at the action end, cancel refunds; "targeted by" marks (the owner's when activating, the other peers' when the execution arrives) and conditions (#36, #41, #57, #76) | S+M (`AbilityScenarios`); arrows: U |
| H4 | Research ability: consumable cost now, non-consumable over turns, gained on every client, cancel refunds (#58, #76) | S+M (`AbilityScenarios`: cancel refunds, fixed in this pack; `ResourceAndResearchScenarios` D6) |
| H5 | Build ability: see E2–E8 (#59, #76) | S (`PlacementAndBuildingScenarios`) |
| H6 | Passives: on-hit, auras entering/leaving, two same auras don't remove each other's effects, on-birth, periodic and phase triggers, owner killed removes its aura effects (#37, #49, #53, #60, #61, #63, #66) | S+M (`AbilityScenarios`: entering and leaving, two same auras; on-hit G2, on-birth E9, phase triggers `BlueprintSmokeScenarios`); the owner killed removes its aura's effects: `AbilityScenarios` H6) |
| H7 | Cooldowns count down at the right boundaries; "remaining: …" message (#26, #30, #48, #49, #66) | S (`AbilityScenarios`: "end of the second action phase" after this one is turn 3's, usable again in turn 4) |
| H8 | Silence (abilities disabled) disables abilities and cancels their planned activations; removing it restores auras (#30, #33, #39, #41, #60, #61, #81) | S (**P6** ✔: the core actor applies it; `AbilityScenarios`) |
| H9 | Ability action used and restored; working on an action-consuming ability keeps it until done; cancelling refunds (#30, #33, #55, #66) | S (`AbilityScenarios`) |
| H10 | Multi-turn builds and research requeue across phases (#9, #40, #41, #48, #61) | S+M (`PlacementAndBuildingScenarios` E6, `ResourceAndResearchScenarios` D6) |
| H11 | Faction abilities: Slave *Manual Labour* (Hut buff each turn), Leader *Menacing Presence*, Gorger/Leader resource abilities, Big Bad Bull *Unleash The Rage*, Shaman *Wondrous Goo*, Obelisk *Celestium Discharge*, Barricade *Protective Shield*, UEE Power Dependency, Leader *All for One* (#10, #14, #16, #17, #26, #28, #30, #37, #51) | S through their concepts in the gameplay test blueprint (1.1); the real abilities themselves: the bot |
| H12 | Selections and missing research (#77) | S (values: `SelectionTests`, `ResourceAndResearchScenarios` D7); grey look: U |
| H13 | Entity panel: research requirement text, activate/cancel buttons (#16, #30) | S (`CanUse`, missing research: `AbilityScenarios` H2, `ResourceAndResearchScenarios` D6); panel: U |
| H14 | A destroyed actor's planned activations are cancelled (#41, #61) | S (`AbilityScenarios`) |
| H15 | A targeted ability whose target is destroyed (e.g. by itself) is not executed again; peers keep the same action economy (found and fixed by the D pack) | S+M (`AbilityScenarios`) |

### I. Behaviours
| ID | Step | Coverage |
|---|---|---|
| I1 | Buffs change stats and flags and end at their boundary, reverting; until-death; action-based durations count the owner's actions; soonest-ending first (#22, #26, #29, #39, #48, #66, #67) | S (stats change until the boundary and revert, final effect: `BehaviourScenarios`; flags: H8; until death: G5); action-based durations count only the owner's actions: `BehaviourScenarios` I1); which of a kind's behaviours the panels show (the soonest-ending): U; icons, "Ends at"/"D" texts: U |
| I2 | Stacking (counter) and duration resets (#27, #39) | S (stacks: `BehaviourScenarios`); counter display: U |
| I3 | Extra attack gives an extra attack action, removed when it ends or its owner dies (#29, #39, #67, #71) | S (`BehaviourScenarios`: a second melee attack until it ends) |
| I4 | Triggers: phase start (e.g. disease spreading), origin destroyed, resource stockpile updated (#36, #37, #67) | S (`BehaviourScenarios`: a phase-start trigger damaging and spreading, origin destroyed, stockpile updated) |
| I5 | Final and on-death effects (or none when destroyed without them); nothing of a destroyed entity keeps running (cooldowns, durations, passives) (#39, #50, #71) | S (a final effect: `BehaviourScenarios`; on death: J); nothing of a destroyed entity keeps running: `BehaviourScenarios` I5) |
| I6 | Target filters and behaviour conditions (#36) | S (`BehaviourScenarios`: a target filter, a behaviour condition) |
| I7 | Build placement validators ("on Celestium", "near X") (#36) | S (`PlacementAndBuildingScenarios` E2, mines on material tiles: E6, D3) |
| I8 | Behaviour descriptions and stack text (#27, #29) | U (values S) |

### J. Game end
| ID | Step | Coverage |
|---|---|---|
| J1 | A player loses (key structure, *All for One*): their entities are destroyed, the game ends on every client, replays to the same result ; then the game is over: further commands are refused (#37, #38, #51, #54, #63, #72, #80, #82) | S+M, R for the loss (`GameEndScenarios`: the leader's death, commands refused, its save replays to the same end from every perspective; the key structure: `BlueprintSmokeScenarios`); the game's end: S (**P11** ✔: `Defeat.IsGameOver`); map reveal and end panel: U |
| J2 | Enemy units entering/leaving vision appear in/disappear from the initiative panel (#51) | S (visibility, **P9** ✔: `MovementAndVisionScenarios` F6); panel: U |

## 3. Prerequisites: gaps to close first (missing migration or runner pieces)

Named P1–P12 (P for prerequisite) so they don't clash with the catalogue's IDs: G1–G8 are combat items.

| ID | What | Why it blocks | Proposal |
|---|---|---|---|
| P1 | Per-game state outside the game: `SharedRandom` is a static global (`core/Common/SharedRandom.cs`, used by `Dice` in `InitiativeOrder`, `Game`, `Creator`, `ServerGame`), and a player's defeat is set on the `Player` objects all games of the process share (`Defeat.Apply` sets `Player.Defeated` on the lobby's `Players.Instance` objects; `DefeatTests` resets it by hand) | Several games in one process (one per perspective, plus scenarios run in parallel) would share one random stream, so rolls depend on which peer rolls first; one peer's defeat would show on every peer (hiding a desync from the consistency check) and carry over into the next game; the core tests must run one at a time (`SharedRandomCollection`) | A random per `Game` (seeded by `InitializationCompletedEvent`), passed to its rules; the server's seed from the session; defeat as per-game player state (e.g. `Game.IsDefeated(player)`) |
| P2 | The save model (`Save`, `SavePlayer`), writing/reading saves and when to save are in the app (`app/shared/game/Save.cs`, `ClientGame.SaveGame` at each planning phase's start unless loading, `GameNode.LoadGame`), with `Constants.GameVersion` in the app | Headless replay and saving need them without Godot | Core save model and a reader/writer over streams (the app keeps the file location); the game says when it is time to save; game version moves to core |
| P3 | A peer's own duties are in `ClientGame`: it sends the turn flow's requests (it subscribes to `Turns.PlanningPhaseEnded`/`PlanningPhaseEndResolved`/`ActionEnded`/`ActionEndResolved`, apart from `Game.EventRequested`), acknowledges its map (`ClientFinishedInitializingEvent` once its views finished initializing) and starts the game in `OnInitializationCompleted`: it places the starting entities in its start area from `MapCreatedEvent` (unless loading; `ClientMap.SetupFactionStart`), then ends turn 0 (deferred to the end of the frame) | A headless peer has to repeat all of it, so the rules would be duplicated; a peer that only relays `Game.EventRequested` never ends a phase | Every request goes through `Game.EventRequested`; a core start step (`LocalPlayer.StartGame` or applied by the game on `InitializationCompletedEvent`); the host tells the game when its views are ready (headless: at once) and the game acknowledges the map |
| P4 | Session work in `ServerGame` (waiting for every client, seed and game id; loading a save: the coordinator replays the saved events and what it raises meanwhile is dropped) and starting positions assigned in `Creator` (shuffled with `SharedRandom` over `Players.Instance`); map tiles come from a Godot image | The runner needs the same session rules and a map without Godot | A core session coordinator (initialization handshake; starting position assignment; loading a save) beside `TurnCoordinator`; maps as a core `MapDefinition` (tiles + start areas), read from text grids by the core (1.2) and from images by the engine |
| P5 | Attack previews: the on-hit part is wired by `ActorNode` (`Actor.SimulateOnHitDamage = …`), and a preview runs the real damage pipeline, which consumes the target's damage interceptions (and can end the behaviour) on the previewing peer only (`InterceptDamage.Resolve` ignores `isSimulation`; kept as pre-existing in `DamagePipelineTests`; the UI previews on hover in `EntityOverlay`) | Previews in a headless game miss on-hit damage; a real game desyncs when a player hovers a target that intercepts damage, a headless one (no hovering) does not | The core actor computes the on-hit part from its passives (the delegate goes away); previews leave the state untouched (a deliberate change; save replays run no previews, so baselines stay) |
| P6 | "Abilities disabled" is applied by `ActorNode.OnModificationFlagsChanged` (`ability.SetDisabled` for every ability, which cancels activations) | Silence changes state, and headless games would not apply it | The core actor reacts to its own flag changes |
| P7 | The ordered event queue and the "loading a save" state are in `GameNode` (wait for map initialization, loading counter, requests suppressed while loading) | Peers and replay need the same ordering and loading semantics | A core event pipeline per game (queue, loading state, requests suppressed while loading); `GameNode` drives it per frame |
| P8 | Game metrics (`GameMetrics`, an app node over core events); every peer writes them | Metrics steps can't be checked headless | Decided: the core collects the statistics and raises a "metrics published" notification with the rows; the engine converts them to CSV and writes the file. Each peer publishes only its **local player's** metrics, so every player's metrics are published once per session instead of once per peer (the server publishes none) |
| P9 | Whether an entity is visible to a player is only known to the views: they reveal it from tile visibility (`Tiles`, `SetRevealed`), a structure stays revealed once seen (`StructureNode.SetRevealed`), a candidate is shown to its owner only (`EntityNode.OnEntityPlacing`), a moving unit per animation step. Only the UI keeps a player from acting on what they don't see: `IsRevealed()` gates hovering and selecting, so attacks and targeted abilities only reach revealed entities; `Combat.ValidateAttack` and `Target` don't check | Assertions like "the other player sees it" need a core answer; a bot driving `LocalPlayer` could attack or target entities hidden in fog, which a human can't | A core query (`Game.IsVisibleTo(entity, player)`, incl. remembered structures), which the views use too, and the commands check it |
| P10 | Rule options are each peer's settings: `GameNode` passes `Config.Instance` (`user://config.json`) as the game's `IGameOptions`. They are not synchronized, not in the save, and can change during a game (Settings; #65 toggles line of sight mid-game) | Peers with different line of sight or initiative settings desync; replays (Godot and headless) play with the replaying machine's settings, so baselines depend on them; a replay can't take them from the save | Options become part of the session: the gameplay options of the player who starts the game (other settings stay each player's), sent with `InitializationCompletedEvent` (event shape change: bump the game version), applied by every peer and so recorded in every save; older saves replay with the defaults or given options |
| P11 | Turn-ending rules are in the UI. Only the owner of the actor in action can end its action because `TurnPanel` disables the button (`LocalPlayer.EndTurn` → `TurnFlow.RequestEnd` doesn't check, nor does the coordinator; `ActionEndedRequestEvent` has no player). The game ends only in the UI: after any `GameLostEvent`, `Interface` disables the next-turn button for everyone; the core has no game-over or winner state | A scenario or bot could end the enemy's action; a headless game never ends, so the bot has no end condition and keeps acting after a loss | `LocalPlayer.EndTurn` refuses another player's action; a core game-over state (one team left) that refuses further commands and that the UI reads |
| P12 | The reach preview (F8) is composed in `ClientMap.OnNewTileFocused` (`Pathfinding.GetAvailablePoints` with `Unit.Reach`, then `Movement.WhereItCanStand`) | A scenario would test its own copy of the composition | A core query beside `Movement.GetMoveTargets` |

Also noted (UI, not blocking): `ClientMap`'s "Cannot execute while another unit is moving" is animation gating and
stays in the UI.

Also found (a bug, not a migration gap; confirmed by the C6 scenario and fixed in milestone 1): an ability execution
whose source actor is gone when it arrives (e.g. destroyed by another player's execution relayed just before it) was
skipped by every peer without an acknowledgement (`AbilityExecution.Apply`), while the coordinator waits for every
player's acknowledgement, so the phase never moved on. Peers now acknowledge a skipped execution.

Found by the first scenarios (milestone 1, fixed): turn 0 rolled an initiative queue and kept it through turn 1's
planning phase, so an actor destroyed then (e.g. by a planning ability) looked like the actor in action: its owner's
peer requested the end of an action during the planning phase, and the server cleared the pending ability
acknowledgements because of it.

Found while building the gameplay test blueprint (milestone 2): the High Ground Buff (+1 ranged distance and vision)
is meant to come from the high ground's collision effect (`HighGround.OnCollisionEffects`, by default the shared high
ground search), and collision effects were never implemented (confirmed by the user, 2026-12-12), so units on high
ground don't get the buff. A content feature to implement, not a migration gap; F4's buff part waits for it.

Found by the resources and research scenarios (milestone 4, D pack):
- **Fixed:** a target ability whose target entity was destroyed (e.g. by the ability itself) kept its focus: the cancel
  at the end of the action phase rebuilt the request from the focus, found no entity and so no focus. The owner's peer
  sent the execution again every following turn, and every other peer took the actor's ability action again (peers
  diverged, e.g. ability actions -1 against 0). Long-standing (the lookup dates from March 2026, before the core
  migration); a request rebuilt from a focus now keeps the target's id.
- **Not implemented:** entity conditions (`EntityCondition`, e.g. "placed onto a Watchtower or Bastion" for the
  Ballista's assembling) are not evaluated by the core's `ValidationHandler` ("Unknown condition flag", so always
  invalid). The test shrine therefore has no placement rule; E's placement-onto-an-entity step waits for it.
- **Fixed (#94):** while research was played, a selection item needing research was never selectable, even once
  researched (the rule only asked whether the item needs research), and activating it anyway wasn't refused (only
  the ability's own research was checked). A build item greying out once it exists was never selectable at all. Both
  dated from the first selection UI (January 2024, before research). Now: locked until the player has the research,
  refused at activation; greyed out only while the player has one.
- Starting entities that cannot be placed (e.g. a mine without a material tile nearby) are silently left out (after
  `StartingPlacement.MaxPlacementRadius`); scenarios list structures with placement rules first and assert them.

Found by the placement and building scenarios (milestone 4, E and G packs; not changed):
- **Starting entities may reach past their start area, as intended** (decided by the user, 2026-12-12): starting
  placement grows the entities around the start area (positions of the area first, then rings around a seed), it
  doesn't fit them inside it. E1 checks that each entity is nearest to its own player's area.
- **A selection without any cost can't be built:** an entity without a cost has no build progress, and the build
  ability refuses it ("This entity cannot be built!"). No real content has such a selection (every selection costs
  something); entities with only a consumable cost complete at once, as intended.
- **Two players' starting entities can claim the same tiles, and then both are cancelled:** each peer places its
  starting entities as candidates, growing them around its start area; when two players' candidates overlap, the
  server cancels both at the planning phase's end (its rule for conflicting candidates). With close start areas (a
  test map: both cores grew into the column between the areas) neither player gets that entity, e.g. their key
  structure. Real maps keep start areas apart: fine as it is (decided by the user, 2026-12-12); scenario maps keep
  start areas far enough apart.
- **"Already working on this" can't show for builders whose build takes their action:** the action check runs first
  ("Ability action is not available."). Only builders whose build doesn't take an action can see it.
- **Fixed (H pack):** cancelling a research refunded the research *ability's* own consumable cost (none) instead of
  the selected research's cost its activation paid (e.g. 5 scraps lost). Long-standing (April 2026); it now refunds
  what the activation reserved.
- **Fixed in the runner (H pack):** the relay delivered the same event object to every peer, so peers shared objects
  carried by events (e.g. an ability focus: one peer's handling changed another peer's queued focus). The relay now
  serializes each event once and every peer and the coordinator get their own copy, like the network. All earlier
  scenarios still pass; the D pack's desync (H15) still fails without its fix, so it was a game bug.
- The I pack aligned the test blueprint with real content: frenzy is an on-birth passive giving an extra attack (like
  Quickdraw's Doubleshot; an action-phase instant would apply it only when the action ends), greed lasts until death
  (so only its stockpile trigger removes it), and the archer's pierce binds its target (origin-destroyed trigger).
- Observed, as designed: an actor working on an action-taking planning ability (e.g. a rally) sits out that turn's
  action phase (it isn't in the initiative queue).
- **Fixed (G pack):** the "no action" refusal read "This unit has no action for a AttackType.Melee attack."; it says
  "melee" or "ranged" now.
- The test blueprint gained what real content has and the scenarios needed: a shared "in production" passive for units
  (their build progress, low ground and not on mountains, one builder, like `UnitInProduction`), a building passive
  for the marker, "not on mountains" on every structure, and a mine taking 3 turns (80 essence).

## 4. Not coverable by the runner (to review)

A step lands here only when it is truly UI or tooling. A step the runner cannot play because its rules still live in
Godot nodes is a migration to do (CLAUDE.md "Definition of done", step 5): its game logic moves to the core, with the
PR that touches it when possible, otherwise as a follow-up in section 3.

- **Tooling and editor (T):** A1, A2, A3 (a dotnet test could regenerate data and diff), B7.
- **UI and engine only (U):** A4, A7, C10, E10, G8, I8, and the visual parts of A6, C5, C9, D3, D5, D7, E2, E5, E6,
  F2, F4, F6, F7, F8, H1, H3, H12, H13, I1, I2, J1, J2: tints, tooltips and descriptions, panels and buttons, sprites
  and elevation, fog drawing, overlays and arrows, camera, animations, menus, the lobby and network transport,
  loading time.
- **Metrics file:** the CSV conversion and writing stay in Godot (the statistics of catalogue item G7 are covered
  once P8 is done).
- **Possibly worth a separate, small effort:** description texts (helpers and turns, "Currently paid", "Ends at") are
  built in nodes from core values. If we want them tested, the texts could become core "presentation queries"
  (strings) that the views show.

## 5. Milestones (in order; one PR each, milestone 0 one per prerequisite)

0. **Prerequisites** P1–P12 (decision 1): one PR each (small ones may share one), in this order. The save replay
   covers only part of them: it runs neither the server, nor a fresh game's start (loading a save skips the starting
   placement, #68), nor attack previews. The others come with core unit tests and a manual two-client check in their
   PR.
   1. ✔ P1 random and defeat per game: save replay (same rolls); the core tests no longer need
      `SharedRandomCollection`.
   2. ✔ P6 silence (save replay), P5 previews (unit tests: the on-hit part, interceptions untouched) and P12 reach
      query (unit test).
   3. ✔ P11 turn-ending rules and game over: unit tests; manual: the next-turn button and the end panel.
   4. ✔ P9 visibility query, used by the views and checked by the commands: unit tests; manual: fog, initiative panel,
      no targeting into fog.
   5. ✔ P7 event pipeline: save replay incl. `-CheckLiveDelivery`.
   6. ✔ P3 a peer's duties (requests, map acknowledgement, start step): unit tests; manual: a fresh two-client game.
   7. ✔ P2 core saves and when to save: save tests and save replay; manual: an auto-save that loads.
   8. ✔ P4 session coordinator, start positions, map definition and text grids, loading a save on the server side:
      unit tests (like `TurnCoordinatorTests`); manual: a fresh two-client game, and a save loaded by both clients.
   9. ✔ P8 core metrics: unit tests; manual: the CSV.
   10. ✔ P10 options in the session: save replay with the options the baselines were recorded with; manual: options
       chosen in the lobby.
1. ✔ **Runner skeleton:** `runner/LowAgeRunner` with session, peers, recording host and view, scenario builder, the
   standard 20×20 text map; first scenarios: C2, C5, C6 (incl. the destroyed source, section 3), C8, C11 (turn
   flow), with the consistency check and its sync points. These need a little content (two factions, a builder, a
   melee unit, a planning ability, as in `GameTestBed`), which milestone 2 grows into the gameplay test blueprint.
2. ✔ **Gameplay test blueprint** (1.1): the concepts as test content, with a smoke scenario per concept group.
3. ✔ **Core snapshot and headless save replay:** `GameSnapshot`, replay of the curated saves (`tests/save-replay/saves`,
   decision 5) for every perspective with the real content, matching the current baselines (the Godot replay tool
   switches to the core snapshot, so the format is compared once and then shared). Covers B2–B5 and J1 replays during
   the transition. Built: `LowAgeRunner.SaveReplay` replays a save as one player (one core game, every event applied
   while loading); `SaveReplayScenarios` checks each curated save against its baseline and that every player's
   replay ends in the same shared state. All 20 saves matched the baselines on the first run, so the core alone
   reproduces what the Godot game does with them.
4. ✔ **Scenario packs** on the gameplay test blueprint, each listing the IDs it covers: resources/research (D ✔),
   placement/building (E ✔), movement/map/vision (F ✔), combat incl. metrics (G ✔), abilities (H ✔, incl. H11 through its
   concepts), behaviours (I ✔), game end (J ✔). Built in PRs #93 and #95–#100, one per section; the coverage column of
   each item names its scenario class. The last remaining steps (G3, H6, I1, I5) were added after milestone 7: every
   item marked S, S+M or R now has its runner test, the acceptance below is met.
5. ✔ **Bot** on the current real content: random legal play for many seeds on the 20×20 map; invariants (no
   exceptions, peers consistent, own save replays to the same shared state, games progress, reach combat and end).
   It skips abilities the core doesn't implement yet (`Toggle`, e.g. Barricade's *Decompose*, throws).
   Built: `LowAgeRunner.Bot` (one per peer, its own seeded `System.Random`: player input, not rules), every decision
   a probability in `BotWeights`:
   - planning: actors (complete or not) try one or more abilities (builds on valid tiles, retried on another tile
     or rotation, research, targets on seen entities or random tiles, instants), help builds (more likely when
     nobody builds them), stop building, and cancel candidates they placed;
   - action: attack or not, use an ability before or after moving, move toward the nearest seen enemy (or the
     mirror of its own start, where the enemy starts), next to an enemy, anywhere, or not at all, and rarely try to
     attack an ally.
   `BotWeights.Vary` multiplies each probability's odds by a random factor (never reaching 0 or 1), for groups of
   games with other behaviour. `BotGame` drives a session until the game is over or a turn limit, stopping at a
   sync point. `BotGames` (in `dotnet test`, ~35 s): 8 seeded games of 30 turns, half with shuffled delivery, the
   first half with the default weights and the rest each with its own varied weights; each is checked for progress,
   combat, consistent peers and its save replaying to the same shared state from every perspective, and some games
   must end. Soaks so far (90 games, default and varied weights) found no exceptions or divergence; a placed entity
   being built has no player command to cancel it (only candidates can be cancelled). What each bot game verifies and
   how it reports problems (rule invariants checked after every event, logged into `report.md` without stopping the
   game), and what comes next: `bot-verification-plan.md`.
6. ✔ **Split the test projects** (agreed with the user, 2026-12-15): the pure .NET tests (core, data, runner
   scenarios, bot games) moved to `tests/core-tests/LowAgeCoreTests.csproj`, which doesn't reference the game: it
   builds without Godot, can't depend on the engine layer, and runs its test classes in parallel. The bot games are
   one test class per group (default weights, varied weights), each playing its games in parallel; more bots means
   more seeds per group or more groups. `tests/LowAgeTests.csproj` keeps the engine-layer tests (app/) and is the only
   one the Godot runner runs.
7. ✔ **Retire the save replay baselines** once 4 and 5 cover the gameplay (decision 4; agreed with the user,
   2026-12-15): the baselines and the headless `SaveReplayScenarios` that compared against them are removed;
   `tools/save-replay` stays as the minimal Godot-hosted smoke test (each save through save loading and through live
   delivery in random batches, checked to finish clean, no snapshots), on a trimmed set of saves: the 5 of the 20
   that together contain every event type (17) and every ability and entity id (47) of the 20, with the fewest events
   (3,029 of 5,767): `2-revs-base-built`, `351a1deb…`, `5a8f3223…`, `cancelling-planning-ability-doesnt-work`,
   `disease-is-not-spread`. The other 15 stay in the history.

Acceptance (✔ 2026-12-15): every ID marked S, S+M or R has a passing runner test named after it (R items by then through the
scenarios' own save/replay checks and the bot); P-marked IDs once their prerequisite is done; the bot runs a fixed
number of seeded games within a fixed time of the local `dotnet test` run (the repository has no CI); the coverage
table here is kept up to date.

## 6. Decisions (2026-12-11)

1. **Prerequisites before the runner:** all of P1–P12 are migrated first (milestone 0). P10–P12 came from the review
   and joined it as proposed in section 3 (P10: the gameplay options of the player who starts the game, sent with
   `InitializationCompletedEvent`, with a game version bump; the other settings stay each player's, 2026-12-12). Metrics: the engine of the metrics is core; converting
   to CSV and writing the file stay in Godot, which receives the core's "metrics published" notification. Metrics
   are published once per player, from each peer's local player perspective, not once per peer.
2. **Content:** scenarios use the gameplay test blueprint (1.1), a generalized copy of the data blueprint kept for
   testing; more concepts are added when needed. Only the random bot targets the current real content, to find bugs
   introduced by data-only changes.
3. **Maps:** text grids; the standard runner map is 20×20 with basic terrain variance and start areas close to each
   other, so random play triggers combat reliably.
4. **Save replay tools:** `tools/save-replay` keeps running during the transition. Once the scenarios for the
   gameplay concepts and the random bot on the current content are in place, it is retired. One reason to keep a
   small part of it: it is the only check that runs the Godot side end to end (the `IGameHost`/`IMapView`
   implementations, `ClientGame`'s dispatch, the per-frame event pipeline). A minimal Godot-hosted smoke test (load
   one short save headlessly and check it finishes without errors, no baselines) would keep that coverage at little
   cost. Decided at milestone 7: kept as that smoke test, on 5 saves.
5. **Curated saves in the repository:** the save replay's inputs, 20 recorded games (4.2 MB, 5 since milestone 7), are
   committed in `tests/save-replay/saves`, copied from the user's
   `%APPDATA%\Godot\app_userdata\LowAge\saves\saves-for-verification`. Both replays read them from there, so they run
   in any clone and never touch the user's saves folder.

## 7. Open points from the review (2026-12-11)

1. ✔ **The likely stall** (section 3, below the table): confirmed by the C6 scenario and fixed in milestone 1 (peers
   acknowledge a skipped execution).
