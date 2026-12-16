# Plan: Camou's Infiltration (`AbilityId.Camou.Infiltration`, `AbilityId.Camou.InfiltrationPassive`)

Status: **design agreed in part (2026-12-16)**: the user's answers are under "Decisions"; the remaining open
questions are at the end. Steps are one PR each; the last step deletes this plan (`/implementation-plan`).

## Goal

The Revelators' Camou gets its Spiked Rope research abilities, as the content already describes them:

- **Infiltration** (`Target`, action phase, adjacent tile, needs Spiked Rope): "Select an adjacent unoccupied high
  ground tile. This tile is considered occupied until the end of the action phase at which point Camou moves to it."
  Data: effect `InfiltrationTeleport` (`Teleport`, `waitBefore: InfiltrationWait`, validators `TargetIsHighGround` and
  `TargetIsUnoccupied`); behaviour `InfiltrationWait` (`Wait`, ends at the end of this action phase).
- **Infiltration Passive** (`Passive`, no button, needs Spiked Rope): on birth applies `InfiltrationBuff` (`Buff`,
  until death): "Camou can move down from high ground at the additional cost of 1 Movement."

Done when a Camou of a player with Spiked Rope can climb onto adjacent high ground (arriving at the end of the action
phase, its target tile held until then) and can move straight down from any high ground at +1 Movement, on every
peer, in saves and replays, played by the bots and covered by runner scenarios. The pathfinding part is built
generically: any unit size can climb up and/or down, each unit with its own costs (or none).

## Where things stand

**Data exists, the runtime doesn't.** Ids, the research and its selection, both abilities, the effects and the
behaviours are in `data/`; Camou's unit lists only `//AbilityId.Camou.Infiltration` (commented out) and not the
passive. Missing at runtime:

| Piece | State |
|---|---|
| `Teleport` effect | Not implemented (`EffectChain.CreateEffect` returns null for it) |
| `Wait` behaviour | Not implemented (`Behaviour.Create` returns null). Other `Wait`s exist in data (Shaman, Horrior, Mortar, Engineer, Cannon) but none of their abilities is on a unit, so implementing it changes no playable content |
| `ConditionFlag.TargetIsHighGround` | Not handled by the core `ValidationHandler` ("Unknown condition flag", so it never passes) |
| Reserved ("considered occupied") tiles | No concept in `TileGrid`/`GameMap`/pathfinding |
| Climbing (`EntityModificationFlag.ClimbsDown`) | The flag exists, nothing reads it; the pathfinding connects high and low ground only through ascendables. Graphs are per team × size (nested dictionaries per dimension in `Graph.cs`) |
| A research-gated passive's on-birth effects | Run only at birth: `Passive.ValidateActivation` checks the research then, so a Camou born before Spiked Rope never gets the buff (there is no "research gained" notification in `ResearchState`). `docs/abilities.excalidraw` already shows passives reacting to "Research Acquired" |
| Real content high ground | Citadel and Outpost (Revelators), Gate (UEE); the Wall's high ground and the Stairs stay commented out |

**The abandoned branch `camou-infiltration`** (one commit, 2026-12-06, on a base from April; local only):
- Its `TeleportNode` only raised a `UnitMovedAlongPathEvent` through the old `EventBus` from inside the effect (the
  occupation and the wait were TODOs): why the teleport "did not work". Today effects are core and state changes only
  through the rules applying events.
- Climbing added a third graph dimension (`LowHighGroundConnector`: up/down costs; graphs per connector × team ×
  size). The direction is right (see Design 1), but it was threaded through every nested dictionary and call of
  `Graph.cs` (~1000 changed lines) on a pathfinding that has changed a lot since (`CanStandOn`, `GetPointsInReach`,
  larger units on ascendables), so the code doesn't port; the idea and **its test scenarios do**: B290, B302, B314
  (up ∞, down ∞), N290, N302, N314 (up 10, down ∞), Z290, Z302, Z314 (up 10, down 250), N170, Z170
  (`Pathfinding_ShouldCalculateHighGroundAndOccupation_ForEntitiesJumpingUpAndDown` and the ascendable cases), drawn
  in the user's sheet.
- It added `UseMovementPoints` to `UnitMovedAlongPathEvent` (an event shape change). Not needed: the teleport happens
  inside the rules at the end of the action phase (Design 3).
- Kept ideas: the `TargetIsHighGround` handler (tile: its point is high ground; unit: on high ground), the view showing
  the teleport as a two-point move.
- Its other changes are on `main` already (saved games wait for the map after `MapCreatedEvent`: `GameEventQueue`; the
  build requeue with a single helper: `Build`'s requeue validation) or were debug toggles (starting entities, vision
  150, Spiked Rope commented out, `Log.DebugEnabled = true`, Wall/Stairs enabled) not to carry over.

## Decisions (the user, 2026-12-16)

1. **Climbing is generic**: up and/or down, any unit size, each unit its own extra cost per direction (or not allowed).
   A future 2×2 "siege tower" that moves next to a wall and lets units through it onto the high ground must stay
   possible (that one is closer to a moving ascendable; a separate design decision when it comes).
2. **A reserved tile is passable by everyone** (passability a parameter of the reservation; `Teleport` always reserves
   passably), but nobody can stop on it. An **arrow** (like the builders' `ParabolicArrow`) from the unit to the tile
   shows **at all times** until the teleport completes. **Hovering the reserved tile hovers the entity it is reserved
   for** (the hover target a parameter of the reservation; `Teleport` passes the current entity of its chain, here the
   initiator).
3. **Melee down**: a climber on high ground may melee the low ground next to it (melee needs a path, and it has one).
4. **Climb cost**: the extra cost scales with the step's length: +1 straight, +√2 diagonally (as on the branch).
5. **Infiltration may target high ground from high ground** (the data only asks for adjacent unoccupied high ground).
6. **Any size climbs**, not just 1×1 (decision 1).
7. **Research after birth**: a Camou made before Spiked Rope gets the passive when the research completes (generic for
   research-gated on-birth passives, as the abilities diagram shows).
8. **Only this content is enabled**: the Wall's high ground and the Stairs stay commented out.

## Design

### 1. Climbing: movement profiles in the pathfinding

Options considered:
- **Temporary climb connections added for one query** (rejected): cheap for climbing down from size 1, but climbing up
  would need connections from every low ground point next to high ground, and a larger unit's footprint across two
  levels is impassable in the shared graphs, so sizes above 1 can't climb at all. Fails decisions 1 and 6.
- **Permanent climb connections in the shared graphs** (rejected): every unit of the team would climb.
- **A graph dimension per movement profile** (recommended, the branch's direction), made cheap to add:
  - **First a behaviour-preserving refactor**: `Graph` keeps its points, point-ids-by-position and Dijkstra maps in
    one dictionary each, keyed by a `GraphKey` (team, size; then profile), instead of nested dictionaries per
    dimension; every method takes the key. Adding a dimension is then a change to the key and to the code that
    builds connections, not to every lookup.
  - **`MovementProfile`** (pathfinding; the branch's `LowHighGroundConnector` generalized): an extra cost for climbing
    up and one for climbing down, each or both "not allowed" (`Default`: neither). Room for more later (e.g. flying).
  - **Which graphs exist**: `Configuration.SupportedProfiles` (default plus the profiles the content can give) × teams
    × sizes. The core derives the profiles from the content (every climbing modification in a `Buff`, see
    "Data" below). A profile graph for every size doubles the graphs with Camou's one profile; initialization time and
    memory are measured on the largest map in step 2 (open question 3).
  - **In a profile graph**: directed connections between a high ground point and the low ground points next to it
    where no ascendable connects them, one weight per direction, set so that a step costs its normal cost plus the
    profile's extra × the step's length (decision 4; DijkstraMap averages the two points' weights, so the
    connection weight accounts for that). A footprint across two levels is passable when the profile allows the
    level changes it needs; the connections' directions keep a down-only climber from going back up through it.
    Ascendables connect in every profile as today (a siege tower would be an ascendable).
  - **Same occupation in every profile**: entities and high ground update every profile graph (`UpdateAround`,
    `AddHighGround`, ...), each `PathfindingEntity` once.
  - **API**: queries take the profile (`GetAvailablePoints`, `FindPath`, `GetPointById`, `CanStandOn`,
    `GetPointsInReach`, `HasConnection`; the cache key gets it), defaulting to `MovementProfile.Default`. New
    `GetPathCost(path, team, size, profile)`, so the core charges movement from the graph every peer shares
    (`MovementRules.CostOf` stops recomputing it from tile weights). Point ids per graph as today; a move's ids are
    resolved with the mover's profile, which is shared state on every peer.
  - **Melee reach** (`GetPointsInReach`) follows the profile's connections, so a down-climber reaches down
    (decision 3) and an up-climber up.

### 2. Data and core for climbing; research-gated passives

- **Data**: per-unit costs need values, not a flag. Recommended: a new modification (e.g. `ClimbingModification`:
  `upCost`, `downCost`, null = not allowed) in `InfiltrationBuff`'s modifications (`downCost: 1`), replacing
  `EntityModificationFlag.ClimbsDown` (no other user; deleted). Content change only (`data.json`, data hash), no event
  change (open question 1).
- **Core**: a unit's `MovementProfile` comes from its active climbing modifications (several: the cheapest per
  direction, open question 2); `Movement`, `GameMap.MoveUnit`/`CanStandWhereItIs`, `Combat`'s reach and the units'
  pathfinding queries pass it; `Unit.Move` takes the cost from the pathfinding and sets `IsOnHighGround` from the last
  point as today. `GameMap` configures the pathfinding's profiles from the content.
- **Research-gated passives**: `ResearchState` raises `ResearchGained(player, researchId)` (core domain event, while
  an event applies, on every peer); a `Passive` with `ResearchNeeded` whose owner was born before the research runs
  its on-birth effects then (decision 7).

### 3. `Wait`, reservations and `Teleport` (core)

- **`Wait` behaviour** (core `Wait`, view: the generic `BehaviourNode`): lasts its `EndsAt`; when it completes (not
  when its owner dies) it raises `Completed` and applies its `NextBehaviour` if any.
- **Tile reservations** (`GameMap.Reserve(reservation)` / `Release`; a `Reservation`: the tile, the size, the entity it
  is for, `Passable`, the hover target): the tile counts as occupied (`Tile.IsOccupied()`, so `TargetIsUnoccupied`
  refuses a second Infiltration onto it) and the pathfinding gets an entity of the reservation's size at the tile (its
  own id): nobody can stand on it (`CanStandOn`, also produced units), and when `Passable` everyone can move through
  it (decision 2). Reservations live in the rules' state, rebuilt by replaying events like everything else.
- **`Teleport` effect** (`Location.Point`): validated by its validators (`TargetIsHighGround`, new handler;
  `TargetIsUnoccupied`, reservations included); executing it reserves the target (passable, hover target: the chain's
  current entity, i.e. the initiator), applies its `WaitBefore` behaviour to the initiator and, when that wait
  completes, teleports the unit if the move still holds (the unit lives, the tile is still high ground, nothing else
  stands there; otherwise nothing happens), then releases the reservation. The wait ending any other way (death)
  only releases it. Without `WaitBefore` it teleports at once.
- **The teleport** (`GameMap.TeleportUnit(unit, tile, view)`): leaves its tiles, moves without spending movement or
  an action, occupies the new tiles, sees from there and is reported as moved (`Unit.Moved`). New
  `IMapView.ShowTeleport(unit, from, to)` (`RecordingMapView`, `NullMapView`, the engine: a two-point move animation).
- It all happens while the core applies the event that ends the action phase (`EndsAt.EndOf.This.ActionPhase`
  completes synchronously in `PhaseEnded`), on every peer, in the registry's order: no new game event, no save
  version bump.
- **Views**: `IMapView.ShowReservation(reservation)` / `HideReservation`: the engine shows a persistent
  `ParabolicArrow` from the unit to the tile (today the builders' arrows show only while hovering) and, while the
  cursor is on a reserved tile, hovers the reservation's hover target instead of the tile's occupants (open
  question 4 for what an opponent sees).

## Steps (one PR each)

1. **Pathfinding: graphs keyed by `GraphKey`** (`pathfinding/multipurpose`, behaviour-preserving). Measure the
   initialization time and memory on the largest map before and after (baseline for step 2). *Verify:* all
   pathfinding tests pass unchanged; core tests and bot games pass.
2. **Pathfinding: movement profiles** (`pathfinding/multipurpose`). `MovementProfile`, `SupportedProfiles`, the
   directed level connections with their weights, footprints across levels for any size, profile-aware queries,
   `GetPathCost`. Tests: port the branch's climbing scenarios (above) to today's expectations (standing, reach, larger
   units on ascendables), add diagonal costs (+√2), down-only climbers not going back up, larger climbers (2×2, 3×3)
   up and down, occupation below/above blocking, ascendables still used when cheaper, every profile graph updated by
   occupation changes, and the default profile behaving exactly as before. New or changed grids drawn in the tests
   with CSV blocks for the user's sheet. Measure initialization with two profiles (open question 3).
   *Verify:* pathfinding test projects pass.
3. **Infiltration Passive** (data + core). The climbing modification (open question 1) and `ClimbsDown` removed;
   `Unit`'s profile; profile-aware `Movement`, `GameMap`, reach and movement cost; `ResearchGained` and
   research-gated on-birth passives; data: `InfiltrationPassive` on Camou with its description. Gameplay test
   blueprint: a generalized climber (faction A, research-gated passive giving a down cost) and its research.
   Scenarios: F (the climber walks up the tower's path and climbs down its side, paying +1 straight and +√2
   diagonally; a non-climber can't; the climber melees down from high ground), D (research gained after birth gives
   existing climbers the buff, one made after gets it at birth). Bot games: moves come from `GetMoveTargets`, so
   nothing new to call; read the report. *Verify in game:* Revelators, research Spiked Rope, walk a Camou up the
   Citadel's ascendable: the movement overlay shows the tiles straight down, moving there costs 1 more (√2 more
   diagonally); a Camou made before the research gets it too; Camou on the Citadel can attack a unit next to it below.
4. **`Wait` and tile reservations** (core, no content yet). Core `Wait` (with `NextBehaviour`); `Reservation`,
   `GameMap.Reserve`/`Release`, `Tile.IsOccupied`, the pathfinding entity (passable or not); `TargetIsHighGround` in
   the core `ValidationHandler`. Tests: `Wait` (completes at its `EndsAt`, applies the next behaviour, not on death),
   reservations (nobody stands on it, passable for everyone or blocking for everyone, released). `BotChecks`: a
   reservation belongs to a living unit with a waiting teleport, none outlives its action phase.
   *Verify:* pure .NET tests. (Independent of steps 1–3.)
5. **Teleport and Infiltration** (core, data, views, bot). Core `Teleport` in `EffectChain.CreateEffect`,
   `GameMap.TeleportUnit`, `IMapView.ShowTeleport`/`ShowReservation`/`HideReservation` and their engine views (the
   persistent arrow, hovering the reserved tile hovers Camou); data: `Infiltration` on Camou. Gameplay test
   blueprint: the climber's targeted teleport onto adjacent high ground with a wait until the end of the action phase.
   Scenarios: H (onto the tower's heights from low ground and from high ground: the wait shows, the climber arrives at
   the end of the action phase on high ground with no movement spent; refused on low ground, on occupied or reserved
   tiles, out of range, without the research), F (the reserved tile: units of both teams move through it, none can
   stop there), I/G (the climber dies before the end: no teleport, reservation gone; the tower destroyed before the
   end: no teleport), K (a save with a reservation pending continues correctly, `ScenarioBuilder.Continuing`). Bot
   upkeep: `CommandContracts` for an accepted Infiltration (the wait on every peer, the arrival at the phase end);
   check in the report that the random bot gets Infiltration accepted at all (if not, a `BotWeights` nudge toward high
   ground targets). Smoke test: add a save to `tests/save-replay/saves` that uses Infiltration and a climb down (the
   smoke saves cover every ability id). *Verify in game:* Camou next to the own Citadel's or an enemy Gate's/Outpost's
   high ground uses Infiltration on a high ground tile: the wait icon on Camou, the arrow to the tile, hovering the
   tile hovers Camou; on the second client, units can move through the tile but not stop on it; at the end of the
   action phase Camou appears up there on both clients; save, load, the same.
6. **Clean-up** (always last, `/implementation-plan`): move what lasts into the permanent docs (gameplay-systems.md:
   `Teleport`, `Wait`, reservations, research-gated passives, the decisions above; architecture.md "Movement and
   occupation": movement profiles and reservations; testing.md: the blueprint's climber), update
   `docs/abilities.excalidraw` if a lifecycle changed, delete this plan and its references, trim the context files,
   and ask the user before deleting the local `camou-infiltration` branch.

Order: 1 → 2 → 3; 4 is independent of them; 5 needs 3 and 4.

## Open questions (for the user)

1. **How the data states climb costs**: a new modification with an up and a down cost (recommended), replacing the
   `ClimbsDown` flag, or flags that each mean a fixed cost?
2. **Several climbing modifications on one unit**: the cheapest cost per direction wins (recommended), or they add up?
3. **Graphs per profile**: every size for every profile (recommended to start; simplest), or only the sizes of units
   that can get the profile, if step 2's measurements show a noticeable cost on large maps?
4. **What an opponent sees of a reservation**: the arrow and the hover redirect for every player at all times
   (recommended, as "visible at all times"), or only where that player sees Camou or the tile (fog of war)?
