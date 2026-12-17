# Plan: Camou's Infiltration (`AbilityId.Camou.Infiltration`, `AbilityId.Camou.InfiltrationPassive`)

Status: **agreed (2026-12-16)**, the user's answers are under "Decisions". Step 1 merged (#126); step 2 dropped (the
nesting was no burden); step 3 merged (#127); step 4 merged (#128); step 5 (Teleport and Infiltration) in review. Steps are one PR each; the last
step deletes this plan (`/implementation-plan`).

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
- **Its pathfinding worked** (the user): climbing as a third graph dimension (`LowHighGroundConnector`: up/down
  costs; graphs per connector × team × size), with high and low ground always connected and a connection that isn't
  allowed weighted infinite (`IsConnectionTraversable`), directed weights per direction, `Point.ConnectedToLowGround`
  for an ascendable's last step, and its test scenarios: B290, B302, B314 (up ∞, down ∞), N290, N302, N314 (up 10,
  down ∞), Z290, Z302, Z314 (up 10, down 250), N170, Z170
  (`Pathfinding_ShouldCalculateHighGroundAndOccupation_ForEntitiesJumpingUpAndDown` and the ascendable cases), drawn
  in the user's sheet. Most of its ~1000 changed lines are indentation (file-scoped namespaces); the logic change is
  small. `main`'s pathfinding changed little since (`CanStandOn`, `GetPointsInReach`, `CanBeMovedOnAt`, JSON
  attributes on points), so it ports: step 1.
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
9. **The branch's pathfinding is migrated as it was**: its test scenarios 1:1, then its changes adapted to what
   `main` added since. A `GraphKey` refactor of `Graph.cs` is optional and comes after, if it helps.
10. **Climb costs in data**: a climbing modification with an up and a down cost replaces the `ClimbsDown` flag.
11. **Several climbing modifications on one unit**: the cheapest cost per direction wins.
12. **Graphs per connector**: every size for every connector (simplest).
13. **The reservation's arrow follows fog of war**: a player sees it while they see the teleporting unit or the
    reserved tile (the hover redirect with it).
14. **Only size 1 climbs for now** (2026-12-17): larger climbers wait until the content has one (the jump or straddle
    question below stays open until then; the skipped larger scenarios stay skipped).

## Design

### 1. Climbing: connector graphs in the pathfinding (the branch's design)

- **`LowHighGroundConnector`** (up cost, down cost; `int.MaxValue` = not allowed; `Default`: neither). Graphs exist
  per `Configuration.SupportedConnectors` × team × size (decision 12); the core derives the connectors from the
  content (every climbing modification in a `Buff`, see "Data" below).
- **In every connector graph** a high ground point is connected to the low ground points next to it, one weight per
  direction: the step cost plus the connector's extra cost, × √2 diagonally (decision 4), infinite when the connector
  doesn't allow it. An ascendable's last step (`Point.ConnectedToLowGround`) connects normally in every graph
  (a siege tower would be an ascendable). Queries that ask whether two points connect use
  `IsConnectionTraversable` (a connection with a finite weight both ways where the branch asked it; reach and
  standing check the direction they need).
- **Same occupation in every connector graph**: entities and high ground update all of them.
- **API**: `GetAvailablePoints`, `FindPath`, `GetPointById`, `CanStandOn`, `GetPointsInReach` and the cache key take
  the connector; `GetPointsInReach` follows the connector's connections, so a down-climber reaches down (decision 3).
  The core charges movement from the graph every peer shares (a `GetPathCost`, so `MovementRules.CostOf` stops
  recomputing it from tile weights). Point ids are per graph as today; a move's ids are resolved with the mover's
  connector, which is shared state on every peer.
- **Optional afterwards**: key `Graph`'s dictionaries by one `GraphKey` (connector, team, size) instead of nesting
  them, if working with the nesting is a burden (decision 9).

### 2. Data and core for climbing; research-gated passives

- **Data**: per-unit costs need values, not a flag: a new modification (e.g. `ClimbingModification`:
  `upCost`, `downCost`, null = not allowed) in `InfiltrationBuff`'s modifications (`downCost: 1`), replacing
  `EntityModificationFlag.ClimbsDown` (no other user; deleted; decision 10). Content change only (`data.json`, data
  hash), no event change.
- **Core**: a unit's connector comes from its active climbing modifications (several: the cheapest per direction,
  decision 11); `Movement`, `GameMap.MoveUnit`/`CanStandWhereItIs`, `Combat`'s reach and the units'
  pathfinding queries pass it; `Unit.Move` takes the cost from the pathfinding and sets `IsOnHighGround` from the last
  point as today. `GameMap` configures the pathfinding's connectors from the content.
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
  cursor is on a reserved tile, hovers the reservation's hover target instead of the tile's occupants; both only
  for a player who sees the unit or the tile (decision 13).

## Steps (one PR each)

1. **Pathfinding: climbing migrated from the branch** (`pathfinding/`). The branch's test scenarios 1:1 first,
   then its changes (connectors, `ConnectedToLowGround`, directed weights, `IsConnectionTraversable`, the DijkstraMap
   helpers) adapted to `main`'s `CanStandOn`, `GetPointsInReach` and `CanBeMovedOnAt` (each gets the connector);
   callers in the core and the engine pass `LowHighGroundConnector.Default` (no behaviour change in the game). Tests
   added where `main`'s additions meet climbing: standing and reach with a down-climber, a larger climber. Measure
   initialization time on the largest map with one and two connectors. *Verify:* pathfinding test projects, core
   tests and bot games pass; the Godot smoke test is clean.
2. **Optional: `GraphKey` refactor** of `Graph.cs` (behaviour-preserving), only if step 1 shows the nesting is a
   burden; otherwise dropped.
3. **Infiltration Passive** (data + core). The climbing modification and `ClimbsDown` removed; `Unit`'s connector;
   connector-aware `Movement`, `GameMap`, reach and movement cost; `ResearchGained` and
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
   persistent arrow and the hover redirect, both in vision only); data: `Infiltration` on Camou. Gameplay test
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
   tile hovers Camou; on the second client, the arrow shows only while Camou or the tile is in vision, units can move
   through the tile but not stop on it; at the end of the
   action phase Camou appears up there on both clients; save, load, the same.
6. **Clean-up** (always last, `/implementation-plan`): move what lasts into the permanent docs (gameplay-systems.md:
   `Teleport`, `Wait`, reservations, research-gated passives, the decisions above; architecture.md "Movement and
   occupation": connector graphs and reservations; testing.md: the blueprint's climber), update
   `docs/abilities.excalidraw` if a lifecycle changed, delete this plan and its references, trim the context files,
   and ask the user before deleting the local `camou-infiltration` branch.

Order: 1 → (2) → 3; 4 is independent of them; 5 needs 3 and 4.

## Step log

- **Step 1** (`feature/climbing-pathfinding`): the branch's pathfinding taken as it was and `main`'s later additions
  re-applied (`CanStandOn`, `GetPointsInReach` with the connector, reach following one direction; `CanBeMovedOnAt`;
  the JSON attributes; the core tests' `InternalsVisibleTo`). Not taken: the connector parameter of
  `CanBeMovedThroughAt` (nothing used it) and the branch's debug output. `Point.ConnectedToLowGround` and the new
  `Configuration` settings aren't serialized and `Point.IsAscendable` stays, so points in game events keep their shape
  (no save version bump). Scenario Z170's walls moved off the stairs' ends (they overlapped the stairs, which `main`'s
  later rule makes block the high ground above; same expectations). The branch's commented-out N302, N314, Z302, Z314
  (sizes 2 and 3) fail: they are a skipped theory now (open question 1). The core passes `Unit.Climbing` (always
  `Default` until step 3). Measured on a 100×100 map, 2 teams, sizes up to 3: `main` 1.5 s init, 98 MB, 20 high
  ground structures added in ~200 ms; migrated with one connector 1.5 s, 101 MB, ~285 ms; with two connectors 1.8 s,
  201 MB, ~490 ms.

- **Step 3** (`feature/infiltration-passive`): data `ClimbingModification(upCost, downCost)` (registered, visited as a
  no-op by the stat appliers) replaced `EntityModificationFlag.ClimbsDown`; `InfiltrationBuff` has
  `ClimbingModification(null, 1)`, `InfiltrationPassive` is on Camou with its description. Core: `Unit.Climbing` from
  its buffs (`MovementRules.Climbing`, cheapest per direction), `GameMap` configures the pathfinding with
  `MovementRules.ClimbingConnectors(content)` (Default plus every up × down combination), moves cost
  `IPathfinding.GetStepWeight` × terrain (`MovementRules.CostOf` with step weights; the same as before for every
  non-climbing step). `ResearchState.ResearchGained`; a `Passive` with research runs its on-birth effects when its
  born owner's player gains it (on the owner's peer, as events). Research needed by abilities applies whatever
  `ResearchEnabled` says (that option only unlocks selection items), so no option guard. Test blueprint: scout with the
  `Grapple` passive (research `Rope` in the core's study, buff `Grappling`). Scenario F10 covers climbing down (2
  movement straight, 2√2 step weight diagonally), melee down, a non-climber's infinite step and the research after
  birth on every peer.

- **Step 4** (`feature/wait-and-reservations`): core `Wait` (completes in its own `End` when its duration
  `HasCompleted`, not when it ends otherwise; `Completed` event; `NextBehaviour` applied with the wait's chain), shown
  by the generic `BehaviourNode`. Review (the user, 2026-12-17): no completion hook in the base `Behaviour`; the empty
  behaviour view subclasses (`Ascendable`, `Buff`, `ExtraAttack`, `HighGround`, `InterceptDamage`) removed for the
  generic view, the role of view nodes written down (architecture.md "View nodes"); reserved tiles block placement
  too (`PlacementRules.IsGenerallyValid`). `Reservation` + `GameMap.Reserve`/`Release`/`Reservations`,
  `Tile.Reservation` (`TargetIsUnoccupied` and placement refuse it; `Tile.IsOccupied` stays about entities), the
  pathfinding entity (no standing, passable for all or none). `TargetIsHighGround` (tile: high ground; unit: on high
  ground; other entities: no). The `BotChecks` invariant waits for step 5: no game makes reservations before
  `Teleport`.

- **Step 5** (`feature/infiltration-teleport`): core `Teleport` (`EffectChain.CreateEffect`): reserves the target
  (passable, hover target: the initiator), gives the wait, and on its completion releases and teleports if the
  effect's validators pass again and the unit can stand there; the wait ending otherwise only releases.
  `GameMap.TeleportUnit` (leaves, `Unit.TeleportTo`, occupies, sees, `CompleteMove(0)`), `GameMap.CanStandOn(unit,
  tile)`, `Reserve`/`Release` take the view; `IEffectHost` reserves, releases, checks standing and teleports
  (`EffectHost` gets the map and its view). `IMapView.ShowTeleport`/`ShowReservation`/`HideReservation`: the client
  moves the unit's view along the two tiles, keeps an arrow per reservation (own node, not cleared with the
  selection arrows) visible while the local player sees the unit or the tile, and hovers the reservation's hover
  target on a reserved tile. `GameSnapshot` has the reservations (format 2), so peers and replays compare them.
  `BotChecks` reservation invariant. Data: `Infiltration` on Camou. Test blueprint: the scout's `Vault` (teleport
  with the `Vaulting` wait). A targeted ability executes when its owner's action ends: the tile is held from then.
  Not done: a teleport-specific `CommandContracts` contract (the generic queued-ability contract, the invariant and
  the peers' snapshot comparison cover it; the bots never build Camou anyway, an existing signal) and the smoke save
  (needs a recorded game: asked of the user).

## Open questions

1. **How larger units climb** (deferred, decision 14). The branch's size 2 and 3 scenarios (N302, N314, Z302, Z314) expect a larger footprint
   never to cover both levels, yet the high ground beyond to be reachable: a larger climber jumps from a footprint
   fully on the low ground to one fully on the high ground (2 or 3 tiles), which the graphs don't connect. Options:
   (a) **jumps**: connect those footprints in the larger graphs (the scenarios as drawn; the core then moves along a
   path with a step longer than a tile: cost by length, the move's animation and vision); (b) **straddling**: a
   footprint may cover both levels when the connector allows the climb in at least one direction (a one-line change;
   the climb cost is charged once, when the footprint's corner point changes level; a unit could stop half way up;
   the scenarios' expectations change); (c) only size 1 climbs until a larger climber exists in the content.
