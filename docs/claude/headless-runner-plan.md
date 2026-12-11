# Headless runner: implementation plan

Goal: run games of The Low Age without Godot, as fast as `dotnet test`, to verify gameplay automatically. Acceptance
criteria: cover as many as possible of the manual verification steps written in the PRs of the last month (#6–#78,
collected and deduplicated below). Items the runner cannot cover are listed for review: either UI-only, or a piece
still to migrate into the core. Decisions taken on the open questions are in section 6.

## 1. Envisioned architecture

```
            ┌──────────────────────── in-process session (pure .NET) ───────────────────────┐
 scenario ─►│ Relay (server side): ordered event log, TurnCoordinator, initialization        │
 or save    │   (all peers initialized → InitializationCompletedEvent with seed and game id)  │
            │        ▲ requests                          │ every event, in order              │
            │        │                                   ▼                                    │
            │ Peer 1: Game(perspective P1) + RecordingHost (IGameHost) + RecordingMapView     │
            │ Peer 2: Game(perspective P2) + …                     each with its own queue     │
            └──────────────────────────────────────────────────────────────────────────────┘
                  ▲ LocalPlayer commands and queries (scenario steps, assertions, bot)
```

- **`runner/LowAgeRunner`** (new pure .NET project, references core and data; no Godot):
  - `Session`: the relay (ordered event log, `TurnCoordinator`, the initialization handshake) plus one `Peer` per
    player. A peer's `Game.EventRequested` goes to the relay, and the relay delivers every event to every peer in
    order (the same order a save records).
  - `Peer`: a `Game` for one perspective, an event queue applied in order (the core version of `GameNode`'s queue,
    see gap G7), a `RecordingHost : IGameHost` and a `RecordingMapView : IMapView`. These record what the engine
    would show (placed, dropped, revealed, lost, …) so tests can assert on it.
  - `Scenario`: builds a session from the **gameplay test blueprint** (section 1.1), players and factions, a map
    written as a **text grid** (section 1.2), options and optional pre-placed entities. It drives the game through
    each peer's `LocalPlayer` (place, build, move, attack, use abilities, end turn) and runs until a phase, an action
    or a condition.
  - `GameSnapshot` (core): the shared state of a game (turn, phase, actor in action, initiative, players, resources,
    research, entities with stats, behaviours, abilities and foci, occupation, high ground) and the per-perspective
    part (vision). It replaces the app-side `GameStateSnapshot` of the save replay tool.
  - **Consistency check** (built into the session): after every event, the shared snapshots of all peers must be
    equal. Every "on both clients" step becomes an automatic check in every scenario.
  - `SaveReplay`: loads a `.save`, replays it through a session for every perspective, and compares with
    baselines. It runs inside `dotnet test` and bridges the transition: `tools/save-replay` (Godot) keeps running
    until the scenarios and the bot replace both (section 6, decision 4).
  - `Bot` (later): picks random legal commands through `LocalPlayer` queries. It plays many seeded games on the
    **current real content** (`data/data.json`), so data-only changes that break the game are found. Invariants:
    no exceptions, peers consistent, a game's save replays to the same state, games make progress (turns advance,
    combat happens).
  - Metrics: the core collects the game's statistics (gap G8) and raises a "metrics published" notification; a
    `RecordingHost` keeps them, so scenarios can assert on them.
- Tests live in `tests/Runner/…`. One scenario test per verification item ID below (e.g. `C4_…`); the IDs are the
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

### 1.2 Maps

Maps are text grids, one character per tile (e.g. `.` grass, `^` mountains, `~` marsh, `s` scraps, `c` celestium,
digits for player start areas). The standard runner map is **20×20** with some terrain variance and start areas
close to each other, so random play reaches combat reliably. Scenarios may use smaller ad-hoc grids. The core reads
text grids into a `MapDefinition` (tiles and start areas, gap G4); the engine keeps reading its map images into the
same definition.

## 2. Verification steps, deduplicated

Legend: **S** headless scenario (one game is enough) · **S+M** scenario checked on every peer through the relay ·
**R** headless save replay · **U** UI/view only (not coverable) · **T** tooling, editor or build (not coverable by the
runner) · **Gn** coverable once gap *n* (section 3) is migrated. Mixed items list the coverable part and the UI part.

### A. Session, startup and tooling
| ID | Step (source PRs) | Coverage |
|---|---|---|
| A1 | Project opens and builds, no missing scripts/autoloads, server export works (#6, #11, #15, #32, #53) | T |
| A2 | Godot-hosted tests run, no parallel-run issues (#6) | T |
| A3 | Data generator regenerates `data.json` without a diff; only `RealContentTests` notices content changes (#15, #73) | T (a test could regenerate and diff) |
| A4 | Lobby, two clients, DebugQuickStart, Settings screens, menus (#14, #15, #21, #32, #43) | U (network transport and menus) |
| A5 | A second game in the same session starts fresh, no carry-over (#14, #16, #17, #19) | S for the core (sessions run many games per process), **G1**; app statics: U |
| A6 | The map loads (terrain, mountains, fog), pathfinding is ready right away (#52, #69) | S for map data; visuals and loading time: U |
| A7 | UI builds as before: panels, icons, pips, arrows, buffs, validation text (#21) | U |

### B. Saves and replay
| ID | Step | Coverage |
|---|---|---|
| B1 | Saves record game version and data hash; old saves load with a version note (#7, #18, #40) | **G2** (save model in the app); the note in the log: U |
| B2 | Saved events use stable type names without the assembly (#18) | S (serializer is core; unit-tested already) |
| B3 | Saves load and continue normally, reliably, including older saves (#8, #9, #11, #14, #16, #18, #32, #40) | R, **G2**, **G7** |
| B4 | "Save and load: it replays identically" (most PRs) | R for every perspective, **G2**, **G7**; plus S (a scenario saves its own event log and replays it) |
| B5 | Reconnected players keep their resources and research after loading (#12, #13) | R (player identity by stable id); reconnecting in the lobby: U |
| B6 | The game auto-saves at the start of each planning phase (#7) | S once the save writer is core (**G2**) |
| B7 | Save replay tool classifies saves, saves folder unchanged (#8, #9, #21) | T (superseded by R) |

### C. Turn flow and multiplayer coordination
| ID | Step | Coverage |
|---|---|---|
| C1 | The first planning phase starts on its own after loading (#20, #54) | **G3** (game start in `ClientGame`), **G4** |
| C2 | The planning phase ends only when every player pressed next turn (#20, #75) | S+M |
| C3 | Overlapping candidates of two players are both cancelled and refunded; others are built (#20, #54) | S+M |
| C4 | Initiative: same queue on every client; higher first, ties alternate between players; actors building with their action and unfinished structures are left out; deterministic option (#20, #34, #48, #68) | S+M (randomness **G1**) |
| C5 | Only the owner of the actor in action ends its action; next turn only for own actors (#20, #75) | S (button state: U) |
| C6 | Planning abilities execute on every client before the action phase; nothing waits forever for acknowledgements (#20, #63, #66) | S+M |
| C7 | A destroyed actor leaves the queue; if it was in action, its owner ends the action and the next actor starts (#20, #34, #50, #71) | S+M |
| C8 | A turn where no actor can act goes straight to the next planning phase (#48) | S |
| C9 | Turn and phase shown; camera jumps to own actor in action (#49, #75) | S for turn/phase values; display and camera: U |
| C10 | No visible input lag from the event queue (#10) | U |
| C11 | Identical resources, buffs, HP on every client after each action and phase (#10, and "on both clients" everywhere) | S+M (the consistency check) |

### D. Resources and research
| ID | Step | Coverage |
|---|---|---|
| D1 | Starting bonus per faction (Revelators 17 scraps + 4 melee weapons, UEE 17 scraps) (#19) | S (test factions' bonuses) |
| D2 | Payments, refunds on cancel, "Not enough resources" (#17, #19, #30, #40, #41, #44, #56, #58) | S |
| D3 | Income each planning phase (cost, diminishing return), stops with the provider; "Currently paid" (#17, #19, #29, #39, #44, #48, #49, #66, #67, #71, #74) | S (amounts); the description text: U |
| D4 | Income effects and player modifications (e.g. UEE positive Faith → +1 initiative) (#22, #26, #37, #66) | S (faction resource concept) |
| D5 | Resource panel tooltips (stockpile, income, storage) (#16, #44) | S for the values; tooltips: U |
| D6 | Research is per player, completes on every client and its effect applies (#19, #58, #61) | S+M |
| D7 | Research tooltips; greyed-out items; research toggle (#58, #77) | S (availability, options); tooltip and grey look: U |

### E. Entities, placement and building
| ID | Step | Coverage |
|---|---|---|
| E1 | Starting entities in their start areas, facing the map centre, not overlapping, complete with full vitals and working passives (#45, #62, #64, #68, #74) | S+M, **G3**, **G4** (start areas from map creation) |
| E2 | Placement preview: valid inside the build area on free visible tiles, invalid on units/mountains/outside; rotate; repeat; cancel (#24, #35, #45, #76) | S (validity, rotation, cancel); green/red tint, cursor and keys: U |
| E3 | A candidate is placed after the planning phase and the other player sees it at the same place and rotation (#24, #45, #64, #68) | S+M (visibility query, **G9**) |
| E4 | Entities without a cost are complete at once (#24, #64) | S |
| E5 | Rotating multi-tile structures: footprint and walkable tiles follow; units walk only on walkable areas (#24, #33, #47) | S; sprites (front/back, flips): U |
| E6 | Build progress: vitals grow, vision 1 then full, completes after the predicted turns; helpers, diminishing efficiency, helper limit, "Already working on this", refused when 1 turn is enough; stop and resume; enemy sees fewer details (#22, #25, #30, #41, #59, #62, #64) | S (values incl. turns estimate); descriptions: U |
| E7 | Cancelling the only builder removes the candidate and refunds; destroying an entity being built cancels the builders' activations and refunds (#50, #59) | S |
| E8 | Producing a unit from a structure (walkable area, not on mountains) (#45, #59) | S |
| E9 | On completion the build progress disappears, on-birth passives trigger, the unit acts next phase (#27, #62) | S |
| E10 | Flattened view switches sprites of completed entities (#17, #24) | U |

### F. Movement, map, vision and high ground
| ID | Step | Coverage |
|---|---|---|
| F1 | Move cost (diagonals, terrain), remaining movement, moving while ≥ 1 left, restored next phase, same tile and movement on every client (#11, #42, #66, #72) | S+M |
| F2 | Move targets for size 1 and larger units around enemies and structures; occupied tiles refused; "outside of the available movement range"; "Can't move!" (#17, #46, #72, #78) | S; overlay drawing: U |
| F3 | Pass through allies, not enemies; structures block except their walkable areas (#47, #52) | S |
| F4 | High ground and ascendables (rotated), closing ascendables block enemies, High Ground Buff (+1 range and vision), targetable high-ground tiles (#22, #29, #35, #42, #47, #52, #67) | S; elevation look: U |
| F5 | Destroying a high-ground structure drops units (half max vitals as pure damage), frees tiles, updates pathfinding (#38, #46, #47, #50, #52, #71, #74) | S |
| F6 | Vision: around own entities, along paths, enemies appear and hide; seen anew at the action phase start and after each action; line of sight option (#35, #46, #53, #65) | S (tile and entity visibility per player, **G9**); fog drawing: U |
| F7 | A moving selected unit is deselected; move animation; the other client sees it arrive (#53, #54) | S+M for arrival; deselection and animation: U |
| F8 | Reach preview when hovering an enemy unit (#70, #78) | S (the points); drawing: U |
| F9 | Circle and line areas highlight the same tiles (#35) | S (shape positions) |

### G. Combat and damage
| ID | Step | Coverage |
|---|---|---|
| G1 | Melee and ranged attacks; preview equals damage dealt; armour keeps ≥ 1; shields first; lethal kills (#22, #38, #54) | S, **G5** for the preview with on-hit damage |
| G2 | On-hit passives apply and are in the preview (#37, #38, #60, #70) | S, **G5** |
| G3 | Targeting: melee adjacent and climbable high ground, ranged not below itself; out of range, same team (unless option), no action, not your turn (#70, #75, #78) | S |
| G4 | Special damage types (current, override, target), health-scaled damage, bonus vs attributes (#24, #28, #37) | S |
| G5 | Damage interception replaces damage, ends after the last interception (#28, #29, #38, #39) | S |
| G6 | Healing up to max; "cannot be healed" (#22, #33) | S |
| G7 | Metrics: raw/final damage done and received (incl. after shields), healing, kills, moved amount, a row per turn (#23, #38, #44, #49, #50, #53) | S once metrics are core (**G8**); the CSV file: U |
| G8 | Parabolic arrow for ranged attacks (#21) | U |

### H. Abilities
| ID | Step | Coverage |
|---|---|---|
| H1 | Ability buttons in order, cooldown counters, "working on" tint, arrows to focused targets (#55, #57, #61) | S (order, cooldowns, working on, foci); visuals: U |
| H2 | Instant: refused in the wrong phase, without action, on cooldown (messages); effects at the phase end on every client; cooldown starts; waits for non-consumable cost; cancel refunds (#30, #56, #61, #76) | S+M |
| H3 | Targeted: area, outside refused, executes at the action end, cancel refunds; "is targeted by" conditions (#36, #41, #57, #76) | S; arrows: U |
| H4 | Research ability: consumable cost now, non-consumable over turns, gained on every client, cancel refunds (#58, #76) | S+M |
| H5 | Build ability: see E2–E8 (#59, #76) | S |
| H6 | Passives: on-hit, auras entering/leaving, two same auras don't remove each other's effects, on-birth, periodic and phase triggers, owner killed removes its aura effects (#37, #49, #53, #60, #61, #63, #66) | S+M |
| H7 | Cooldowns count down at the right boundaries; "remaining: …" message (#26, #30, #48, #49, #66) | S |
| H8 | Silence (abilities disabled) disables abilities and cancels their planned activations; removing it restores auras (#30, #33, #39, #41, #60, #61) | **G6** (the rule is in `ActorNode`) |
| H9 | Ability action used and restored; working on an action-consuming ability keeps it until done; cancelling refunds (#30, #33, #55, #66) | S |
| H10 | Multi-turn builds and research requeue across phases (#9, #40, #41, #48, #61) | S+M |
| H11 | Faction abilities: Slave *Manual Labour* (Hut buff each turn), Leader *Menacing Presence*, Gorger/Leader resource abilities, Big Bad Bull *Unleash The Rage*, Shaman *Wondrous Goo*, Obelisk *Celestium Discharge*, Barricade *Protective Shield*, UEE Power Dependency, Leader *All for One* (#10, #14, #16, #17, #26, #28, #30, #37, #51) | S through their concepts in the gameplay test blueprint (1.1); the real abilities themselves: the bot |
| H12 | Selections and missing research (#77) | S (values); grey look: U |
| H13 | Entity panel: research requirement text, activate/cancel buttons (#16, #30) | S (`CanUse`, missing research); panel: U |

### I. Behaviours
| ID | Step | Coverage |
|---|---|---|
| I1 | Buffs change stats and flags and end at their boundary, reverting; until-death; action-based durations count the owner's actions; soonest-ending first (#22, #26, #29, #39, #48, #66, #67) | S; icons, "Ends at"/"D" texts: U |
| I2 | Stacking (counter) and duration resets (#27, #39) | S; counter display: U |
| I3 | Extra attack gives an extra attack action, removed when it ends or its owner dies (#29, #39, #67, #71) | S |
| I4 | Triggers: phase start (e.g. disease spreading), origin destroyed, resource stockpile updated (#36, #37, #67) | S |
| I5 | Final and on-death effects (or none when destroyed without them) (#39, #50) | S |
| I6 | Target filters and behaviour conditions (#36) | S |
| I7 | Build placement validators ("on Celestium", "near X") (#36) | S |
| I8 | Behaviour descriptions and stack text (#27, #29) | U (values S) |

### J. Game end
| ID | Step | Coverage |
|---|---|---|
| J1 | A player loses (key structure, *All for One*): their entities are destroyed, the game ends on every client, replays to the same result (#37, #51, #54, #63, #72) | S+M, R; map reveal and end panel: U |
| J2 | Enemy units entering/leaving vision appear in/disappear from the initiative panel (#51) | S (visibility, **G9**); panel: U |

## 3. Gaps to review (missing migration or runner prerequisites)

| Gap | What | Why it blocks | Proposal |
|---|---|---|---|
| G1 | `SharedRandom` is a static global (`core/Common/SharedRandom.cs`, used by `Dice`, `Game`, `Creator`, `ServerGame`) | Several games in one process (one per perspective, plus scenarios run in parallel) would share one random stream, so rolls depend on which peer rolls first | A random per `Game` (seeded by `InitializationCompletedEvent`), passed to its rules; the server's seed from the session |
| G2 | The save model (`Save`, `SavePlayer`) and writing/reading saves are in the app (`app/shared/game/Save.cs`, `ClientGame.SaveGame`, `GameNode.LoadGame`), with `Constants.GameVersion` in the app | Headless replay and saving need them without Godot | Core save model and a reader/writer over streams (the app keeps the file location); game version moves to core |
| G3 | The game start sequence is in `ClientGame.OnInitializationCompleted`: place the starting entities (unless loading), then end the initial turn | A headless peer has to repeat it, so the rule would be duplicated | A core start step (`LocalPlayer.StartGame` or applied by the game on `InitializationCompletedEvent`) |
| G4 | Session work in `ServerGame` (waiting for every client, seed and game id) and starting positions assigned in `Creator` (shuffled with `SharedRandom` over `Players.Instance`); map tiles come from a Godot image | The runner needs the same session rules and a map without Godot | A core session coordinator (initialization handshake; starting position assignment) beside `TurnCoordinator`; maps as a core `MapDefinition` (tiles + start areas), read from text grids by the core (1.2) and from images by the engine |
| G5 | The on-hit damage preview is wired by `ActorNode` (`Actor.SimulateOnHitDamage = …`) | Previews in a headless game miss on-hit damage | The core actor computes it from its passives (the delegate goes away) |
| G6 | "Abilities disabled" is applied by `ActorNode.OnModificationFlagsChanged` (`ability.SetDisabled` for every ability, which cancels activations) | Silence changes state, and headless games would not apply it | The core actor reacts to its own flag changes |
| G7 | The ordered event queue and the "loading a save" state are in `GameNode` (wait for map initialization, loading counter, requests suppressed while loading) | Peers and replay need the same ordering and loading semantics | A core event pipeline per game (queue, loading state, requests suppressed while loading); `GameNode` drives it per frame |
| G8 | Game metrics (`GameMetrics`, an app node over core events); every peer writes them | Metrics steps can't be checked headless | Decided: the core collects the statistics and raises a "metrics published" notification with the rows; the engine converts them to CSV and writes the file. Each peer publishes only its **local player's** metrics, so every player's metrics are published once per session instead of once per peer (the server publishes none) |
| G9 | Whether an entity is visible to a player is only known to the view (`SetRevealed` from tile visibility) | Assertions like "the other player sees it" need a core answer | A core query (`Game.IsVisibleTo(entity, player)`), which the view can use too |

Also noted (UI, not blocking): `ClientMap`'s "Cannot execute while another unit is moving" is animation gating and
stays in the UI.

## 4. Not coverable by the runner (to review)

- **Tooling and editor (T):** A1, A2, A3 (a dotnet test could regenerate data and diff), B7.
- **UI and engine only (U):** A4, A7, C10, E10, G8, I8, and the visual parts of A6, C9, D3, D5, D7, E2, E5, E6, F2,
  F4, F6, F7, F8, H1, H3, H12, H13, I1, I2, J1, J2: tints, tooltips and descriptions, panels and buttons, sprites
  and elevation, fog drawing, overlays and arrows, camera, animations, menus, the lobby and network transport,
  loading time.
- **Metrics file:** the CSV conversion and writing stay in Godot (G7's statistics themselves are covered).
- **Possibly worth a separate, small effort:** description texts (helpers and turns, "Currently paid", "Ends at") are
  built in nodes from core values. If we want them tested, the texts could become core "presentation queries"
  (strings) that the views show.

## 5. Milestones (one PR each, in order)

0. **Prerequisites:** G1 random per game, G5 on-hit preview, G6 silence, G9 visibility query, G3 start sequence,
   G7 event pipeline, G2 core saves, G4 session coordinator and map definition (with text grids), G8 core metrics
   (published once per player). Behaviour-preserving, verified by the existing Godot save replay.
1. **Runner skeleton:** `runner/LowAgeRunner` with session, peers, recording host and view, scenario builder, the
   standard 20×20 text map; first scenarios: C2, C5, C6, C8, C11 (turn flow), with the consistency check.
2. **Gameplay test blueprint** (1.1): the concepts as test content, with a smoke scenario per concept group.
3. **Core snapshot and headless save replay:** `GameSnapshot`, replay of `saves-for-verification` for every
   perspective, matching the current baselines (snapshot format compared once against the Godot replay). Covers
   B2–B6 and J1 replays during the transition.
4. **Scenario packs** on the gameplay test blueprint, each listing the IDs it covers: resources/research (D),
   placement/building (E), movement/map/vision (F), combat incl. metrics (G), abilities (H, incl. H11 through its
   concepts), behaviours (I), game end (J).
5. **Bot** on the current real content: random legal play for many seeds on the 20×20 map; invariants (no
   exceptions, peers consistent, own save replays identically, games progress and reach combat).
6. **Retire the save replay tools** once 4 and 5 cover the gameplay (decision 4): remove `tools/save-replay`, the
   baselines and the headless `SaveReplay` scenarios that only bridged the transition.

Acceptance: every ID marked S, S+M or R has a passing runner test named after it (R items by then through the
scenarios' own save/replay checks and the bot); G-marked IDs once their gap is done; the bot runs a fixed number of
seeded games in CI time; the coverage table here is kept up to date.

## 6. Decisions (2026-12-11)

1. **Gaps before the runner:** all of G1–G9 are migrated first (milestone 0). Metrics: the engine of the metrics is
   core; converting to CSV and writing the file stay in Godot, which receives the core's "metrics published"
   notification. Metrics are published once per player, from each peer's local player perspective, not once per
   peer.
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
   cost. To decide at milestone 6.
