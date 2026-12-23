# Architecture

Source of truth is the code; this is a map of it. Diagrams for humans: `docs/turns.excalidraw` (turn/phase
handshake) and `docs/abilities.excalidraw` (ability lifecycle per type).

## Process model: one Godot project, three entry modes

`app/startup/Startup.tscn` (main scene) asks `LaunchMode`, which reads the export's feature tag (`client`, `server`) or
the `--server` user argument (it wins over the tag):

- `client` → `ClientStartup` → `MainMenu` → `ClientLobby` → `ClientGame`
- `server` → `ServerStartup` → `ServerLobby` → `ServerGame` (runs headless; deployed to a GCP VM, see README)
- neither (running from editor/Rider) → `DebugQuickStart` (starts a local server via `Server.RunLocalServerInstance()`
  and joins it; a quick start, also the main menu's Quick Start box, adds an AI seat and starts the game against it)

The local server (also the main menu's Play Locally) is, on Windows, `server.exe`, exported to the project root with
feature tag `server` (next to the client in an export). On macOS it is the same game started a second time with
`--headless -- --server --owner-pid=<pid>`, from the project or from the exported app: it needs no export of its own.
The game stops its server when it closes; a server with an owner also stops on its own within about a second once that
process is gone (stopped from the editor, crashed).

Networking is Godot ENet high-level multiplayer: `Constants.ENet` (port 3000, server peer id 1, max 2 players).
`Constants.ENet.SetLocalServer()/SetRemoteServer()` picks 127.0.0.1 or the GCP IP.

## Autoloads (`project.godot` → `app/shared/static`)

| Autoload | Role |
|---|---|
| `ContentData` | Reads `res://data/data.json` into `Blueprint`; holds the current `Save`. `GetEntityBlueprintById` |
| `VisualData` | What the game draws for its content, by content id (`Of(id)`), from `res://data/visual.json`; read on first use, so only by clients |
| `Network` → `Client`, `Server` | RPC plumbing for lobby/registration; `ResetNetwork()` resets players + blueprint |
| `Config` | User settings persisted to `user://` |
| `ClientState` | Client-only view state (flattened view, movement/attack overlay toggle, UI loading) and the local presentation events (validation messages, tile focus, targeting, z-index, flatten, overlay) |
| `Players` | Lobby/game players (`Player`: Id = peer id, `StableId` = stable across reconnects/saves, Team, Faction; `IsAi`: an AI seat, whose Id no peer has, see `AiSeats`) |
| `GameMetrics` | Writes the rows the core `Metrics` publishes (the local player's stats per turn) as CSV; `ClientGame` calls `TrackGame`/`StopTracking` with its context |

`GameContext` (`app/shared/game/context/`) holds one game's services: `IGameSession` (the core `Game`, whose
`Perspective` is the local player), `ITurnQueries` (`Map`), `IEntityQueries` (`Entities`), `IMapQueries` (`ClientMap`),
`IResourceService` and `IResearchService` (core), the turn flow and the entity registry. `GameNode` creates the core
`Game` and the context in `_EnterTree` (before children are readied); client-only services throw on the server. It is
passed explicitly: `ClientGame` → `ClientMap.Initialize(event, context)` → `Entities` → `UnitNode/StructureNode.
InstantiateAsChild(..., context)` → `EntityNode.Context`; abilities and behaviours use their owner's, effect chains
carry it, core objects attached to the game get its `GameNotifications`. UI nodes use `this.GetGameContext()`; content
definitions come from `ContentData`.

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
  "current") when computing shared outcomes; views that list children skip `IsQueuedForDeletion()`. The runner's
  shuffled delivery and the Godot smoke test's live delivery catch new frame-timing traps. Some executions run for one
  player only (the owner requests the execution, every peer executes the focus): see the abilities diagram.
- **Ids of entities an effect creates** come from the `SharedRandom` (`NextGuid`), so every peer draws the same one.
  Draw only while effects execute (every peer does), never while they are validated (only the activating peer does).
- Saves: the core `Save` (game id, map, players, list of serialized events, `GameVersion`, `DataHash`; `Save.Of(game,
  ...)`, `ToJson`/`FromJson`) is due at the start of every planning phase (`Game.SaveDue`, not while loading), and
  `ClientGame.SaveGame()` writes it to `user://saves/<GameId>.save`. Loading = replaying the events.
  Consequence: **changing an event's schema breaks old saves** — bump `Save.CurrentGameVersion` when doing so. Content
  changes (`data.json`, tracked by `DataHash` = `Blueprint.ComputeHash`) can make replays diverge without errors. The
  lobby marks a loaded save whose version or hash differs from the current one. Replay pauses after `MapCreatedEvent` until `Game.Initialized` is true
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

Rules in the core: `TurnFlow<Actor>` is one peer's side (turn, phase, initiative queue, the actor in action, the local
player's end requests and resolutions), `TurnCoordinator` is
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
3. Each client raises `WhenPhaseEnded`, executes planning abilities (each execution: `AbilityExecutionRequestedEvent` →
   every client executes → each replies `AbilityExecutionCompletedEvent`), then sends `PlanningPhaseEndResolvedEvent`.
   An execution of a planned action (gameplay-systems.md, "Decided") first starts its actor's action.
4. When all resolutions + ability acks are in, server emits `PlannedActionsEndedEvent`: each client ends the planned
   actions (passives may request executions) and replies `ActionEndResolvedEvent`. When all of those + ability acks
   are in, server emits `ActionPhaseStartedEvent`. A save from before `PlannedActionsEndedEvent` existed has none:
   the clients end the planned actions when the action phase starts, and the server's `TurnCoordinator` follows the
   saved `ActionPhaseStartedEvent` (it follows its own decisions when they come back).
5. **Action phase** (sequential): clients compute the initiative queue identically; the actor in action's owner moves
   (`UnitMovedAlongPathEvent`), attacks (`EntityAttackedEvent`), uses abilities. *Next* → `ActionEndedRequestEvent` →
   each client resolves action end (`ActionEndResolvedEvent`) → server, once all resolved and ability acks complete,
   emits `ActionEndedResponseEvent` → next actor. Empty queue → next planning phase.

The core turn flow (`Context.TurnFlow`) raises two events at each start and end of a phase and an action: `When...`
(`WhenPhaseStarted`, `WhenPhaseEnded`, `WhenActionStarted`, `WhenActionEnded`), the hooks most rules (cooldowns,
durations, requeues, passives) react to, then `After...` (e.g. `AfterActionEnded`) once every `When...` handler ran.
The action ones are raised for played actions (the initiative queue's, one at a time) and planned ones (several
between the planning and the action phase, none of them `ActorInAction`); what follows only the actions somebody plays
(the camera, the turn panel, the map's selection, the AI's steps) listens to `WhenInitiativeActionStarted` /
`WhenInitiativeActionEnded` (and their `After...`) instead.
All are **synchronous**: they run when the core `TurnFlow` raises them, inside the game event that changes the phase or
action. When the action phase starts, its `WhenPhaseStarted` handlers (durations ending, income, requeues) run before
the initiative queue is built; with an empty queue (or turn 0) the action phase's `WhenPhaseStarted` runs before its
`WhenPhaseEnded`. On `AfterActionEnded`, so after the durations that ended with the action, doodads affect who stands
on them, then vision is seen anew.

## Client composition (`app/client/game`)

`ClientGame` owns and wires (in `ConnectSignals`/`DisconnectSignals`):
`ClientMap` (`map/`: `Tiles`, `Entities`, pathfinding, fog/shadowcasting, focused tile, placement), `Camera`,
`Mouse` (Godot signals — engine boundary), `Interface` (`interface/`: entity panel, ability buttons, initiative,
resources, selection, turn panel, info text). UI talks to the map via C# events wired in `ClientGame`; rules notify UI
through the core domain events (UI looks them up with `GetGameContext()`) and `ClientState`. `Entities` owns all `EntityNode`s and turns ability execution requests into game events.

What the map draws beside the entities: `MapPreviews` (ability previews, data-pipeline.md "Previews") and `MapArrows`
(arrows to targets and reservations), both driven by `ClientMap` from the same selection and core state; an entity whose
look is a patch draws it with `EntityPatch` (its transitions included), in a `CanvasGroup` so that, hovered or
selected, it is outlined around its own shape like a sprite (`PatchOutline.gdshader`). Hovering prefers actors: the
top actor (or occupying doodad drawn as a sprite, like Pyre's cargo) by its sprite, else the tile's last occupant,
else the tile's last doodad (none while aiming an attack or an ability); the views' list of what is on a tile
(`Tiles.TileInstance.GetEntities`) has its doodads, then its occupants. An entity standing for an actor when aimed at
(`Core.Entity.AimedAt`, `Entities.StandsFor`) stays the hovered entity (so an attack on it is in range where it is),
outlined with the actor; clicking it selects the actor, outlined with what stands for it. A doodad drawn as a sprite
is a unit-like view (`DoodadNode.IsSprite`: sorted with the units, raised to its tile's height, its drag animated
step by step with what drags it; `Entities.EntityMoving` lasts until every moving view finished). One that doesn't
occupy space lies on the ground like a patch (Pyre's flames, `EntityRenderer.LieOnGround`): a static renderer, so
whoever stands on its tile is drawn above it, on low ground below an entity standing over its tile (a structure around
it), and outlined only while hovered or selected; on high ground it is drawn above what provides it, like a unit. The
reach shown when hovering a tile and the hovering panel take an entity standing for an actor as that actor (Pyre for
its cargo); the panel names first the one whose stats it shows. The previews are
updated before `ClientMap`
checks its pause, since the map stays paused while a client waits for the other peers.

### Looks made in the Godot editor (considered, not built)

A look animated in the editor (bones, particles, several sprites) would be one more kind of look, a scene by path:
`{ "$type": "Scene", "scene": "res://assets/visuals/goo/Goo.tscn", "icon": "res://…/goo.png" }`.
- The engine instantiates it (`CachedResources.Instantiate`) in place of the sprite, the patch or a mark's overlay, and
  drives it by names: its `AnimationPlayer` has animations named after the moments (`appear`, `idle`, `resize`,
  `disappear`; later `move`, `attack`, `hit`, `die`), missing ones skipped. The transition rules carry over: finishing
  at once is seeking to the end, nothing plays while a save loads, a disappearing scene is detached and freed after.
- A scene must say what a sprite gives for free: its bounds (health bars, sorting, the cursor tests the sprite's
  pixels), what the outline and tint apply to, and an image for the buttons showing the entity.
- What keeps it possible: typed looks, moments that belong to the look apart from how they are shown, one engine
  factory from a look to its node (`EntityNode.Show`), and `EntityRenderer` staying the only class touching an entity's
  `Sprite2D`. Scene paths only ever come from the game's own `visual.json`, never from a player or a save.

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

Followers: an entity may drag a `Follower` (an id, its point, size, team, leash and whether it occupies space). For each
step of its source the follower stays while within its leash of the source's footprint, otherwise it takes one step
towards the point the source left: onto the neighbouring position within its leash closest to it (1×1 on a leash of 1:
the point left; on a leash of 2 it trails two behind; on 0 it moves onto the source), whatever connects the points: up
or down high ground, also when cut off (the user, 2026-12-22 and 2026-12-23). Where the follower ends depends on the
whole path, so `GetAvailablePoints` and `FindPath` given a follower search pairs (the source's point, the follower's
point) at the source's own costs (`Dijkstra.GetStepsFrom`, the costs `Recalculate` adds up): a point is offered when
some path within range leaves the follower where it can end. A follower that occupies space ends only where it can
stand (`CanStandOn` for its team and size, ignoring both, as both leave where they stood) and keeps the source off
where it ends and where it stood before the move; one that doesn't ends anywhere but on impassable terrain or where
nobody passes (a structure's footprint): units there don't keep it off. The source passes an allied follower, not
another team's (the user, 2026-12-23). `FindPath` returns the cheapest
such path, not necessarily the shortest. `GetFollowerPoints` gives the follower's point along a path, the one place the
follow is computed. In the core a unit's follower is what is tethered to it (`Movement.FollowerOf`, see
gameplay-systems.md, `Tether`): its moves, reach and path (`Movement.FindPath`, also the path the client shows) take it,
and `GameMap.MoveUnit` drags it. An occupying doodad (`OccupiesSpace`) is a pathfinding entity like a 1×1 unit.

Passages: a mover may pass more than its team does (a `Passage`, e.g. `ThroughUnits`). Each entity's pass rule is given
the mover's passage and decides (`PathfindingEntity.CanBeMovedThroughAt(point, team, passage)`; an entity made with a
rule that ignores it lets such a mover through only as its team), and an entity never blocks a mover for having one.
There are no graphs per passage (decided 2026-12-23: they would double the graphs' memory, and a shared "neutral" team
couldn't judge team-dependent rules such as closing gates): a mover with a passage is searched on its team's graphs with
steps of its own (`MoverSteps`). A point its team's graph has passable is passable for it; one the graph has impassable
is decided again for the passage by the same decision the graphs are built with (`EntityBlocksPoint`, over the entities
whose occupation reaches the point), and a diagonal step next to a point decided otherwise is decided again by the
graphs' corner rule (`Graph.GetDiagonalConnectionWeight`); steps cost what the graph would charge with the points'
terrain as the mover sees it. `GetAvailablePoints` (a `PointSearch`, or the follower search with these steps),
`FindPath`, `GetStepWeight` and `GetPointsInReach` take the passage; standing (`CanStandOn`) doesn't depend on it.

Climbing: the graphs are also per `LowHighGroundConnector` (`Configuration.SupportedConnectors`, every up × down
combination in the content: `MovementRules.ClimbingConnectors`; an extra cost for climbing straight up to high ground
and one for climbing down, `int.MaxValue` = not allowed; `Default` allows neither). In every connector's graphs a high
ground point is connected to the low ground points next to it with one weight per direction: the step's cost plus the
connector's extra, × √2 diagonally, infinite where not allowed (an ascendable's last step, `Point.ConnectedToLowGround`,
connects normally). Queries take the connector (the unit's `Unit.Climbing`, from its buffs' `ClimbingModification`s;
`GetStepWeight` gives a step's weight, which the core charges as movement times the terrain entered,
`MovementRules.CostOf`); `IsConnectionTraversable` and reach skip infinite connections, reach only in the direction it
goes.
Climbing is generic by design (up and/or down, each unit its own costs), but a larger footprint can't cover both levels
of a climb, so only size 1 climbs for now. Open until the content has a larger climber (the user, 2026-12-17): (a)
**jumps**: connect a footprint fully on the low ground to one fully on the high ground (what the skipped scenarios in
`PathfindingPipelineTests` expect; the core would then move along a step longer than a tile: its cost, animation and
vision), or (b) **straddling**: let a footprint cover both levels where the connector allows the climb (the climb cost
charged once, when its corner point changes level; a unit could stop half way up). A siege tower that lets units onto a
wall is closer to a moving ascendable: a separate design when it comes. Each connector adds a full set of graphs (on a
100×100 map, sizes up to 3, two teams: ~100 MB and ~0.3 s of initialization each).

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

Reservations (`GameMap.Reserve` / `Release`, core `Reservation`): tiles held for an entity coming there (a tile and a
size, on its level; `Tile.Reservation`). They count as occupied for `TargetIsUnoccupied`, and the pathfinding gets
an entity of their own there that no unit can stand on and every team can pass through when `Passable` (blocking
everyone otherwise). They are rules state, made and released while events apply, so the same on every peer (and in
`GameSnapshot`). Views: `IMapView.ShowReservation`/`HideReservation`; the client draws an arrow from the entity coming
to the tile and, while the cursor is on a reserved tile, hovers the reservation's hover target, both only while the
local player sees the entity or the tile (`MapArrows`, the hovering in `ClientMap`).

**For any change or bug about movement, occupation, unit size or high ground, look at the pathfinding first**: fix it
there, with a test in `MultipurposePathfindingTests` (`PathfindingPipelineTests`), and only then see what the core
still needs. Its complex scenarios are drawn in a Google Sheet (link in `PathfindingPipelineTests`, legend in the
file and in the sheet's Legend tab): Claude can read it (shared by link; values through
`.../export?format=csv&gid=0`, colours only in the browser) but doesn't edit it (no Sheets connector; the drawings
rely on fill colours); for a new or changed scenario, draw its grids in the test (legend symbols) and give the user a
CSV block in the sheet's layout to paste and colour.

## AI player (`ai/LowAgeAI`)

An AI seat is a player the computer plays. As the core's design expects ("Perspectives" in "Layering" below), it is a core `Game` from its seat's perspective (it sees only what a human in the seat would)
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

## Layering: core rules, engine views

All game rules and state are plain .NET in `core/`
(`LowAgeCore`, no Godot reference), Godot nodes are views and adapters, so the engine (or a 3D client) can be swapped and
games run headlessly (`runner/`, `ai/`). A rule still found in a node moves to the core (CLAUDE.md, definition of done,
step 5), behaviour-preserving: the runner scenarios and bot games pass and the Godot smoke test stays clean. Each
behaviour change a move causes is decided on its own (fixed, or accepted and explained in the PR), never by updating
expectations wholesale.

```
data (blueprints, IDs) ◄── core (state + rules + domain events) ◄── game (views, input, transport, files, UI)
```

- **The core** (`core/`): `Game` is one game seen from one perspective (the local player; none for the server or a
  test). It owns the players, turn flow, resources, research, the entity registry, the map with pathfinding, its
  `SharedRandom` and event queue, applies game events (`Game.Apply(event, IGameHost)`) and composes the rule components
  of `core/Game/Rules` (movement, combat, placement, vision, defeat, destruction, the local player's commands, …).
  Entities (`Entity` → `Actor` → `Unit`/`Structure`) own their state, stats, behaviours and abilities;
  `EntityRegistry`, `GameMap`/`TileGrid`/`Tile`, effects (`EffectChain`), `ValidationHandler`/`FilterEvaluator`/
  `TriggerHandler`, the ability lifecycle, saves (`Save`), the session (`SessionCoordinator`) and metrics are core too.
  Notifications are typed C# events on core objects; rules call each other directly, in a fixed order.
- **Perspectives:** every `Game` applies the same ordered event stream; its perspective only decides its intents
  (the requests its controller may send), its own pending plans (reservations applied at activation for its own
  player, for others when their execution event arrives) and vision. Shared rules never read the perspective, and
  nothing global is reachable from the core (content, players, options and the seed are passed in), so several
  `Game`s coexist in one process (AI seats, the runner). The server doesn't simulate (anti-cheat is a post-prototype
  concern; a perspective-less `Game` could run there later).
- **Determinism:** rules iterate in a fixed order (the registry's creation order, or by instance id where peers create
  entities at different moments, e.g. a defeat); phase and action starts run synchronously (the engine may defer views
  only); a destroyed entity leaves the registry at once (its view is freed later); nothing in the rules depends on
  frames.
- **The engine** (`app/`): `EntityNode` & co. are views the core's events create and update (they also pace reveals
  with animations); `ClientMap`, `Tiles` and `Entities` keep input, selection, overlays, the placement preview and
  drawing; `ClientGame` forwards received events to the core's queue, sends requests, hosts AI seats and writes saves;
  `ServerGame` relays events and runs the core `SessionCoordinator`.
- **View nodes** (`EntityNode`, `BehaviourNode`, the ability nodes, `EndsAtNode`, …): a node is a core object's
  presence in the engine, created when the core object appears and freed when it goes. It holds what the object shows
  in the world (sprites, and later the animations and overlays a behaviour plays on its entity) and engine-only work
  (input, view events); the panels read it for their boxes today, though what they show is the core object's
  (blueprint, stack, duration). A type gets a node subclass only for view work of its own (`BuildableNode`: building
  progress; `IncomeNode`: the paid cost in its description); every other type uses the base node (`BehaviourNode`),
  so no empty subclasses.

**Conventions for `core/`:** one namespace per project (`LowAgeCore`, `LowAgeData`; `LowAgeData.Collections` stays
separate), file-scoped, folders for organisation only. The game and test projects import both with the aliases `Core`
and `Data`; the core project imports `LowAgeData` as `Data`. Core types never depend on nodes (give them what they
need through parameters or interfaces), and rule constants live in core (`MovementRules.SearchIncrement`). A class
configured by a data blueprint implements `IClassFromBlueprint<TBlueprint>` (the blueprint as its first constructor
parameter, read-only `Blueprint`, only runtime state on top; nodes: `INodeFromBlueprint`), and takes the blueprint's
name: `Data X → core X → Godot XNode` (`EndsAt` → `EndsAt` → `EndsAtNode`; an `XNode` only where X has view work of its
own, see "View nodes"). Not blueprint-configured on purpose:
`ActorStats`, `StructureFootprint`, `ActionEconomy`, `EntityLifecycle`, the turn flow, and services that read the whole
content as a database (`ResourceLedger`, `ResearchState`). Same-name types: in core files the plain name is the core
type (`Data.X` is the blueprint); in game and test files both namespaces are imported, so write `Data.X`/`Core.X` or
alias the one used plainly (`using EndsAt = LowAgeCore.EndsAt;`, also for clashes with Godot such as
`using Resource = Godot.Resource;`); inside `namespace LowAgeTests.Core`, write `LowAgeCore.X`. Generic arity alone
doesn't clash (`Buildable` vs `Buildable<THelper>`).

**Dependency rule (game → core → data, game → visual data → data).** The game layer uses data types only as shared
vocabulary (IDs and enum-like value objects: `EntityId`, `FactionId`, `TurnPhase`, …), for presentation (names and
descriptions read from the blueprint a core object exposes) and for bootstrapping (reading `data.json`, the lobby's
content lists). Never in the game layer: rule decisions from blueprint fields, `switch`es mapping data types to runtime
logic (core factories do that: `EffectChain.CreateEffect`, `Behaviour.Create`, `Actor.PopulateAbilities`) or
`ContentData.Instance` lookups for rules. What things look like is in the visual data (`LowAgeVisualData`,
data-pipeline.md), which the core doesn't reference, so no rule can read it; the core names things (a high ground's
level) and the engine looks up how they are drawn (the level's height). Possible later: an architecture test enforcing
the rule. Creating an `EntityNode` initializes its renderer and needs `Players.Current`, so test entity rules through
their core objects.

**Player identity:** `StableId` identifies a player in the game domain (rules, state, events, saves, hashed
collections; `Player` equality is based on it, and it only changes in the lobby); the peer `Id` is a network
connection, used only for transport and session concerns (menu, lobby, RPC targeting, connections, the local player).
The core never depends on peer ids.
