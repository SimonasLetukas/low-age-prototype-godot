# Plan: Camou's Infiltration (`AbilityId.Camou.Infiltration`, `AbilityId.Camou.InfiltrationPassive`)

Status: **proposed (2026-12-16), not agreed yet.** Steps are one PR each; the last step deletes this plan
(`/implementation-plan`).

## Goal

The Revelators' Camou gets its Spiked Rope research abilities, as the content already describes them:

- **Infiltration** (`Target`, action phase, adjacent tile, needs Spiked Rope): "Select an adjacent unoccupied high
  ground tile. This tile is considered occupied until the end of the action phase at which point Camou moves to it."
  Data: effect `InfiltrationTeleport` (`Teleport`, `waitBefore: InfiltrationWait`, validators `TargetIsHighGround` and
  `TargetIsUnoccupied`); behaviour `InfiltrationWait` (`Wait`, ends at the end of this action phase).
- **Infiltration Passive** (`Passive`, no button, needs Spiked Rope): on birth applies `InfiltrationBuff` (`Buff`
  with `EntityModificationFlag.ClimbsDown`, until death): "Camou can move down from high ground at the additional
  cost of 1 Movement."

Done when a Camou of a player with Spiked Rope can climb onto adjacent high ground (arriving at the end of the action
phase, its target tile held until then) and can move straight down from any high ground at +1 Movement, on every
peer, in saves and replays, played by the bots and covered by runner scenarios.

## Where things stand

**Data exists, the runtime doesn't.** Ids, the research and its selection, both abilities, the effects and the
behaviours are in `data/`; Camou's unit lists only `//AbilityId.Camou.Infiltration` (commented out) and not the
passive. Missing at runtime:

| Piece | State |
|---|---|
| `Teleport` effect | Not implemented (`EffectChain.CreateEffect` returns null for it) |
| `Wait` behaviour | Not implemented (`Behaviour.Create` returns null). Other `Wait`s exist in data (Shaman, Horrior, Mortar, Engineer, Cannon) but none of their abilities is on a unit yet, so implementing it changes no playable content |
| `ConditionFlag.TargetIsHighGround` | Not handled by the core `ValidationHandler` ("Unknown condition flag", so it never passes) |
| Reserved ("considered occupied") tiles | No concept in `TileGrid`/`GameMap`/pathfinding |
| `EntityModificationFlag.ClimbsDown` | Flag exists, nothing reads it; the pathfinding has no path from a high ground down to the low ground except through ascendables |
| A research-gated passive's on-birth effects | Run only at birth: `Passive.ValidateActivation` checks the research then, so a Camou born before Spiked Rope never gets the buff (there is no "research gained" notification in `ResearchState`) |
| Real content high ground | Citadel and Outpost (Revelators), Gate (UEE); the Wall's high ground and the Stairs are commented out in `Structures.cs` |

**The abandoned branch `camou-infiltration`** (one commit, 2026-12-06, on a base from April; local only) is a
reference, not a starting point:
- Its `TeleportNode` only raised a `UnitMovedAlongPathEvent` through the `EventBus` from inside the effect (the
  occupation and the wait were TODOs). That is why the teleport "did not work", and it breaks today's rules: effects
  are core, game state changes only through the rules applying events, and there is no `EventBus` any more.
- Climbing down added a third dimension to every pathfinding graph (`LowHighGroundConnector`: up/down costs, graphs
  per connector × team × size), rewriting `Graph.cs` (~1000 lines) and every pathfinding call. The pathfinding has
  changed a lot since (`CanStandOn`, `GetPointsInReach`, larger units on ascendables), so this doesn't port.
- It added `UseMovementPoints` to `UnitMovedAlongPathEvent` (an event shape change: a save version bump). Not needed
  if the teleport happens inside the rules at the end of the action phase (below).
- Useful ideas kept: the `TargetIsHighGround` handler (tile: its point is high ground; unit: on high ground), the
  climb-down step costing double the plain step (the "+1" on a straight grass step), the view showing the teleport as
  a two-point move.
- Its other changes are already on `main` (saved games wait for the map after `MapCreatedEvent`: `GameEventQueue`; the
  build requeue with a single helper: `Build`'s requeue validation) or were debug toggles (starting entities, vision
  150, Spiked Rope commented out, `Log.DebugEnabled = true`) not to carry over.

## Design

### 1. Climbing down (`ClimbsDown`) in the pathfinding

Options:
- **A. A graph dimension per movement profile** (the branch): every team × size graph again per profile. Every
  occupation update and initialization runs per profile; most of `Graph.cs` changes. Too heavy for one unit's trait.
- **B. Permanent directed climb-down connections** in the shared team × size graphs: every unit of the team would
  climb down. Wrong.
- **C. Climb-down connections added for the query of a climber only** (recommended): `GetAvailablePoints(...,
  climbsDown: true)` adds directed connections from each high ground point (one not reached through an ascendable
  connection) to its neighbouring low ground points, weight doubled (a plain step costs 1 + 1 extra, a diagonal
  2 × √2: "+1" stated for the straight step), recalculates, then removes them (`try`/`finally`). The computed
  directions stay, so `FindPath` afterwards follows them; the cache key gets `climbsDown`. Point ids don't change, so
  a climber's path is an ordinary `UnitMovedAlongPathEvent` (no event change).
  - What every peer recomputes from the path alone: whether a step was a climb (`IPathfinding.IsClimbDown(from, to)`:
    high ground to low ground without a regular connection between them), so `MovementRules.CostOf` charges the climb
    the same on every peer, and `Unit.Move` sets `IsOnHighGround` from the last point as today.
  - Diagonal climbs follow the diagonal rules of normal steps (no corner cutting past impassable neighbours).
  - Size 1 only (Camou is 1×1): a larger climber's footprint half up, half down is not passable today; the library
    ignores `climbsDown` above size 1 and the doc says so (open point).
  - Melee reach (`GetPointsInReach`) follows the rule "melee needs a path": a climber on high ground reaches the low
    ground next to it (question 2).

### 2. Research-gated passives

`Passive` re-activates its on-birth effects for its owner when the owner's player gains a research the passive needs
and the owner was born before it (`ResearchState` raises `ResearchGained(player, researchId)`, a core domain event;
the passive listens while its owner is alive). Generic: any future research-gated on-birth passive works the same.
Deterministic: research is gained while an event applies, on every peer.

### 3. `Wait`, reservations and `Teleport` (core)

- **`Wait` behaviour** (core `Wait`, view: the generic `BehaviourNode`): lasts its `EndsAt`; when it completes (not
  when its owner dies) it raises `Completed` and applies its `NextBehaviour` if any. Implemented fully but used only by
  Infiltration in playable content.
- **Tile reservations** (`GameMap.Reserve(unit, tile)` / `Release`): the reserved tile counts as occupied by the
  unit — `Tile.IsOccupied()` (so `TargetIsUnoccupied` refuses a second Infiltration onto it), and a pathfinding entity
  of the unit's size and team at the tile (its own id), so the pathfinding treats it as the unit standing there:
  allies pass through but can't stop, enemies can't pass (question 1). Units produced or moved can't end there
  (`CanStandOn`). Reservations aren't saved: they are rebuilt by replaying events like everything else.
- **`Teleport` effect** (`Location.Point`): validated with its validators (`TargetIsHighGround`, new handler;
  `TargetIsUnoccupied`, reservations included); executing it reserves the target for the initiator, applies its
  `WaitBefore` behaviour to the initiator and, when that wait completes, teleports the unit if the move still holds
  (the unit lives, the tile is still high ground and adjacent, nothing else stands there; otherwise nothing happens),
  then releases the reservation. The wait ending any other way (death) only releases it. Without `WaitBefore` it
  teleports at once.
- **The teleport itself** (`GameMap.TeleportUnit(unit, tile, view)`): leaves its tiles, moves without spending
  movement or an action, occupies the new tiles, sees from there and is reported as moved (`Unit.Moved`, so
  passives counting moves and vision react as for a move). New `IMapView.ShowTeleport(unit, from, to)`
  (`RecordingMapView`, `NullMapView`, the engine's map: a two-point move animation).
- It all happens while the core applies the event that ends the action phase (the wait's `EndsAt.EndOf.This.
  ActionPhase` completes synchronously in `PhaseEnded`), on every peer, in the registry's order: no new game event,
  no save version bump.

## Steps (one PR each)

1. **Pathfinding: climbing down** (`pathfinding/multipurpose` only). `climbsDown` on `GetAvailablePoints` (and the
   cache key), the temporary directed connections, `IsClimbDown(from, to)`, `GetPointsInReach` with `climbsDown`.
   Tests in `PathfindingPipelineTests`: a climber goes down from plain high ground (orthogonal, diagonal, cost
   doubled), not up; a non-climber can't; occupation below blocks it; an ascendable path is still the cheaper way
   when it is; the graph is unchanged afterwards (a non-climber's search from the same point after a climber's);
   size 2 ignores the flag. New scenario grids drawn in the tests, with CSV blocks for the user's sheet.
   *Verify:* pathfinding test projects pass.
2. **Infiltration Passive** (core + data). `Unit.ClimbsDown` (the flag), `Movement` and `GameMap.MoveUnit` pass it,
   `MovementRules.CostOf` charges climbs, melee reach for climbers; `ResearchGained` and research-gated on-birth
   passives (design 2); data: `InfiltrationPassive` on Camou, its description filled in. Gameplay test blueprint: a
   generalized climber (faction A fighter variant with a research-gated passive giving `ClimbsDown`) and a research
   for it. Scenarios: F (a climber walks up the tower's path and climbs down its side at +1; a non-climber can't;
   melee down from high ground), D (research gained after birth gives existing climbers the buff, one born after gets
   it at birth). Bot games: nothing new to call (moves come from `GetMoveTargets`); read the report.
   *Verify in game:* Revelators, research Spiked Rope, walk a Camou up the Citadel's ascendable, the movement overlay
   shows the tiles straight down, moving there costs 1 more; a Camou made before the research gets it too.
3. **`Wait` and tile reservations** (core, no content yet). Core `Wait` (with `NextBehaviour`) in `Behaviour.Create`;
   `GameMap.Reserve`/`Release` with `Tile.IsOccupied` and the pathfinding entity; `TargetIsHighGround` in the core
   `ValidationHandler`. Tests: core unit tests for `Wait` (completes at its `EndsAt`, applies the next behaviour, not
   on death) and reservations (refuses standing, blocks enemies, allies pass, released). `BotChecks`: a reservation
   belongs to a living unit with a waiting teleport, no reservation outlives an action phase.
   *Verify:* pure .NET tests.
4. **Teleport and Infiltration** (core, data, views, bot). Core `Teleport` in `EffectChain.CreateEffect`,
   `GameMap.TeleportUnit`, `IMapView.ShowTeleport` and its engine view (two-point move, the reserved tile marked for
   the owner while waiting, e.g. like a targeted tile); data: `Infiltration` on Camou. Gameplay test blueprint: the
   climber's targeted teleport onto adjacent high ground with a wait until the end of the action phase. Scenarios:
   H (activate onto the tower's heights: the wait shows, the climber arrives at the end of the action phase on high
   ground with no movement spent; refused on low ground, occupied or already reserved tiles, out of range, without the
   research), F (the reserved tile: an enemy can't move there, an ally can't stop there), I/G (the climber dies before
   the end: no teleport, reservation gone; the high ground's structure destroyed before the end: no teleport), K/B (a
   save made with a reservation pending continues correctly: `ScenarioBuilder.Continuing`). Bot upkeep:
   `CommandContracts` for an accepted Infiltration (its wait on every peer now, the arrival at the phase end), check
   that `RandomBot`'s target picking gets Infiltration accepted at all (the report's "abilities never accepted"; if
   not, a `BotWeights` nudge toward high ground targets). Smoke test: a save in `tests/save-replay/saves` that uses
   Infiltration and a climb down (a bot game with `LOWAGE_BOT_SEEDS` or one played by hand), since the smoke saves
   cover every ability id.
   *Verify in game:* Camou next to an enemy Gate's or Outpost's high ground (or the own Citadel's), use Infiltration
   on a high ground tile: the wait icon on Camou, the tile marked; the opponent (second client) can't move onto it;
   the next actors act; at the end of the action phase Camou appears up there on both clients; save, load, same.
5. **Clean-up** (always last, `/implementation-plan`): move what lasts into the permanent docs (gameplay-systems.md:
   `Teleport` and `Wait` implemented, research-gated passives, decided rules; architecture.md "Movement and
   occupation": climbing down and reservations; testing.md: the blueprint's climber), update
   `docs/abilities.excalidraw` if a lifecycle changed, delete this plan and its references, trim the context files,
   and ask the user before deleting the local `camou-infiltration` branch.

Steps 1 and 3 don't depend on each other; 2 needs 1, 4 needs 3 (and 2 for the data to make sense together, since
both abilities need Spiked Rope).

## Open questions (for the user)

1. **What "considered occupied" blocks**: as if Camou stood there (recommended: allies pass but can't stop, enemies
   can't pass), or blocked for everyone? Do enemies see anything there before Camou arrives (recommended: no marker
   for them; the tile just can't be entered)?
2. **Melee down**: may a Camou on high ground melee a unit on the low ground next to it, since it has a path down
   (recommended: yes, "melee needs a path")? And up, never (only Infiltration climbs up)?
3. **Diagonal climbs and their cost**: double the step (straight +1, diagonal +√2, recommended, matches the path
   search) or always exactly +1?
4. **From high ground**: may Infiltration target a high ground tile from another high ground (recommended: yes, the
   data only asks for adjacent unoccupied high ground)?
5. **Larger climbers**: fine to support `ClimbsDown` for 1×1 units only for now (recommended; noted as an open point)?
6. **The research after birth**: should Camous made before Spiked Rope get the passive when it completes
   (recommended: yes, generic for research-gated on-birth passives)?
7. **Wall and Stairs high ground** stay commented out (separate content decision), or enable them with this work for
   more Infiltration targets?
