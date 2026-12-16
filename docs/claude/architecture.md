# Architecture

Source of truth is the code; this is a map of it. Diagrams for humans: `docs/turns.excalidraw` (turn/phase
handshake) and `docs/abilities.excalidraw` (ability lifecycle per type).

## Process model: one Godot project, three entry modes

`app/startup/Startup.tscn` (main scene) checks OS feature tags:

- `client` → `ClientStartup` → `MainMenu` → `ClientLobby` → `ClientGame`
- `server` → `ServerStartup` → `ServerLobby` → `ServerGame` (runs headless; deployed to a GCP VM, see README)
- neither (running from editor/Rider) → `DebugQuickStart` (starts a local `server.exe` from the project root via
  `Server.RunLocalServerInstance()` and joins it). `server.exe` must be exported to the project root with feature tag
  `server`.

Networking is Godot ENet high-level multiplayer: `Constants.ENet` (port 3000, server peer id 1, max 2 players).
`Constants.ENet.SetLocalServer()/SetRemoteServer()` picks 127.0.0.1 or the GCP IP.

## Autoloads (`project.godot` → `app/shared/static`)

| Autoload | Role |
|---|---|
| `ContentData` | Reads `res://data/data.json` into `Blueprint`; holds the current `Save`. `GetEntityBlueprintById` |
| `Network` → `Client`, `Server` | RPC plumbing for lobby/registration; `ResetNetwork()` resets players + blueprint |
| `Config` | User settings persisted to `user://` |
| `ClientState` | Client-only view state (flattened view, movement/attack overlay toggle, UI loading) and the local presentation events (validation messages, tile focus, targeting, z-index, flatten, overlay) |
| `Players` | Lobby/game players (`Player`: Id = peer id, `StableId` = stable across reconnects/saves, Team, Faction; `IsAi`: an AI seat, whose Id no peer has, see `AiSeats`) |
| `GameMetrics` | Writes the rows the core `Metrics` publishes (the local player's stats per turn) as CSV; `ClientGame` calls `TrackGame`/`StopTracking` with its context |

`GameContext` (`app/shared/game/context/`) holds one game's services — `IGameSession` (the core `Game`), `ITurnQueries` (`Map`),
`IEntityQueries` (`Entities`), `IMapQueries` (`ClientMap`), `IResourceService` (`ResourceLedger`, core),
`IResearchService` (`ResearchState`, core) — plus the core `Game` itself (`Game`: effects, tracked entities by passive). Created in `GameNode._EnterTree` (before children
are readied) and dropped with the game; client-only services throw on the server. `GameNode` is the composition root: it creates the core
`Game` (`GameNode.Game`: session facts, the perspective — the local player on a client, none on the server —, players,
`ResourceLedger`, `ResearchState` and `EntityRegistry`, from the `ContentData` blueprint + `Players`), builds the context from it
and calls `Resources.Initialize(ledger, context)` (the engine adapter). Rules ask the context's
`Session.Perspective` for the local player, not `Players.Instance.Current`. It is passed explicitly: `ClientGame` → `ClientMap.Initialize(event, context)` → `Entities.SetContext` →
`UnitNode/StructureNode.InstantiateAsChild(..., context)` → `EntityNode.Context`; `AbilityNode.Context` and
`BehaviourNode.Context` are their owner's; `Effects` chains carry it (`new Effects(context, ...)`, chained effects
inherit); core objects attached to the game get its `GameNotifications` (`Game.Notifications`). Serialized
ability focuses (core `*Focus`) are plain data: the ability node turns one back into its activation request
(`ToActivationRequest(focus, forRequeue)`). UI nodes inside the
game scene use `this.GetGameContext()` (`NodeExtensions`, engine-side); content definitions come from `ContentData`. Game-rule notifications are core domain
events on the game's core objects (`TurnFlow`, `EntityRegistry`, `GameMap`, `IResourceService`, `EffectContext`).

`GameContext` is deliberately **app-side, not core**: its services still expose node types (`EntityNode`, `ActorNode`,
`Tiles.TileInstance`, `PassiveNode` keys) and `IMapQueries.GetGlobalPositionFromMapPosition` returns a Godot `Vector2`
(a presentation concern leaked into `TargetNode`, marked TODO). Target: core gets a Godot-free game state + service
interfaces over core/data types only; the app's `GameContext` becomes the per-game composition root owning that core
state plus engine-only services, and nodes become views. Done so far: resources and research (step 3, first slice);
entity/map/turn services follow as those systems move. Pattern for a moved system: the rules become a plain core class
with C# events and explicit methods (no `ContentData.Instance`, `Players.Instance`, `Log`); `GameNode` constructs it
(usually as part of the core `Game`); a thin node (if needed) adapts it to the engine, and its listeners subscribe to its
events where they subscribed before (handler order matters for replays).

## Lockstep game events (the core multiplayer model)

**The server does not simulate the game.** Each client runs the full rules simulation; the server is an authoritative
*relay and coordinator* that orders events, resolves conflicts and gates phase transitions.

```
Client input/UI ──(C# event)──> ClientGame.RegisterNewGameEvent(IGameEvent)
     └─ RPC OnRegisterNewGameEvent(json) ──> ServerGame: dedupe by Id, append to Events,
                                              RPC OnNewGameEventRegistered(json) to ALL peers (incl. sender),
                                              ServerGame.ExecuteGameEvent (coordination only)
ClientGame.OnNewGameEventRegistered: dedupe, append to Events, EnqueueGameEvent
Game._Process -> ExecutePendingEvents -> ClientGame.ExecuteGameEvent -> core Game.Apply(event, host: ClientGame)
```

- The **ordered event queue** is the core `GameEventQueue` (`Game.Events`): it records every event of the game (what
  a save holds), drops duplicates, runs saved events (`Load`) before live ones (`Receive`), holds the "loading a saved
  game" state (the game sends no requests while loading; `SaveLoadingFinished`) and waits after `MapCreatedEvent`
  until the host is ready. `GameNode` (shared base of `ClientGame`/`ServerGame`) drives it in `_Process` in
  time-sliced batches (`Iterate.Allowed`, ready once `Initialized`) and holds serialization (`EventToString`/
  `StringToEvent` via `GameNode.EventSerializer`, see "Event serialization" below). The server records events
  (`Record`) and executes its (coordination-only) events immediately on receipt.
- Clients apply events through the core **`Game.Apply(event, host)`**, a `switch` on event type that applies the core
  rules itself (turn events incl. cancelling rejected candidates, attacks, unit moves, seed/game id) and hands the
  parts that are not core yet to its `IGameHost` (`ClientGame`: the map's views, initialization extras, showing
  placed entities and a lost game, sending new events such as ability execution acknowledgements). `ServerGame.ExecuteGameEvent` is the server's coordination `switch`.
  **A new event type must be added to whichever needs it** (both, often).
- Server-originated events (e.g. `MapCreatedEvent`, `EntityPlacedResponseEvent`, `ActionPhaseStartedEvent`) go through
  `ServerGame.OnRegisterServerEvent`, same pipeline.
- Request/Response pairs (`...RequestEvent` from a client, `...ResponseEvent` from the server) are used when the
  server must aggregate all players first (planning end, action end, entity placement conflicts).
- Determinism: `InitializationCompletedEvent` carries the server's seed, and each core `Game` seeds its own
  `SharedRandom` (`Game.Random`) with it, so several games can run in one process. Rules must only use the game's
  `SharedRandom` (passed to them, e.g. through `GameWorld`), and
  must not depend on frame timing, dictionary ordering of unordered sets, or local-only state (e.g. which player is
  "current") when computing shared outcomes. Frame-timing traps found so far: deferred turn-flow events (removed: they
  are synchronous now) and rules running when `QueueFree`d nodes left the tree at the end of the frame (removed:
  destruction and behaviours' end work run in the core; views that list children still skip
  `IsQueuedForDeletion()`). The runner's shuffled delivery and the Godot smoke test's live delivery replays detect new ones. Some executions must run for one player only (e.g. the owner requests
  the execution, every peer executes the focus) — see abilities diagram notes.
- Saves: the core `Save` (game id, map, players, list of serialized events, `GameVersion`, `DataHash`; `Save.Of(game,
  ...)`, `ToJson`/`FromJson`) is due at the start of every planning phase (`Game.SaveDue`, not while loading), and
  `ClientGame.SaveGame()` writes it to `user://saves/<GameId>.save`. Loading = replaying the events.
  Consequence: **changing an event's schema breaks old saves** — bump `Save.CurrentGameVersion` when doing so. Content
  changes (`data.json`, tracked by `DataHash` = `Blueprint.ComputeHash`) can make replays diverge without errors. The
  lobby logs a note when a loaded save's version/hash differs from the current one. Saves created before 2026-12-06
  have no version info (fields are null). Replay pauses after `MapCreatedEvent` until `Game.Initialized` is true
  (client: map/pathfinding/entities finished initializing over several frames; server: immediately), because later
  events rely on lookups such as `GameContext.Entities.GetEntityById`. `ClientGame.SavingEnabled` (default true) is
  switched off by tools that replay saves.

Event classes live in the core: `core/Events/XxxEvent.cs` (namespace `LowAgeCore`), implementing `IGameEvent`.

### Event serialization

`GameEventSerializer` (core) = Newtonsoft `TypeNameHandling.Auto` + `GameEventTypeBinder`:
- **Allowlist** — only `IGameEvent` and `IAbilityFocus` implementations from the core and the game assembly (the
  focuses are core types, e.g. `BuildFocus`) plus `AllowedFrameworkTypes` (`System.Int32[]`). Events come
  from other peers over the network; unrestricted type names would let a peer instantiate arbitrary .NET types on the
  server or other clients. Anything else fails with "not an allowed game event type".
- **Stable names** — written as the type name without namespace/assembly (`"$type":"UnitMovedAlongPathEvent"`), read by
  name ignoring the assembly, so saves from before the binder (`"Name, LowAge"`, ≤ v0.6.3) still load and types can move
  between projects/namespaces. Renamed types need an entry in `GameEventSerializer.LegacyNames` (e.g. the focuses
  that were nested in their ability nodes until v0.6.4: `BuildNode+Focus` → `BuildFocus`).

## Turn and phase flow (`core/Turns`)

Rules in the core: `TurnFlow<TActor>` is one peer's side (turn, phase, initiative queue, the local player's end
requests and resolutions; `TActor` is `ActorNode` via `ITurnActor` until entities move to core), `TurnCoordinator` is
the server's side (waits for all players / ability acks, cancels overlapping candidates, hands out entity creation
tokens, decides phase and action ends; raises its decisions as game events). It is part of the core
`SessionCoordinator`, the server's session rules: creating the map from a `MapDefinition` (starting areas reserved or
shuffled with the session's `SharedRandom`; the engine's `Creator` reads map images into one, tests read text grids),
the initialization handshake (`ClientFinishedInitializingEvent` from every player → `InitializationCompletedEvent`
with the seed and a game id, once), the coordination switch, and raising nothing while a save loads. `ServerGame`
passes it every event and relays what it raises. The `Turns` node (`app/shared/game/turns`) only exposes a peer's
flow (listeners subscribe to the flow's synchronous notifications through `GameContext.TurnFlow`).

Turn 0 is initialization only. Then per turn:

1. **Planning phase** (simultaneous): players place candidate entities, queue planning abilities (build, research,
   ...). Pressing *Next turn* sends `PlanningPhaseEndedRequestEvent` (with candidate entity positions).
2. Server waits for all players, cancels overlapping candidates from different players, emits
   `EntityPlacedResponseEvent`s + `PlanningPhaseEndedResponseEvent`.
3. Each client raises `PhaseEnded`, executes planning abilities (each execution: `AbilityExecutionRequestedEvent` →
   every client executes → each replies `AbilityExecutionCompletedEvent`), then sends `PlanningPhaseEndResolvedEvent`.
4. When all resolutions + ability acks are in, server emits `ActionPhaseStartedEvent`.
5. **Action phase** (sequential): clients compute the initiative queue identically; the actor in action's owner moves
   (`UnitMovedAlongPathEvent`), attacks (`EntityAttackedEvent`), uses abilities. *Next* → `ActionEndedRequestEvent` →
   each client resolves action end (`ActionEndResolvedEvent`) → server, once all resolved and ability acks complete,
   emits `ActionEndedResponseEvent` → next actor. Empty queue → next planning phase.

The core turn flow's `PhaseStarted/PhaseEnded/ActionStarted/ActionEnded` (`Context.TurnFlow`, owned by the core
`Game`; formerly `EventBus` events) are the hooks most rules (cooldowns, durations, requeues,
passives) react to. All four are **synchronous**: they run when the core `TurnFlow` raises them, inside the game
event that changes the phase or action. Until core step 6 (2026-12-10), `PhaseStarted` and `ActionStarted` were
deferred to the end of the frame and the event queue waited for them (`HasPendingDeferredEvents`, added 2026-12-06
against frame-timing desyncs). Making them synchronous changed two orders, neither visible in the verification saves:
when the action phase starts, its `PhaseStarted` handlers (durations ending, income, requeues) now run *before* the
initiative queue is built; and with an empty queue (or turn 0) the action phase's `PhaseStarted` now runs before its
`PhaseEnded` instead of after it.

## Client composition (`app/client/game`)

`ClientGame` owns and wires (in `ConnectSignals`/`DisconnectSignals`):
`ClientMap` (`map/`: `Tiles`, `Entities`, pathfinding, fog/shadowcasting, focused tile, placement), `Camera`,
`Mouse` (Godot signals — engine boundary), `Interface` (`interface/`: entity panel, ability buttons, initiative,
resources, selection, turn panel, info text). UI talks to the map via C# events wired in `ClientGame`; rules notify UI
through the core domain events (UI looks them up with `GetGameContext()`) and `ClientState`. `Entities` owns all `EntityNode`s and turns ability execution requests into game events.

The host's client also plays the AI seats (`ClientGame.HostAiSeats`): see "AI player" below.

## Movement and occupation (`pathfinding/multipurpose` first)

Where a unit can move or pass and what blocks it is decided by the pathfinding library `MultipurposePathfinding`
(`pathfinding/multipurpose`, pure .NET, on `DijkstraMap`): one graph per team and per unit size (MxM), points on the
low ground and on high ground, terrain weights, occupation (entities given with their own rules:
`PathfindingEntity.CanBeMovedThroughAt` / `CanBeMovedOnAt` / `AllowsConnectionBetweenPoints`, per team), high ground
and ascendables (paths up, closable like gates), and diagonals. A unit's footprint is its point and the highest point
at each of its other positions. A point is passable for size s when that s×s footprint is passable for every entity
nearby and its heights connect smoothly (`GetAvailablePoints`, `FindPath`); a unit can stand on it when every entity on
the footprint lets it stop there (`CanStandOn`: e.g. it passes through allies but can't stop on them). So a larger
unit may stand partly on an ascendable high ground, from the high ground or from the low ground: an ascendable step
connects to both, so such a unit interacts with the entities on both levels (the user, 2026-12-15 and 2026-12-16).
What an entity reaches (melee targets, `Unit.GetAttackTargetTiles`) is `GetPointsInReach`: from each point of its
footprint along the connections between neighbouring points, going on only through points its team can pass (a
reached point may hold an enemy or a structure). So melee needs a path to its target, also for a distance over 1:
nothing from high ground without a path down (and nothing up there from below), both levels from an ascendable step,
nothing past a structure or an enemy (the user, 2026-12-16; a closed ascendable connects only its allies). Ranged
attacks ignore paths.

Open question (2026-12-16): whether a unit as a whole is on high ground (`Unit.IsOnHighGround`: its high ground buff,
fall damage, sprite height, validators such as "low ground only") is decided by its primary point today, which suits
2×2 units but not larger ones. Proposed: by its footprint, e.g. at least half of its tiles on high ground; what it
reaches and where it stands already go by each tile of its footprint.

The core wraps it: `GameMap` (`core/Map`) feeds it the entities (`AddOccupation` / `RemoveOccupation`, high ground and
ascendables from `HighGroundProvider` behaviours) and puts its points onto the `TileGrid` tiles; `TileGrid` keeps each
tile's occupants (`GetOccupiedTiles`: a unit occupies its footprint's tiles, any other entity the low ground ones);
`Movement` (`core/Game/Rules`) asks it for the reachable points (`GetAvailableMoves`) and keeps those the unit can stand
on (`CanStandOn`, the pathfinding's). When a high ground's provider is destroyed (`Destruction`), the units on it drop
to the low ground with fall damage, and a larger unit on the low ground standing partly on it just occupies the low
tile there.

**For any change or bug about movement, occupation, unit size or high ground, look at the pathfinding first**: fix it
there, with a test in `MultipurposePathfindingTests` (`PathfindingPipelineTests`), and only then see what the core
still needs. Its complex scenarios are drawn in a Google Sheet (link in `PathfindingPipelineTests`, legend in the
file and in the sheet's Legend tab): Claude can read it (shared by link; values through
`.../export?format=csv&gid=0`, colours only in the browser) but doesn't edit it (no Sheets connector; the drawings
rely on fill colours); for a new or changed scenario, draw its grids in the test (legend symbols) and give the user a
CSV block in the sheet's layout to paste and colour.

## AI player (`ai/LowAgeAI`)

An AI seat is a player the computer plays. As the core entity model's design expects ("Perspectives" in
core-entity-model.md), it is a core `Game` from its seat's perspective (it sees only what a human in the seat would)
plus a controller that gives commands like a human client: its commands are ordinary events, so saves and replays need
nothing special. Decided with the user (2026-12-15): AI seats run on the host's client; the first opponent is the
random bot (a stronger AI is a later plan: a strategy layer, difficulty levels measured by bot games); saves remember
AI seats and a human can take one over; setups are one human against AIs or mixed games, not AI-only games.

- **The AI project** (pure .NET, on the core only): `RandomBot` decides random legal commands through its game's
  `LocalPlayer`, every decision a probability in `BotWeights`, written as sequences of steps (`IAiDecisions`: any other
  decision maker can take its place). `AiController` takes one step per tick, only once its game applied every event
  it requested, and reacts to its game's turn flow: it plans once per planning phase and acts once per action of its
  player's actors; a decision ends with the phase or action it was made for. `AiPlayer` is a seat: its own `Game`
  (with a `NullGameHost`/`NullMapView`) and its controller, fed events (`Receive`, `Load` for a save) and ticked with
  the time that passed. In the action phase it waits at least `ActionStepDelay` between its steps and before acting
  when one of its actors comes into action, so humans can follow it; in the planning phase it never waits, and one tick
  takes up to `PlanningStepsPerTick` steps while they request nothing to wait for. `AiSeatHost` holds a session's AI
  seats: each gets its own copy of every event its host receives, as it travelled (no seat shares an object with
  another game), and their requests go out through one event.
- **The host** is the player who starts the game (`Client.StartGame` sends its peer id with the session's options:
  `Client.HostId`, `IsHost`). Its `ClientGame` creates the `AiSeatHost`, gives it every event it receives, sends the
  seats' requests to the server like its own and ticks it every frame with the frame's time and the host's "AI Speed"
  setting (`Config.AiSpeed`, `AiActionStepDelay`); continuing a save, the seats load its events first.
- **The server** treats an AI seat like any player (it waits for its phase ends and acknowledgements), except that it
  doesn't wait for it to load; it ends the game when the host leaves while AI seats remain, when only AI seats remain
  or when fewer than 2 players remain (`AiSeats.GameEndsWhenPlayerLeft`).
- **The lobby** lists AI seats with the humans (`Player.IsAi`, an id no network peer has, `AiSeats`); any player adds,
  removes or edits one through the server, which tells every peer. Saves record AI seats (`SavePlayer.IsAi`); with a
  save loaded, the AI seats are the save's AI players no human chose as their original player
  (`Server.SyncSaveAiSeats`): choosing one takes it over, and a save's AI seat can't be removed. AI players' names are
  marked " (AI)" wherever they are shown (`AiSeats.DisplayName`).
- **Tests:** the runner's sessions can have AI seats hosted by a human peer (`ScenarioBuilder.WithAiSeatsHostedBy`,
  ticked with `Session.TickAiSeats`/`RunWithAiSeats`, compared with the peers' games at every sync point) and continue
  saves (`ScenarioBuilder.Continuing`): scenarios in section K (testing.md). The bot games play the same controller.

Open points:
- A host with several AI seats runs several full games, and a seat applies what it received at once when ticked (e.g.
  its map's initialization): fine on today's maps, to be watched on large ones.
- A human who leaves a game that goes on (2 or more players remain, e.g. the host and an AI) leaves a seat the session
  still waits for (its phase ends), as for any player who leaves: to decide (end the game, or let an AI take it over).

## Layering: refactor toward an engine-independent core (in progress)

Goal (agreed 2026-12-06): all game rules and state in plain .NET (`core/`, project `LowAgeCore`, no Godot reference),
Godot nodes become views/adapters, so the engine or a 3D client can be swapped and the game can be simulated headlessly
(scenario tests, random-player bot). Every step must be behaviour-preserving: the runner scenarios and bot games pass
unchanged and the Godot smoke test (`tools/save-replay/Invoke-SaveReplay.ps1`) stays clean. (Until 2026-12-15 the
gate was the save replay baselines of 20 recorded games; see testing.md.)

| Layer | Today | Target |
|---|---|---|
| `core/` (pure .NET) | `ValidationResult`, `SharedRandom`, `Player`, `ActionEconomy`, `IsometricRotation`, `TargetType`, `MovementRules`, `ResourceCalculator`, `IncomeProvider`, `ResourceLedger` + `IResourceService`, `ResearchState` + `IResearchService`, `TurnFlow` + `TurnCoordinator` + `ITurnActor`, `ActorStats` + `Stat`/`CombatStat`/`AttackStat`, `EntityLifecycle`, `StructureFootprint`, `DamageTypeResolver`, `Behaviour` + `Buildable<THelper>`/`Buff`/`ExtraAttack`/`Income`/`InterceptDamage`, `ModificationApplier`/`ModificationRestorer`, `Ability` + `AbilityValidator` + `AbilityReservationResult`, `EndsAt`, `Amount`, `IClassFromBlueprint`, all game events + `GameEventSerializer`/`GameEventTypeBinder` | All game rules + state, event application, AI/test harness |
| Other pure .NET | `data/`, `common/`, `pathfinding/` (referenced by core); `ai/` (the AI player, on core only) and `runner/` (headless games, on core and ai) | Same |
| Godot-coupled rules | Entities/abilities/behaviours/effects as nodes or node-dependent classes (`EntityNode`, `AbilityNode`, `BehaviourNode`), tiles in `Tiles` (global events: removed, now core domain events) | Thin adapters/views over core objects |
| Engine/presentation | Rendering, UI, input, camera, scenes, ENet transport | Same, replaceable (e.g. 3D client) |

Conventions for `core/`: one namespace `LowAgeCore` (folders organise files only), file-scoped namespaces, imported
globally by the game and test projects. Core types must not depend on nodes; give them what they need via parameters/interfaces
(e.g. `ActorNode` configures its `ActionEconomy`). Rule constants live in core (`MovementRules.SearchIncrement`;
`Constants.Pathfinding.SearchIncrement` aliases it). Core code never refers to the engine layer, not even in comments.
A core class whose configuration is a data blueprint implements `IClassFromBlueprint<TBlueprint>` (`core/Common`; the
engine-side equivalent for nodes is `INodeFromBlueprint`): it takes the blueprint as its first constructor parameter
and exposes it read-only as `Blueprint`, holding only runtime state on top. One data blueprint type maps to one core
class, which also takes the blueprint's **name**: `Data X → core X → Godot XNode` (e.g. `EndsAt` → `EndsAt` →
`EndsAtNode`; nodes keep the `Node` suffix because they live in the global namespace). Today: `EndsAt`, `Stat`/
`CombatStat`/`AttackStat`, `Amount`, `Ability`, `Behaviour` and its subclasses `Buildable<THelper>` (generic over the helper type), `Buff`,
`ExtraAttack`, `Income`, `InterceptDamage` (core
subclasses follow the data blueprint hierarchy). Not blueprint-configured (deliberately
without it): `ActorStats` (composes the stat objects from a stat list), `StructureFootprint` (uses only part of the
`Structure` blueprint; becomes part of a future core `Structure`), `ActionEconomy`, `EntityLifecycle`, turns, and the
`ResourceLedger`/`ResearchState` services (they read the whole content `Blueprint` as a database, not one item).
`IncomeProvider` is a registration record built from an `Income` blueprint by `IncomeNode`.

Namespaces: one per project — all core types are in `LowAgeCore`, all data domain types in `LowAgeData`
(`LowAgeData.Collections` stays separate: its `Abilities`/`Behaviours`/`Effects` would clash with game nodes); folders
are for organisation only. Global usings: the game and test projects import `LowAgeCore` and `LowAgeData` and have the
aliases `Core` and `Data`; the core project imports `LowAgeData` and has the alias `Data`. Same-name types:
- core files: plain names are the core types (own namespace wins); the blueprint is `Data.X` (`Data.EndsAt`).
- game and test files: both namespaces are imported, so a name that exists in both is ambiguous (CS0104); write
  `Data.X`/`Core.X`, or alias the one the file uses plainly (`using EndsAt = LowAgeCore.EndsAt;`). The same goes for
  data names that clash with Godot (`using Resource = Godot.Resource;`). Inside `namespace LowAgeTests.Core` the name
  `Core` means that namespace, so tests there use `LowAgeCore.X`.
Types that differ only in generic arity don't clash (`Buildable` vs `Buildable<THelper>`).

Plan / status:
- 2a ✔ `LowAgeCore` project with the already Godot-free classes.
- 2b ✔ per-game `GameContext` with typed services, passed explicitly (entities ← `Entities`; abilities, behaviours,
  effect chains ← owner; `ValidationHandler`/`TriggerHandler` ← caller; `AbilityValidator` items take single
  services; ability `Focus.ToActivationRequest(context)`); `GlobalRegistry` deleted. UI uses `node.GetGameContext()`.
- 2c ✔ `EventBus` clean-up: request-style events → service commands (`IResourceService.RequestPayment/RequestGain/
  RegisterIncomeProvider/UnregisterIncomeProvider`, `IResearchService.GainResearch`; interfaces renamed from
  `*Queries`); client view events (`ValidationError`, `NewTileFocused`, `EntityTargeted`, `EntityZIndexUpdated`,
  `When/AfterFlattenedChanged`, `MovementAttackOverlayChanged`) moved to `ClientState`.
- 2d ✔ `GameEventTypeBinder` (allowlist + stable names, v0.6.4) and all game events, `IGameEvent` and `IAbilityFocus` moved
  to `core/Events`.
- 3 move systems one by one, nodes become views; then scenario builders + headless random-player bot on top of core.
  - ✔ resources (`ResourceLedger`; the core `Game` starts each phase's income) and research (`ResearchState`; the
    `Researches` node was removed), with core unit tests on real content data (`tests/core-tests/Core`).
  - ✔ turns: `TurnFlow` (a peer's turn/phase/initiative queue; `Turns` node is its adapter) and `TurnCoordinator`
    (the server's phase coordination, moved out of `ServerGame`), with core unit tests. `ITurnQueries` (implemented
    by `Map`, exposes `ActorNode`) stays app-side until entities move.
  - ✔ stats: `ActorStats` (an actor's combat stats and attacks with their modifications, plus the vitals rules: heal,
    shields-then-health damage, armour, attack bonus damage, vitals while being built), with core unit tests. The
    stat nodes were removed; `ActorNode.StatBlock` holds the core object and `ActorNode` keeps the orchestration
    (behaviour damage interception, `EventBus` notifications, destruction, health bars).
  - ✔ entity rules: `EntityLifecycle` (`EntityNode.Lifecycle`: placement → candidate → placed → completed, placement
    validity, cost, destroy guard), `StructureFootprint` (`StructureNode.Footprint`: size, center point, walkable
    areas and their rotation), `IsometricRotation.RotatedClockwise()`, `DamageTypeResolver` (special damage types →
    melee/ranged/pure; attack damage is passed in as lazy callbacks because computing it raises notifications). The
    former Godot-dependent `StructureNodeTests` are now core `StructureFootprintTests`, and `EqualityTests` use fakes.
  - ✔ build progress: core `Buildable<THelper>` (the Buildable behaviour's cost, payment, helper efficiency, remaining
    turns and vitals gained per step); `BuildableNode` is its adapter. Core unit tests on real content data.
  - ✔ durations: core `EndsAt` (`core/Common`; the countdown of a data `EndsAt` for behaviour durations and ability
    cooldowns). The
    `EndsAtNode` stays as its thin adapter so it subscribes to the phase/action/destroyed notifications at the same
    point in the tree lifecycle as before (`EventBus` handler order matters for replays); it filters the owner's
    actions and forwards. Core unit tests. Added `IClassFromBlueprint` and the `Data X → core X → Godot XNode` naming
    (`Duration`, `ActorStat`s and `BuildProgress` were renamed to their blueprint names).
  - ✔ behaviour stacking: core `Behaviour` (its duration as a core `EndsAt`, the stack of same-blueprint behaviours on
    an entity, what happens when one of the same blueprint is added — stack, or end the added one — and duration
    resets). `BehaviourNode` adapts it (`CreateBehaviour()` is overridden by `BuildableNode` to create the core
    `Buildable<BuildNode>`); `EndsAtNode` can adapt a core `EndsAt` owned by another core object. Triggers and
    conditional effects stay on the node until effects move.
  - ✔ effect amounts: core `Amount` (flat + multiplier of the inherited amount or of an actor's health/vitals/missing
    health/missing vitals). `AmountNode` adapts it: it resolves which actor a location refers to in the effect chain.
    The effect classes themselves stay app-side: they are thin orchestration over entities, and their targeting and
    filters work on entity/tile nodes (they move with the core entity/map model).
  - ✔ behaviour rules: core `InterceptDamage` (intercepted types, interceptions left, damage dealt instead), `Buff`
    (initial/final stat and attack modifications, restored on end when configured; via core `ModificationApplier`/
    `ModificationRestorer` over `ActorStats`), `ExtraAttack` (grants/revokes attack actions on the core
    `ActionEconomy`), `Income` (creates its `IncomeProvider`). Each node overrides `CreateBehaviour()`. Stays
    app-side: modification flags (on `EntityNode`), triggers and conditional/initial/final effects (effect chains),
    `HighGround`/`Ascendable` (pathfinding and map).
  - ✔ ability state and validation: core `Ability` (cooldown as a core `EndsAt`, disabled state, consumable/
    non-consumable cost split; `AbilityNode` adapts it), the core `AbilityValidator` with all checks that need only
    core types (`ActorHasEnoughAction` takes the `ActionEconomy`, `HelpApplicableAndAllowed<THelper>` the core
    `Buildable<THelper>`), `AbilityReservationResult`. App-side: `AbilityValidatorNode` (checks on entity nodes and
    effect chains) and the activation/execution/requeue lifecycle of `ActiveAbilityNode` (focus queue, reservations,
    phase and action boundaries), which is interleaved with entity nodes, the local player and focus types.
  - **next: the core entity/map model**, designed in [core-entity-model.md](core-entity-model.md) (decisions of
    2026-12-09: core root `Game`, one `Game` per perspective, baseline deviations decided one by one; steps 0–7). Everything that is still app-side is
    blocked on the same thing: rules that operate on `EntityNode`/`ActorNode`/`Tiles.TileInstance` objects, which
    core cannot reference. That covers effect chains and their targeting/filters (`Effects`, `EffectNode`s,
    `FilterEvaluator`, `ValidationHandler`, `TriggerHandler`), entity modification flags, the ability activation/
    execution/requeue lifecycle and focus types (`ActiveAbilityNode`, `*Node.Focus`), placement validity, movement,
    occupation and high ground (`Tiles`, `HighGroundNode`/`AscendableNode`, pathfinding), `Entities`/`Map` and their
    `GameContext` services, and `EventBus`. Moving them needs core entity and tile types that own the state
    (position, size, player, lifecycle, stats, behaviours, abilities) with nodes as views, core query services
    (`IEntityQueries`, `IMapQueries`, `ITurnQueries` over core types; `GameContext` moving to core), core domain
    events replacing `EventBus`, and a way to keep the `EventBus`/node-lifecycle handler order deterministic
    during the transition (the save replay is the safety net). Then scenario builders and the headless random
    player bot.
  - ✔ step 0 of [core-entity-model.md](core-entity-model.md), namespaces and renames: one namespace per project
    (`LowAgeCore`, `LowAgeData`) with global `Core`/`Data` aliases (see the conventions above); renamed the `Data`
    autoload to `ContentData`, the `Game` node to `GameNode` (its scene root keeps the node name `Game`: RPCs need the
    same node path on client and server) and the data research definition `Research` to `ResearchDefinition` (the
    ability `Research` keeps its name, it is serialized by name in `data.json`). `data.json`, its hash and saves are
    unchanged (data types are serialized by simple name).
  - ✔ step 1, core entities: `Entity` → `Actor` → `Unit`/`Structure` (`core/Entities`) own the entity state (instance
    id, creation token, player, primary position, size, lifecycle, modification flags; actors: stats, action economy,
    attributes, rotation, heal rule; structures: footprint). Each node creates its core entity in `SetBlueprint`
    (`CreateEntity()`), exposes it (`EntityNode.Entity`, `ActorNode.Actor`, `UnitNode.Unit`, `StructureNode.Structure`)
    and delegates its properties to it. Still on the nodes: behaviours, abilities, working-on, the damage pipeline
    (needs behaviour interception and effect chains) and everything map-related.
  - ✔ step 2, entity registry and initiative: core `EntityRegistry` (`GameContext.EntityRegistry`; `Entities` adds
    and removes core entities in step with its node map, so the dictionary-based enumeration order is the same) and
    core `InitiativeOrder` (initiative roll, ordering and the rotating player priority for ties; generic over the
    actor type, `Entities` passes its nodes and the "working on a planning action" exclusion). `IEntityQueries` still
    returns nodes until effects and abilities move; a core `ITargetable` follows with the core map (the app's
    `ITargetable` still carries the abilities targeting it).
  - ✔ step 3, core map: core `Tile` (blueprint, position, target type, pathfinding point, occupants, players that see
    it; a high-ground tile is visible when the ground below is) and `TileGrid` (`IMapQueries.Grid`: ground and
    high-ground tiles, terrain, dilation, high-ground tiles following pathfinding, vision with circle or shadow-cast
    line of sight), `ShapeExtensions` (shape → positions), `ShadowCast`, `PlacementRules`. `Tiles.TileInstance` is now
    a view of a core tile (sprite offset, abilities targeting it, occupant nodes mirrored with the core occupants,
    revealing/hiding them for the local player via per-tile vision callbacks, so the order of reveal calls is
    unchanged). Still app-side: pathfinding itself (`ClientMap`, initialised over several frames), the high-ground
    behaviours and the node-based movement/attack checks — they move with the behaviours and effects that use them.
  - ✔ step 4a, conditions, filters and triggers: core `ValidationHandler`, `FilterEvaluator`, `TriggerHandler`
    (`core/Logic`) over core targets (`ITarget`: core `Entity` and `Tile`, each with a core `TargetedBy` set mirrored
    by `TargetNode`), the effect chain seen through `IEffectHistory` (implemented by the app's `Effects`), result
    validators' searches through a callback; core `Entity.Behaviours` (kept in step with the `Behaviours` container),
    core `Unit.IsOnHighGround`. Adapters: `ValidationHandlerNode`, `TriggerHandlerNode` (subscribes to `EventBus` as
    before).
  - ✔ step 4b, effects: core `EffectChain` and `Effect` → `Damage`, `Heal`, `Destroy`, `ModifyPlayer`,
    `ApplyBehaviour`, `Search` (`core/Effects`; targeting by location, filters, validation, searches over the tile
    grid and registry, amount resolution via `EffectChain.StatsAt`). Node-based operations go through
    `IEffectHost` (now the core `EffectHost`); `CoreViews` maps core entities/tiles back to their nodes. Core `Entity`
    equality and hash are by instance id (like the nodes), so sets of entities iterate in the same order on every
    peer. The app's `Effects`, `*Node` effects and `AmountNode` were removed; behaviours keep the core chain as
    `History`.
  - ✔ damage pipeline: core `Actor.ReceiveAttack`/`ReceiveDamage`/`GetDamage`/`AbsorbDamage` (damage type resolution,
    interception by the actor's core `InterceptDamage` behaviours, armour, shields, health) and core `Entity.Destroy`
    with a `Destroyed` event (the node raises its own `Destroyed` and frees itself). Raw/final damage are core events
    forwarded to `EventBus` by `ActorNode`; passive on-hit damage for previews is `Actor.SimulateOnHitDamage`, set by
    the node. Core behaviours know their `History`. Known pre-existing issue, kept: attack previews run the same
    pipeline and consume interceptions on the previewing client (fixed later, see P5 below).
  - ✔ behaviour lifecycle: the core creates and runs behaviours. `Behaviour.Create(blueprint)` builds the core
    behaviour (buildables are created by their entity), `Entity.ApplyBehaviour` attaches it (`BehaviourAttached`),
    stacks it, resets its duration, starts it (`Buff`: modification flags, initial modifications and effects) and
    notifies the entity's other behaviours (stack, end a non-stackable duplicate, reset durations). `End`/`Remove`/
    `OnDurationEnded`/`OnOwnerDestroyed`/`OnTriggered` (conditional effects, `RemoveOnConditionsMet`) are core;
    `Buff.End` removes its flags, restores and applies its final modifications and effects. The app `Behaviours`
    container creates a view node per attached behaviour (synchronously, so its duration and trigger subscriptions
    happen at the same moment as before) and calls its `OnStarted()` on `BehaviourStarted`; a view frees itself on
    `Ended`. Still node-side (frame timing): trigger and owner-destruction wiring, income provider registration,
    extra attack grant/revoke, high ground/ascendable pathfinding. `ActorNode` re-evaluates disabled abilities on
    `Entity.ModificationFlagsChanged`.
  - ✔ ability focuses: the serialized focuses are core data types (`InstantFocus`, `TargetFocus`, `BuildFocus`,
    `ResearchFocus`, `ToggleFocus`, `PassiveFocus`, `IActiveAbilityFocus`); the ability nodes convert a focus back to
    their activation request. Old saves load through `GameEventSerializer.LegacyNames`; game version v0.6.5.
  - ✔ ability lifecycle: core `ActiveAbilityLifecycle<TRequest, TFocus>` runs the focus queue of an active ability
    (execution requests at the end of its phase or of its owner's action, dropping other players' focuses, paying the
    action/consumable resources once and the non-consumable ones per execution, requeueing unpaid or looping focuses
    for their owner only, re-reserving or cancelling requeued focuses after the action phase, clean-up while a save
    loads, cancelling). `ActiveAbilityNode` is its `IActiveAbilityHost` (validation, reservation incl. "working on",
    cancel, execution, request conversion) and forwards the phase/action/destruction notifications; the local player
    and "loading a save" are passed in as functions (until the core `Game` holds the perspective).
  - ✔ unit movement rules: core `MovementRules.CostOf(path)` (step length, diagonal = `DiagonalCost`, times the
    entered tile's weight) and `Unit.Move(path)` (spends movement, records the move in the `ActionEconomy`, sets the
    position and high ground) and `Unit.RestoreMovement()`. `UnitNode.MoveUntilFinished` calls it and keeps the
    animation; occupation, vision and pathfinding updates around a move stay in `ClientMap`.
  - ✔ entity creation and placement: the core creates entities (`Entity.Create`, `EntityRegistry.Create`); `Entities`
    creates the view node when the registry adds one (`UnitNode`/`StructureNode.InstantiateAsChild(core, ...)`, nodes
    no longer create their core entity). Placement is core: `Entity.StartPlacement`, `DeterminePlacementValidity`
    (`PlacementRules.IsValid`: general rules + the buildables' placement validators), `TryBecomeCandidate` (destroys
    an invalid candidate), `ForceCandidate` (server-confirmed position and creation token) and `TryPlace`. Nodes keep
    the visuals, `EventBus.EntityPlaced` and completion (abilities' birth, vitals).
  - ✔ occupation and actor vision: core `TileGrid.GetOccupiedTiles`/`AddOccupation`/`RemoveOccupation` (highest
    tiles for a unit on high ground) own tile occupation; `TileInstance` reads its occupants from its core tile (no
    mirrored node list). `Actor.GetVision(alongPath)` gives where an actor sees from and how far. `Tiles` keeps
    revealing/hiding views, fog and structure foundations.
  - ✔ high ground and movement permissions: core `HighGroundProvider` (`HighGround`, `Ascendable`) computes its
    leveled/flattened positions for the owner's rotation and size when it starts and decides connections (a closed
    ascendable only lets allies up from the low ground). Core `Entity.CanBeMovedOnAt`/`CanBeMovedThroughAt`
    (`Unit`: allies only; `Structure`: walkable areas)/`HasHighGroundAt`/`AllowsConnectionBetweenPoints`/
    `ProvidesHighGround`; the nodes delegate. `ClientMap` still feeds the pathfinding library (entities and high
    ground) — it moved with the map into the core `Game` (`GameMap`, below). Where a larger unit may stand on high
    ground (partly on an ascendable one, fully on a pure one): gameplay-systems.md, "High ground and larger units".
  - ✔ core `Game` (step 6 started): one per perspective, built by `GameNode` (`GetPerspective()`: the local player in
    `ClientGame`, none on the server); holds the session facts (`IGameSession` moved to core, with `Perspective`), the
    players, resources, research and entity registry. `GameContext` exposes its parts; ability rules use
    `Session.Perspective` instead of `Players.Instance.Current`. Next: event application, the map and the remaining
    services move into it, then domain events replace `EventBus`.
  - ✔ first domain events: resource changes (`PlayerResourcesUpdated`, `ResourcesGained`, `ResourcesSpent`,
    `IncomeProviderPaymentUpdated`) are `IResourceService` events raised by the core `ResourceLedger`; damage and
    healing (`RawDamageDone`, `FinalDamageDone`, `ActorHealed`) are `EntityRegistry` events relayed from its actors
    (core `Actor.Healed` added). Their `EventBus` events and the forwarding in `Resources`/`ActorNode` were removed;
    `GameMetrics` subscribes per tracked game.
  - ✔ turn flow in the core `Game`: `Game.Turns` (`TurnFlow<Actor>` over core actors; candidates from the registry,
    the initiative order still provided by `Entities`). `Turns` is its adapter (turn game events, requests, destroyed
    actors). Its notifications are synchronous (no more `HasPendingDeferredEvents`) and subscribers use them directly
    through `GameContext.TurnFlow` (the `EventBus` phase/action/initiative events were removed); nodes that subscribe
    in `_Ready` get their owner before `AddChild` (abilities, `EndsAtNode`), `Map` gets the flow from `GameNode`.
  - ✔ entity placed/destroyed as domain events: `EntityRegistry.EntityPlaced` (core `Entity.Placed`, raised by
    `TryPlace`) and `EntityRegistry.EntityDestroyed` (relayed from `Entity.Destroyed`, so its handlers now run before
    the entity view's own destruction handling — no replay difference); the `EventBus` events were removed. `Map`
    holds the core `Game` (`SetGame`).
  - ✔ game lost: `EffectContext.GameLost`, raised by the core `ModifyPlayer` effect (`IEffectHost.RaiseGameLost`
    removed; `ClientGame` subscribes once the map, and so the effect context, exists). Entity revealed is a client
    view event (`ClientState.EntityRevealedUpdated`).
  - ✔ core map: `GameMap` (`Game.CreateMap` on `MapCreatedEvent`; `IMapQueries.GameMap`) owns the `TileGrid` and the
    pathfinding library: its initialization, occupation (`AddOccupation`/`RemoveOccupation`: grid + pathfinding
    entity) and high ground (`AddHighGround`/`RemoveHighGround` for core `HighGroundProvider`s: high ground tiles,
    pathfinding, high ground points onto the grid, then `HighGroundUpdated` for the views). `ClientMap`/`Tiles` keep
    input, rendering, reveal and fog. The `EventBus` pathfinding/high ground events and `IPathfindingUpdatable` were
    removed. (High ground left pathfinding when its view was freed until destruction moved into the core.)
  - ✔ unit moves and `EventBus` removal: `GameMap.MoveUnit(unit, pathPointIds, view)` applies a move (vision along
    the dilated path, leaving tiles, `Unit.Move`, occupying, `Unit.Moved` → `EntityRegistry.UnitMoved`) and tells the
    core `IMapView` (`ClientMap`: fog/reveal, occupation views, the animation) in that order. The last `EventBus`
    event went with it and `EventBus` (autoload) was deleted.
  - ✔ event application: `Game.Apply(event, IGameHost)` is the client's single entry point for game events (see
    "Game events" above); `ClientGame` is the host. Engine-side parts (abilities, placement completion, views)
    move into `Game.Apply` as their rules become core.
  - ✔ abilities owned by the core actor (first ability step): `Actor.PopulateAbilities` creates the core `Ability`s
    (`Owner`, `AbilityAdded`, `GetAbility`) and the `Abilities` container creates a view node per ability (the
    nodes adopt it, `CoreViews` maps it back). "Working on" (`WorkingOnAbility`, `Add/RemoveWorkingOnAbility`) and
    `RestoreActionEconomy` are core `Actor` rules. Next: each ability type's rules into core subclasses (instant/
    toggle, target, research, build, passive), then the actor's birth.
  - ✔ instant ability rules in the core: core `Instant` (`Ability.Create` builds the type's core class; abilities get
    their game's `AbilityServices`: resources, research, current phase, effect context) validates activation, creates
    the focus, checks payment and executes the effects on its owner (then starts the cooldown); `InstantNode` only
    keeps the focus queue plumbing (it collapses into the core once all types moved). `AbilityValidator.
    EffectsValidatorsPass` is core. Core internals are visible to `LowAgeTests`.
  - ✔ target ability rules in the core: core `Target` validates (incl. the target area), marks its target while a
    focus is queued (core `TargetedBy` only — the node mirror that fed the UI's arrows was removed, `ClientMap` reads
    the core sets), creates the focus, checks payment (marking the target of another player's focus when its
    execution arrives) and executes its effects on the target. Abilities' services include the perspective.
  - ✔ research ability rules in the core: core `Research` validates, pays the selected research's consumable cost,
    creates the focus, pays its non-consumable cost step by step and gains the research. Paying a non-consumable
    step is `Ability.PayNonConsumableStep` (the lifecycle uses it too; its unused owner/resources parameters were
    removed). `ResearchNode` keeps the queue plumbing and the selection/progress texts.
  - ✔ build ability rules in the core: core `Build` validates (`AbilityValidator.BuildableEntityCanBePlaced` is core;
    `AbilityValidatorNode` was removed), joins/leaves as helper (a candidate nobody builds is destroyed and its cost
    refunded), pays the consumable cost, fixes the helpers' efficiency for an execution and advances the build
    progress. The buildable's helpers are core abilities (`Buildable<Ability>`), it advances itself
    (`Buildable.UpdateProgress`) and raises `ProgressUpdated`/`Completed`/`HelpersChanged`; `BuildableNode` forwards
    them (the actor's vitals and completion are still node-side) and refreshes its description. The entity's build
    progress is `Entity.CreationProgress` (mirrored from the node, which clears it for entities without cost and on
    completion).
  - ✔ passive ability rules in the core: core `Passive` decides when it is triggered (owner's player, enabled, not
    loading) and what to activate on an attack, a birth, a unit's move, an action's end, a phase's start/end;
    validates, creates the focus and executes it (updating the entities its periodic search tracks, removing the
    search's behaviours from those no longer found unless a passive of the same kind tracks them); previews on-hit
    damage. `AbilityServices` include "loading a save" and the game's tracked-entities-by-passive dictionary
    (`GameContext.TrackedEntitiesByPassiveAbility`, now keyed by core passives). `PassiveNode` keeps its
    subscriptions (same order) and the activation plumbing.
  - ✔ ability plumbing in the core: core `ActiveAbility<TRequest, TFocus>` (activation, cancellation, reservation
    incl. "working on", refunds, focus queue, hosting the lifecycle) with core requests (`InstantRequest`,
    `TargetRequest`, `BuildRequest`, `ResearchRequest`); `Instant`/`Target`/`Research`/`Build` (and a `Toggle` stub)
    implement its steps. `Passive` has its own activation/execution queue, so its triggers activate in the core.
    `AbilityNode` is non-generic (presentation, cooldown view, execution requests); `ActiveAbilityNode<TRequest,
    TFocus>` only converts UI requests and forwards notifications. The unused node `Activated`/`CooldownEnded` events
    and the node pre-processing types were removed.
  - ✔ actor birth in the core: `Entity.Complete()` (placing an entity without a cost completes it in `TryPlace`)
    marks it completed, runs the type's completion and raises `Completed`; an actor's birth takes its buildables off
    (`BehaviourDetached`, the views free their nodes), clears `CreationProgress`, restores its base vision and
    activates its passives' on-birth effects. The actor follows its creation progress (vitals grow with each step,
    it completes with it). `EntityNode`/`ActorNode` only show it (`OnEntityCompleted`); `BuildableNode` no longer
    forwards progress events.
  - ✔ abilities and losing applied by the core game: `Game.Apply` executes an ability's focus on the source actor's
    core ability (`Ability.Execute`) and acknowledges it through `Game.EventRequested`; a `GameLostEvent` marks the player
    defeated and destroys their entities (the host reveals the rest and shows the end).
  - ✔ entity creation and placement in the core game: `Game.CreateEntity` creates the entity, sets an actor up
    (`Actor.Initialize`: abilities, on-build buildables, build progress, ability actions per phase) and sets its
    cost (`Entity.SetCost`; actors start with minimal vitals when built); `Game.Apply` places confirmed entities
    (another player's are created, rotated with `Actor.RotateTo` and forced as candidates) and the game occupies the
    tiles of placed entities (`IMapView` given with `Game.CreateMap`). The game owns the `EffectContext` (core
    `EffectHost`) and the ability services; entity nodes follow `Entity.Placing`/`Placed`/`Actor.Rotated` and read
    their build progress view from the core's (`Behaviours.ViewOf`).
  - ✔ vision in the core game: the game sees anew (`GameMap.UpdateVision`, registry order) when the action phase
    starts and after each action, and a moving unit sees along its path (`GameMap.AddVision`); the map view only
    shows hidden/revealed tiles (`IMapView.HideVision`/`ShowVision`). Rule options are `IGameOptions` (line of
    sight, deterministic initiative, same team combat, later research), `Config` on a client (since P10 below: the
    session's, sent by the starting player).
  - ✔ core objects listen to the game themselves (`GameNotifications`: turn flow, entities, resources, requests):
    entities restore their movement and action economy when a phase starts (attached when added to the registry),
    abilities listen to phase/action ends and destroyed entities and send their execution requests through
    `Game.EventRequested` (attached when added to their actor), cooldowns and behaviour durations count down
    (`EndsAt.Attach`), and the core `Game` starts each phase's income (the `Resources` node was removed). They
    attach at the moments their views used to subscribe, so the handler order is unchanged.
  - ✔ behaviours listen to the game in the core (`Behaviour.Listen`, when put on an entity of the game): their
    duration counts down, their triggers listen (core `TriggerHandler.Listen`, validated on the owner's highest
    tiles), and they end with their duration or owner; their game work when they start is core
    (`Behaviour.StartInGame`: income providers, high ground, extra attacks). `TriggerHandlerNode` and
    `ValidationHandlerNode` were removed.
  - ✔ initiative and starting entities in the core game: `Game.GetActorsSortedByInitiative` (registry order,
    skipping actors working on a planning ability that consumes their action; `IGameOptions.DeterministicInitiative`);
    `Game.PlaceStartingEntities` (`StartingPlacement`: positions farthest from the map's centre, facing it, growing
    rings when an entity does not fit) and `Game.PlaceCandidate` (become a candidate, request the placement through
    `Game.EventRequested`, occupy the tiles; the map view shows it with `IMapView.ShowCandidate`), also used for the
    player's own placements.
  - ✔ map initialization in the core game: on `MapCreatedEvent` the game creates its map (with the host's
    `IMapView`), lets the host create its views, then initializes the map at once (`GameMap.Initialize`: ground
    tiles, pathfinding, each tile's point). `Tiles` only paces the visuals over frames, and the client reports it
    finished initializing when they are done.
  - ✔ attacks requested through the core game: `Game.RequestAttack` validates (`Entity.CanBeTargetedBy` with
    `IGameOptions.AllowSameTeamCombat`, `Actor.CanAttack`), lets the attacker's passives react (on-hit effects) and
    requests the `EntityAttackedEvent`; attack target tiles (`Actor`/`Unit.GetAttackTargetTiles`, melee limited by
    where a unit can get to, ranged skipping the entities right below a unit on high ground) and `Unit.Reach` are
    core. `ClientMap` keeps the UI checks (hovered target tile, whose turn it is).
  - ✔ destruction in the core: the game's first `EntityDestroyed` handler drops the units off the destroyed
    entity's high ground (`Unit.DropToLowGround`: fall damage; `IMapView.ShowDroppedToLowGround`), removes its
    occupation and tells the turn flow; behaviours leave the game when they end or are taken off
    (`Behaviour.LeaveGame`: stop listening and undo their game work), the destroyed entity leaves the game after
    everyone was told (abilities and the entity stop listening) and the registry removes it. Views only show it;
    nothing rule-related runs at `_ExitTree` anymore, so outcomes no longer depend on frame timing.
  - ✔ the local player's requests through the core game: `Game.RequestMove` (path found in the core;
    `GetAvailableMoves`), `Game.CancelCandidate` (a destroyed own candidate sends its cancellation once),
    `GameLostEvent` sent by the game when an effect makes its player lose; a unit's movement is restored when it is
    added and confirmed placements occupy their tiles in the core. `ClientMap`/`Entities`/`ClientGame` only raise
    UI requests into the game.
  - ✔ `Game` split into rule components (`core/Game/Rules`): `Game` composes the state and services, dispatches
    events (`Apply`) and sends requests (`EventRequested`); the rules live in `Placement` (candidates, starting
    entities, confirmations, rejections, occupation of placed entities), `Movement` (starting movement, reachable
    points, move requests, confirmed moves), `Combat`, `Destruction`, `Vision`, `PhaseIncome`, `AbilityExecution`,
    `Defeat` and `Initiative`, sharing a `GameWorld`. `Game.LocalPlayer` is this peer's player's entry point
    (place/cancel candidates, starting entities, moves, attacks, ending the turn); the server's game has none. The
    methods named in the entries above moved accordingly (e.g. `Game.RequestAttack` → `Game.LocalPlayer.RequestAttack`,
    `Game.GetActorsSortedByInitiative` → `Game.Initiative`). Components are created in an order that keeps the
    handlers of the same notification in their previous order.
  - ✔ who may act is core: the turn flow knows the actor in action (`TurnFlow.ActorInAction`, set when an action
    starts, cleared when a phase ends and when the planning phase starts), and `LocalPlayer` checks ownership
    (`Owns`/`CanActWith`), the actor's turn (`IsTurnOf`, also checked by its move and attack commands) and whether an
    ability can be used now (`CanUse`: owner, the ability's phase, its owner's action); `LocalPlayer.EndTurn` ends the
    turn. The UI asks these instead of the view's `Map.ActorInAction` and the peer-id based
    `Players.IsActionAllowedForCurrentPlayerOn` (both removed).
  - ✔ using abilities is core: `LocalPlayer.UseInstant`/`UseTarget`/`HelpBuild`/`Research`/`CancelActivations` build
    the core requests; building goes through a core `PlacementPreview` (`BeginPlacement` creates the entity with the
    selection's cost, `MoveTo`/`Rotate` decide its validity inside the build ability's placement area,
    `ConfirmPlacement` activates the build and places the candidate together, cancelling the activation if the
    candidate cannot be placed, `CancelPlacement`). The placement area is the ability's (`PlacementRules` takes an
    area check) instead of the tiles the overlay marked. The node `ActivationRequest` DTOs, `ToCoreRequest` and node
    `Activate` were removed.
  - ✔ what can be chosen is core: `Build.IsSelectable`/`Research.IsSelectable` (not while research is played and
    the player lacks research the item needs, `Ability.MissingResearchFor`; not when it greys out once it exists and
    the player has one: an entity being planned, built or completed, or the research), enforced again when the
    ability is activated; `Ability.MissingResearch`; whether research is played is `IGameOptions.ResearchEnabled`
    (abilities get the options through `AbilityServices`).
  - ✔ where to move and attack is core: `Movement.GetMoveTargets` (reachable points where the unit can stand,
    `CanStandOn`; `WhereItCanStand` for the hover preview), checked by `RequestMove`; `Combat.IsInRange` (the target
    stands on one of the attack's target tiles), checked by `ValidateAttack`. The overlays draw the core's points;
    choosing melee or ranged stays the player's input.
  - ✔ per-game state (headless runner prerequisite P1): each `Game` owns its `SharedRandom` (seeded by
    `InitializationCompletedEvent`; `Dice` folded into it; the server keeps its own for the seed and the starting area
    shuffle) and the defeated players (`Game.Defeat.IsDefeated`; `Player.Defeated` was game state on the player
    objects every game of a process shares). The core tests no longer run one at a time.
  - ✔ silence, previews and reach in the core (P6, P5, P12): the core actor disables its abilities on its own flag
    changes (`Actor.OnModificationFlagsChanged`, formerly `ActorNode`); attack previews compute the attacker's on-hit
    damage in the core (`Actor.SimulateOnHitDamage`, the node-set delegate is gone) and leave the target as it was
    (interceptions a preview used are given back and don't end their behaviour; before, a hover consumed them on the
    previewing peer only); the reach preview is `Movement.GetReach`.
  - ✔ turn-ending rules and game over in the core (P11): `LocalPlayer.EndTurn`/`CanEndTurn` refuse another player's
    action (only the UI's button did) and the turn flow sends one end request per action (every peer ends the queue's
    first actor per request, so a double click ended the next actor's action); the game is over once a player lost
    and at most one team is left (`Defeat.IsGameOver`), after which the local player's commands are refused. The turn
    button and the end panel read these.
  - ✔ visibility in the core (P9): `Vision.IsVisibleTo(entity, player)`: own entities always, another player's
    candidate never, a structure once the player has seen it (`GameMap.HasSeen`, recorded as tiles are revealed or
    occupied), anything else while one of its tiles is visible. `LocalPlayer` attacks, targets and helps only what its
    player sees (`Sees`/`CanTarget`; before, only the UI's hovering of revealed entities kept players from acting on
    entities in the fog). The views still reveal entities themselves, paced with animations.
  - ✔ event pipeline in the core (P7): `GameEventQueue` (`Game.Events`) took over `GameNode`'s ordered queue, event
    record, duplicate check and loading state; the core `Game` sends no requests while a save loads.
  - ✔ a peer's duties in the core (P3): the turn flow's requests go through `Game.EventRequested` (`ClientGame`
    subscribed to them separately); the host calls `Game.ConfirmMapReady` once its map views are ready (the
    `ClientFinishedInitializingEvent`); on `InitializationCompletedEvent` the core game starts it for the local
    player (`LocalPlayer.StartGame`: starting entities in their area from `MapCreatedEvent`, kept as
    `GameMap.StartingAreas`, then the end of turn 0), not while a save loads. `ClientMap.SetupFactionStart` and the
    deferred end of turn 0 were removed.
  - ✔ saves in the core (P2): `Save`/`SavePlayer` and the game version (`Save.CurrentGameVersion`, formerly
    `Constants.GameVersion`) are core; `Save.Of(game, ...)` builds a save from the game (its map location is now
    `Game.MapLocation`), `Game.SaveDue` says when; the engine keeps the file location.
  - ✔ the session in the core (P4): `SessionCoordinator` (`core/Session`) took over `ServerGame`'s session rules (see
    "Turn and phase flow"); maps are a core `MapDefinition` (`FromTextGrid` for tests and the runner, the
    `Creator` reads images into one). `ServerGame` keeps the transport, waiting for every client to load the
    scene, and unpausing after a loaded save.
  - ✔ metrics in the core (P8): `Metrics` (`Game.Metrics`) collects this peer's player's statistics and publishes a
    row per turn (`MetricsRow`) when the next planning phase starts; each peer publishes only its own player's rows
    (once per player per session; the server none). `GameMetrics` only writes them as CSV. The unit and structure
    HP sums now add health and shields (an operator precedence slip summed health only).
  - ✔ options in the session (P10): the player who starts the game sends their gameplay options
    (`Config.ToGameOptions`: line of sight, same-team combat, deterministic initiative, research; the other settings
    stay each player's), the `SessionCoordinator` puts them into `InitializationCompletedEvent` (v0.6.6) and every
    peer plays with them (`GameOptionsInUse`), so saves record them. Older saves keep each peer's own options.
  - ✔ headless runner skeleton (the headless runner plan, completed 2026-12-15): `runner/LowAgeRunner` (see testing.md) and the core
    `GameSnapshot`. Its first scenarios found two bugs, fixed: turn 0 kept its initiative queue through turn 1's
    planning phase (a destroyed actor then sent an action end in the planning phase), and an execution whose source
    was gone was never acknowledged (the game stalled).

**Target dependency rule (game → core → data).** Rules live in core; the game layer depends on core for everything
rule-related. The game may still use data types, but only:
- **shared vocabulary**: IDs and enum-like value objects (`EntityId`, `AbilityId`, `FactionId`, `TurnPhase`,
  `StatType`, `DamageType`, ...), which core's API and the game events use anyway; don't wrap them in core copies.
- **presentation**: sprite paths, display names, descriptions, icons, offsets, back-side/flattened sprites, read from
  the blueprint a core object exposes (`x.Blueprint.Sprite`). Long-term option: move presentation out of the rule
  blueprints into its own data set keyed by ID that only the engine layer reads (core then carries no `res://` paths,
  and another client could ship its own).
- **bootstrapping and pre-game screens**: the game reads `data.json` (it is packed with the engine's resources) and
  hands it to core to deserialize; the lobby (factions, maps) goes through a small core content catalogue.

Never in the game layer: rule decisions from blueprint fields, `switch`es mapping data types to runtime logic (they
become core factories, as `EffectChain.CreateEffect` already is; `Actor.PopulateAbilities`, `Behaviour.Create` today), or
`ContentData.Instance` lookups for rules. The game keeps a compile-time reference to `LowAgeData` (core's public API exposes
data types), so the boundary is *what* it uses, not whether it references the project. Once enough has moved,
enforce it with an architecture test (e.g. NetArchTest: game types may depend on data IDs/value types and
presentation members only). With this, the `Data.` prefix becomes rare in game code and each use marks a remaining
dependency.

Known pain point: creating an `EntityNode` also initializes its renderer and needs `Players.Current`, so test entity
rules through their core objects, not through nodes.
**Player identity:** `StableId` identifies a player in the game domain (rules, state, events, saves, hashed
collections; stable across reconnects and loaded saves) — `Player` equality and hash code are based on it, and it only
changes in the lobby. The peer `Id` identifies a network connection and is used only for session/transport concerns:
menu, lobby, matchmaking, RPC targeting, connect/disconnect handling, resolving the local player
(`Players.Current`). The core should not depend on peer IDs; long-term the networking layer maps peer ID → `StableId`
at the boundary.
