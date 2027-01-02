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
| `Config` | User settings persisted to `user://`. `PreferenceSettings` edits those that take effect at once, in the main menu's `Settings` and in a running game's `GameMenu` (Escape; the game goes on, the map, mouse and camera take no input): a setting belongs there if it is read when needed or announced (`ShownPreferenceChanged`), otherwise only in `Settings` |
| `InterfaceScaler` | Clients only: draws the whole interface at the size chosen in the settings (`Config.InterfaceScale`), by the window's content scale: the game's own window grows to make room for it, one it can't resize (maximized, inside the editor) gets the largest quarter step that fits (2x: 2560x1200), which the settings and the log tell; the `Camera` and the patches' outlines undo it for the map |
| `ClientState` | Client-only view state (flattened view, movement/attack overlay toggle, UI loading) and the local presentation events (validation messages, tile focus, targeting, z-index, flatten, overlay) |
| `Players` | Lobby/game players (`Player`: Id = peer id, `StableId` = stable across reconnects/saves, Team, Faction; `IsAi`: an AI seat, whose Id no peer has, see `AiSeats`) |
| `GameMetrics` | Writes what the core `Metrics` publishes to `user://metrics` (`MetricsFiles`); `ClientGame` calls `TrackGame`/`StopTracking` with its game. A file that can't be read is set aside, so its game goes on in a new one |

`GameContext` (CLAUDE.md, rule 5; `IMapQueries` is `ClientMap`, `IEntityQueries` `Entities`) is created with the core
`Game` by `GameNode` in `_EnterTree` (before children are readied; client-only services throw on the server) and passed
down: `ClientGame` → `ClientMap.Initialize` → `Entities` → the entity nodes' `InstantiateAsChild` → `EntityNode.Context`;
abilities and behaviours use their owner's, effect chains carry it, core objects attached to the game get its
`GameNotifications`.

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
  rules itself (turn events incl. cancelling rejected candidates, attacks, unit moves, seed/game id) and hands the parts
  that are not core yet to its `IGameHost` (`ClientGame`: the map's views, initialization extras, showing placed
  entities and a lost game, sending new events such as ability execution acknowledgements). Once an event is applied,
  high ground and doodads' areas act on who came into or left them (`LastingAreas`), closing paths lock or open by who
  stands on them (`Locks`), the masks are where their providers give them (`Masks`), the triggers looking at the game
  once an event is over do (`GameEventTriggers`), and the loss check runs (`Defeat.CheckEntitiesLeft`).
  `ServerGame.ExecuteGameEvent` is the server's coordination `switch`.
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
- Saves: the core `Save` (game id, map, players, the serialized events, `GameVersion`, `DataHash`) is due at the start
  of every planning phase (`Game.SaveDue`, not while loading); `ClientGame.SaveGame()` writes it to
  `user://saves/<GameId>.save`. Loading = replaying the events, so an event's shape is part of the save format (rule
  4); content changes (`DataHash` = `Blueprint.ComputeHash`) can make replays diverge without errors, and the lobby
  marks a save whose version or hash differs. Replay pauses after `MapCreatedEvent` until `Game.Initialized` (the
  client's map, pathfinding and entities initialize over several frames). Tools replaying saves switch off
  `ClientGame.SavingEnabled`. Nothing is animated meanwhile: what moved stands where it went once the save has loaded
  (`EntityNode.FinishMove`). The `LoadingScreen` covers a new or loaded game until every player can play.
- **Metrics** (`core/Game/Rules/Metrics.cs`) are the one record of what happens in games (decided): a row per player and
  turn and a list of happenings (placed, upgraded, researched, lost, hits, defeat or resignation). Every peer records both players, the
  same (`MetricsOnEveryPeerTests`), so one client's files tell the whole game, against people and against the AI.
  `MetricsFiles` writes and reads them (a file is kept to one client from reading to writing, as several on one
  machine write to the same one) for the client, the headless runner and the dashboard alike; a replayed save
  leaves the same ones. Something new to know about games becomes a column (at the end) or a happening here, never a
  second recorder.
- Event classes live in `core/Events` (`/add-game-event`). `GameEventSerializer` writes them with an **allowlist**
  (`GameEventTypeBinder`: only `IGameEvent` and `IAbilityFocus` types plus `AllowedFrameworkTypes`, since events come
  from other peers and arbitrary type names would let a peer instantiate any .NET type) and **stable names** (the type
  name alone, read ignoring the assembly; a renamed type needs an entry in `GameEventSerializer.LegacyNames`).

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
   ...). Pressing *Next turn* sends `PlanningPhaseEndedRequestEvent` (with candidate entity positions) and ends all of
   the player's orders at once, cancelling included (decided), while the others go on planning. What they planned is
   sent when the phase ends on their peer.
2. Server waits for all players, cancels overlapping candidates from different players, emits
   `EntityPlacedResponseEvent`s + `PlanningPhaseEndedResponseEvent`.
3. Each client raises `WhenPhaseEnded`, executes planning abilities (each execution: `AbilityExecutionRequestedEvent` →
   every client executes → each replies `AbilityExecutionCompletedEvent`), then sends `PlanningPhaseEndResolvedEvent`.
   An execution of a planned action (`Ability.IsPlannedAction`) first starts its actor's action.
4. When all resolutions + ability acks are in, server emits `PlannedActionsEndedEvent`: each client ends the planned
   actions (passives may request executions) and replies `ActionEndResolvedEvent`. When all of those + ability acks
   are in, server emits `ActionPhaseStartedEvent`. A save from before `PlannedActionsEndedEvent` existed has none:
   the clients end the planned actions when the action phase starts, and the server's `TurnCoordinator` follows the
   saved `ActionPhaseStartedEvent` (it follows its own decisions when they come back).
5. **Action phase** (sequential): clients compute the initiative queue identically, rolled once when the phase starts
   (ties by creation token, then instance id; a fully disabled actor is left out), so an actor completed later (e.g.
   created by an effect) acts from the next action phase (decided); the actor in action's owner moves
   (`UnitMovedAlongPathEvent`), attacks (`EntityAttackedEvent`), uses abilities. *Next* → `ActionEndedRequestEvent` →
   each client resolves action end (`ActionEndResolvedEvent`) → server, once all resolved and ability acks complete,
   emits `ActionEndedResponseEvent` → next actor. Empty queue → next planning phase.
   An actor that must attack (`MustExecuteAttack`, gameplay-systems.md) can't end its action while it has a legal
   attack (`LocalPlayer.CanEndTurn` refuses with the reason; whether the turn is the player's to end at all is
   `HoldsTheTurn`, which drives *Next*).
   An actor with nothing to do has its action ended at once by its player's peer, as *Next* does
   (`LocalPlayer.EndActionWithNothingToDo`; the reasons, one of which is enough, are `HasNothingToDo`'s, where a new one
   goes): its action can hold nothing (`Actor.ActionHoldsNothing`: no attack, no move and no action-phase ability left
   by its stats, flags and abilities, in whatever combination: stunned, heating up), or it must attack and has neither a
   legal attack nor a move. Run by `Game` after the action starts and after each move and attack it applies, never while
   a save loads, whose events hold the request; `TurnFlow.IsEndRequested` tells it was asked. Checked only then, as
   during such an action only its own moves and attacks change what it may do (its abilities are disabled, its on-hit
   effects come before its attack, planned actions run before).

**No orders are taken once the player ended the turn or their actor's action, nor until the next phase or action starts**
(`TurnFlow.TakesOrders`; `LocalPlayer` refuses moves, attacks, abilities, placements and cancelling an ability or a
placement, with the reason): `CurrentPhase` stays Planning until the action phase starts, several round trips after the
planning phase ended, and `ActorInAction` stays until the next action starts. An ability ordered in between would be
queued on its player's peer only, and the peers part; a placement could overlap another player's, as the server was told
the placements with *Next turn*; a move or an attack would land after its action (scenarios C17, C18). The client shows
it while it waits: `LocalPlayer.IsTooLateToPlan` greys out the planning abilities' buttons and what can be built or
researched, the panel offers no activating, cancelling or available action, what was being aimed or placed is dropped,
and the initiative panel lists nobody.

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
on them, then vision is seen anew; and once more when the action is resolved (`WhenActionResolved`: what it executed as
it ended has run on every peer, before the next action or phase starts), so what an ability created gives vision at once.
It is seen anew after a planning phase started too, so what gave vision until then no longer does.

## Client composition (`app/client/game`)

`ClientGame` owns and wires (in `ConnectSignals`/`DisconnectSignals`):
`ClientMap` (`map/`: `Tiles`, `Entities`, pathfinding, fog/shadowcasting, focused tile, placement), `Camera`,
`Mouse` (Godot signals — engine boundary), `Interface` (`interface/`: entity panel, ability buttons, initiative,
resources, research, notifications, selection, turn panel, info text). UI talks to the map via C# events wired in `ClientGame`; rules notify UI
through the core domain events (UI looks them up with `GetGameContext()`) and `ClientState`. `Entities` owns all `EntityNode`s and turns ability execution requests into game events.

Panels that show the local player's state at all times:
- **Initiative** (`InitiativePanel`, always shown): in the action phase the initiative queue, its first actor
  outlined; in the planning phase the player's actors that could start a planning ability
  (`LocalPlayer.ActorsWithPlanningAbilities`), none outlined. A click selects the actor (again: deselects it), a
  double click leaves it selected and moves the camera to it (not to an unrevealed one).
- **Space** (`next_turn`): in the planning phase it goes on to the next of those actors, selected and shown, and puts the
  one left behind to sleep if it still plans nothing (`LocalPlayer.GoOnToNextActor`); with nobody left, the next press
  ends the phase. In the action phase it is the "Next Turn" button. Aiming or placing stops as it goes on.
- **Sleep** (`LocalPlayer.SleepOf`, `ChangeSleep`; the `SleepButton` next to the actor's name): who sleeps isn't asked
  about, in this planning phase ("zZ" pressed) or until woken ("zZZ"). Falling asleep with the button cancels what the
  actor plans. It is this player's own note, in no event, so a loaded game has everyone awake.
- The camera moves to each actor starting its action that the local player sees (`LocalPlayer.Sees`: their own
  always, another player's while visible).
- The mouse wheel zooms the map only while the mouse isn't on the interface (`Interface.MouseEntered`, like the
  map's clicks) and the interface didn't use it (`Camera._UnhandledInput`), so panels scroll without zooming.
- **Research** (`ResearchPanel`, below the resources in one container, so it follows the faction's number of resource
  rows): every research of the player (`Game.ResearchProgress`), greyed out until researched, the turns left while in
  progress (in brackets while paused), the description on hover. In progress is also what another ability gives when it
  executes (a core's upgrade, `Ability.ResearchInProgress`).
- **An ability's cost** (its own, not a selection's) follows its description in the entity panel, with the turns it takes
  or, while it is activated, how far it got (`AbilityNode.GetCostText`, `Ability.Progress`).
- **Too expensive is red:** the icon of an ability, building, unit or research whose consumable cost its player can't
  pay now (`Ability.IsAffordable`, `Build.CanAfford`, `Research.CanAfford`), only for the local player's own actors.
  What is already paid (activated, a research started before) isn't, nor what only lacks Celestium, which is paid over
  turns.
- **Moving a unit larger than a tile:** every tile it could cover is highlighted, and a click on any of them moves it
  where it covers that tile (`Movement.TargetCovering`); its own sprite never hides a tile it can move to.
- **Notifications** (`NotificationPanel`, left, above the hovering panel): the core `EventLog` (started by
  `ClientGame` before the game's first event, `Game.StartEventLog`) records what the player saw happen; its news
  (`EventLogEntry.IsNews`: nothing the player just commanded, `ICommandEvent`, nor a minor detail, a phase start, a
  doodad or a saved game's past; finished research and builds completed in a later phase are reminders, so news)
  comes in as toasts that linger 10 seconds (longer while hovered); the logs button shows the whole log (its last 500
  lines) in their place. Details on hover. Backgrounds are scaled 4× like the rest of the interface, text is not.
  Decided: every player's happenings are logged alike, only what the player saw; a toast only for what the player did
  not just do themselves (a finished research is a reminder, so it is news); no entry for a doodad appearing or going
  (the ability making it is logged) nor for a placement cancelled before it entered the game. A behaviour one source
  gives several entities at once (a Power Pole's shields), or that ends on several at once, is one line naming them all
  in its details; one an enemy puts on the player's entities keeps a line, and a toast, of its own for each.
  The panels that follow state without one notification for it (research, planning actors) look at it four times a
  second.

What the map draws beside the entities: `MapPreviews` (ability previews, data-pipeline.md "Previews", and the masks of
what is placed or selected, "Visual data") and `MapArrows` (arrows to targets, reservations and what an actor created,
e.g. its danger zone), both driven by `ClientMap` from the same selection and core state, and `CreationPreview` (what an
ability with a second aim would create on the hovered tile: its tiles and a copy of the aimed entity's sprite, green or
red); the previews are updated
before `ClientMap` checks its pause, since the map stays paused while a client waits for the other peers.

An ability with a second aim (gameplay-systems.md) is aimed in two steps in `ClientMap`: a right click on an entity
(`_firstAim`) shows the second area around it, one on a tile uses the ability, a left click goes back a step. Nothing is
sent before the second.

How entities are drawn and pointed at:
- **Looks** (`EntityNode.Show`): a sprite (`EntityRenderer`: sorted with the others, raised to its tile's height, any
  entity, a doodad too) or a patch (`EntityPatch`, in a `CanvasGroup` so that, hovered or selected, it is outlined
  around its own shape, `PatchOutline.gdshader`). A doodad that doesn't occupy space lies on the ground
  (`EntityRenderer.LieOnGround`): drawn below whoever stands over its tile (a structure around it too), above what
  provides its high ground, outlined only while highlighted. Moves are animated step by step, a dragged entity in step
  with what drags it, a move made in parts as one; `Entities.EntityMoving` lasts until every moving view finished, a
  view destroyed on its move goes once it is shown there, and one appearing where moving views have yet to pass
  appears once they left its tiles (`Entities.AdjustGlobalPosition`).
- **Whoever can be hurt** (`EntityNode.CanBeHurt`: an actor, or a doodad standing in as one) has health bars
  (`VitalsBars`, a part of `EntityNode.tscn`), its stats in the panels and damage previews over it. A doodad drawn as
  its creator (data-pipeline.md, `Likeness`) takes the sprite, side and facing that was shown as it came
  (`DoodadNode.TakeLikeness`), and keeps them.
- **Hovering** prefers actors: the top actor (or occupying doodad drawn as a sprite) by its sprite, else the tile's
  last occupant, else the tile's last doodad (none while aiming an attack or an ability); the views' list of what is on
  a tile (`Tiles.TileInstance.GetEntities`) has its doodads, then its occupants.
- **A behaviour's look** (data-pipeline.md, "Visual data"): an entity whose behaviour switches its look is drawn with
  it as its own sprite (hovered by its opaque pixels, selected, outlined and sorted as itself), its own look back when
  the behaviour ends; it follows the behaviours, so a loaded save shows it. A clinging one is drawn in front of its host
  (`EntityRenderer.Cling`) at the host's top centre (`TopCentrePixel`), and the members of a body show every member's
  health bars while any of them is hovered or selected. Decided: a switched look, not a mark, as a mark
  isn't the unit and couldn't be hovered or selected as it.
- **Standing for an actor** (`Core.Entity.AimedAt`, `Entities.StandsFor`): such an entity stays the hovered one (an
  attack on it is in range where it is), outlined with its actor; clicking it selects the actor; the reach shown and
  the hovering panel take it as the actor (the panel names first the one whose stats it shows).

Considered, not built: looks made in the Godot editor (bones, particles, several sprites), one more kind of look, a
scene by path in `visual.json` (never from a player or a save), instantiated in place of a sprite, patch or overlay
and driven by `AnimationPlayer` animations named after the moments (`appear`, `idle`, `resize`, `disappear`; later
`move`, `attack`, `hit`, `die`), with the transition rules carried over. It would have to give what a sprite gives for
free (bounds for health bars, sorting and the cursor, what outline and tint apply to, a button image). Kept possible
by typed looks, one factory from a look to its node (`EntityNode.Show`) and `EntityRenderer` being the only class
touching an entity's `Sprite2D`.

The host's client also plays the AI seats (`ClientGame.HostAiSeats`): see "AI player" below.

## Movement and occupation (`pathfinding/multipurpose` first)

Where a unit can move or pass and what blocks it is decided by the pathfinding library `MultipurposePathfinding`
(`pathfinding/multipurpose`, pure .NET, on `DijkstraMap`): one graph per team and per unit size (MxM), points on the
low ground and on high ground, terrain weights, occupation (entities given with their own rules:
`PathfindingEntity.CanBeMovedThroughAt` / `CanBeMovedOnAt` / `AllowsConnectionBetweenPoints`, per team), high ground
and ascendables (paths up), and diagonals. It asks an entity whether a connection is allowed when it builds the
connections, so a changed answer (a closing path's lock: `Locks`, `Data.Ascendable.ClosingEnabled`) has the core build
them again around the entity (`Entity.PassRuleChanged`, as for a pass rule; `GateTests`). A unit's footprint is its point and the highest point
at each of its other positions; a unit standing there occupies the same points (`PathfindingEntity.OccupiesFootprint`,
as `TileGrid.GetOccupiedTiles` has it), so one with its point on a step also keeps others off the low ground beside it. A point is passable for size s when that s×s footprint is passable for every entity
nearby and its heights connect smoothly (`GetAvailablePoints`, `FindPath`); a unit can stand on it when every entity on
the footprint lets it stop there (`CanStandOn`: e.g. it passes through allies but can't stop on them). So a larger
unit may stand partly on an ascendable high ground, from the high ground or from the low ground: an ascendable step
connects to both, so such a unit interacts with the entities on both levels (decided).
Inside, each combination of climbing, team and size is a `Layer` over the map: its points' states (`PointStates`) and
connections (`DijkstraMap`'s `PointStore`) are flat arrays by point id, cut into pages. A copy shares the pages until
either side writes to one, so copying costs next to nothing (see "Copies of a running game"). A `Point` always tells the
current state of the graph it is of. *Open:* a search takes at most as many steps as the graph has points, counting a
point again when it is reached at a lower cost, so it can stop before it found every place in range. No game has shown it
(1,000 searches of bot games on three maps); scenario Z290 of `PathfindingPipelineTests` expects a corner to be out of
reach only because of it.
What an entity reaches (melee targets, `Unit.GetAttackTargetTiles`) is `GetPointsInReach`: from each point of its
footprint along the connections between neighbouring points, going on only through points its team can pass (a
reached point may hold an enemy or a structure). So melee needs a path to its target, also for a distance over 1:
nothing from high ground without a path down (and nothing up there from below), both levels from an ascendable step,
nothing past a structure or an enemy (decided; a closed ascendable connects only its allies). Ranged attacks ignore
paths.

Followers (decided): a moving entity may drag a `Follower` (its summary: how it trails its source). Where it ends
depends on the whole path, so `GetAvailablePoints` and `FindPath` given a follower search pairs (the source's point,
the follower's point) at the source's own costs (`Dijkstra.GetStepsFrom`): a point is offered when some path within
range leaves the follower where it may end, and `FindPath` returns the cheapest such path, not necessarily the
shortest; `GetFollowerPoints` is the one place the follow is computed along a path. In the core a unit's follower is
what is tethered to it (`Movement.FollowerOf`, gameplay-systems.md `Tether`): its moves, reach and path
(`Movement.FindPath`, also the path the client shows) take it, and `GameMap.MoveUnit` drags it. An occupying doodad
(`OccupiesSpace`) is a pathfinding entity like a unit.

Bodies (`Body`'s summary: how they are queried and move): entities standing on one another's tiles, in the core those
a tether on a leash of 0 ties when both occupy space (`EntityBody`, `Tether.HoldsInBody`; any number of members, the
data decides who may join). `GameMap.MoveUnit` carries the members and the follower. A tether starting out of its
leash brings the one its data names within it (`Movement.JoinTether`), and its own rules (`Movement.CanTether`) refuse
the effect applying it. Who passes a unit is its pass rule (`Unit.CanBeMovedThroughAt`: the flags `BlocksEveryone`,
`BlocksNobody`), decided again when they change (clearing the whole pathfinding cache, `GameMap.OnPassRuleChanged`:
flags change rarely). Decided: the body is what a leash of 0 between two that occupy space means, so it is the
tether's rule; who may pass it is the data's (the flags, not a tether property, which no pair-less content would use).
A body drags one follower (the first by instance id), and a follower has no follower of its own: no content needs
more.

Passages (`Passage`'s summary; the content's one: through units): each entity's pass rule is given the mover's passage
and decides (in the core `Entity.CanBeMovedThroughAt(point, team, passage)`, a unit's passage being `Unit.Passage`).
Decided: no graphs per passage (they would multiply the graphs' memory, and one team shared by such movers couldn't
judge team-dependent rules such as closing gates): a mover with one is searched on its team's graphs with steps of its
own (`MoverSteps`).

Pushes (`GetPushPath`, its summary): step by step towards a direction, each step one the entity could take (with its
connector, the corner rule for diagonals) onto a point it can stand on, its follower following and a tethered entity
staying within its leash (`Leash`); it stops before the first that fails. The steps go through `MoverSteps` without a
passage, so a damage preview can have the entities it already pushed stand where it put them (`MovedEntity`). In the
core, `Movement.PlanPush`/`Push` give it the unit's follower and leash and apply the push as a move in parts.

Climbing: the graphs are also per `LowHighGroundConnector` (every up × down climbing cost in the content,
`MovementRules.ClimbingConnectors`; `Default` allows neither): a high ground point connects to the low ground points
next to it at the step's cost plus the connector's extra (infinite where not allowed). Queries take the unit's
connector (`Unit.Climbing`, from its buffs' `ClimbingModification`s); a step's weight (`GetStepWeight`) is charged as
movement times the terrain entered (`MovementRules.CostOf`). Each connector adds a full set of graphs (on a 100×100
map, sizes up to 3, two teams: ~100 MB and ~0.5 s of initialization each). Only size 1 climbs: a larger footprint
can't cover both levels of a climb. Open until the content has a larger climber (decided): **jumps** (a footprint fully
on the low ground connects to one fully on the high ground, as the skipped scenarios in `PathfindingPipelineTests`
expect) or **straddling** (a footprint covers both levels where its connector allows the climb). A siege tower letting
units onto a wall is a moving ascendable: a design of its own.

An entity's level (decided): its point's level (`Entity.IsPointOnHighGround`) is where it stands in the pathfinding and
which tiles it occupies; the rules take it as on high ground while any tile it occupies is (`Entity.IsOnHighGround`,
set by `TileGrid` from its tiles: vision, the "high ground only" and "low ground only" validators, the tiles right below
a ranged attacker, the fall), and it is drawn at the height of its highest tile (`UnitNode`). What it reaches and where
it stands go by each tile; which high grounds' buffs it gets is their searches' (by the tiles they find).

The core wraps it: `GameMap` (`core/Map`) feeds it the entities (`AddOccupation` / `RemoveOccupation`, high ground and
ascendables from `HighGroundProvider` behaviours) and puts its points onto the `TileGrid` tiles; `TileGrid` keeps each
tile's occupants (`GetOccupiedTiles`: a unit occupies its footprint's tiles, any other entity those of its level) and
doodads (what a doodad that doesn't occupy space covers);
`Movement` (`core/Game/Rules`) asks it for the reachable points (`GetAvailableMoves`) and keeps those the unit can stand
on (`CanStandOn`, the pathfinding's). What isn't finished inside a destroyed structure (a unit in training on its walkable
tiles) goes with it (decided). When a high ground's provider is destroyed (`Destruction`), an entity on it falls
to the low ground with fall damage only when none of its tiles is high ground without it (a larger unit standing
partly on it from the low ground too); one with a high-ground tile left stays up, unhurt, on the low tiles where the
provider was (its point too, when it stood there). It moves on from there only by a step to where it fits (each step's
footprint must connect smoothly, as for any move): along the high ground left, or down a path next to it
(`FootprintTests`); with no such step next to it, it is stuck (scenario F38).

Reservations (`GameMap.Reserve` / `Release`, core `Reservation`): tiles held for an entity coming there (a tile and a
size, on its level; `Tile.Reservation`). They count as occupied for `TargetIsUnoccupied`, and the pathfinding gets
an entity of their own there that no unit can stand on and every team can pass through when `Passable` (blocking
everyone otherwise). They are rules state, made and released while events apply, so the same on every peer (and in
`GameSnapshot`). Views: `IMapView.ShowReservation`/`HideReservation`; the client draws an arrow from the entity coming
to the tile and, while the cursor is on a reserved tile, hovers the reservation's hover target, both only while the
local player sees the entity or the tile (`MapArrows`, the hovering in `ClientMap`).

The complex scenarios of `PathfindingPipelineTests` (rule 8) are the user's, from their Google Sheet (link and legend
in the class): no new test goes there. A new pathfinding test goes in another test class, a feature's own (e.g.
`BodyTests`) or a fitting one (`FollowerTests`, `PassageTests`, `PushTests`), its scenario drawn in a comment next to
the test method (decided: no CSV blocks).

## AI player (`ai/LowAgeAI`)

An AI seat is a player the computer plays. As the core's design expects ("Perspectives" in "Layering" below), it is a core `Game` from its seat's perspective (it sees only what a human in the seat would)
plus a controller that gives commands like a human client: its commands are ordinary events, so saves and replays need
nothing special. Decided: AI seats run on the host's client; the first opponent is the
random bot (a stronger AI is a later plan: a strategy layer, difficulty levels measured by bot games); saves remember
AI seats and a human can take one over; setups are one human against AIs or mixed games, not AI-only games.

- **The AI project** (pure .NET, on the core only; the classes' summaries have the details): `RandomBot` decides random
  legal commands through its game's `LocalPlayer`, every decision a probability in `BotWeights`, as sequences of steps
  (`IAiDecisions`: any other decision maker can take its place); `AiController` takes its steps as its game's turn flow
  calls for them; `AiPlayer` is a seat (its own `Game` without views, and its controller); `AiSeatHost` holds a
  session's seats.
- **The host** is the player who starts the game (`Client.StartGame` sends its peer id: `Client.HostId`, `IsHost`). Its
  `ClientGame` creates the `AiSeatHost`, gives it every event it receives, sends the seats' requests like its own and
  ticks it every frame at the host's "AI Speed" setting (`Config.AiSpeed`); continuing a save, the seats load it first.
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
step 6), behaviour-preserving: the runner scenarios and bot games pass and the Godot smoke test stays clean. Each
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
- **Copies of a running game** (`Session.Copy`, `common/Copying`): to try something out, a session is copied as it
  stands, both players' games included, and goes on by itself; with the same commands it goes on as the original would,
  dice included. `ObjectCopier` walks whatever the games are made of, so a new class or field needs nothing written for
  it. `GameCopies.Rules` says what is shared because it never changes (the content, players, past events, the
  pathfinding's configuration): **an object of a shared type must not change while a game runs.** Listeners from outside
  (views, bots) are left out, and a type it doesn't know is refused with its name. An object can copy itself in a better
  way (`ICopiesItself`, as the pathfinding's pages do).
- **Perspectives:** every `Game` applies the same ordered event stream; its perspective only decides its intents
  (the requests its controller may send), its own pending plans (reservations applied at activation for its own
  player, for others when their execution event arrives) and vision. Shared rules never read the perspective, and
  nothing global is reachable from the core (content, players, options and the seed are passed in), so several
  `Game`s coexist in one process (AI seats, the runner). The server doesn't simulate (anti-cheat is a post-prototype
  concern; a perspective-less `Game` could run there later).
- **Determinism:** rules iterate in a fixed order (the registry's creation order, or by instance id where peers create
  entities at different moments, e.g. a defeat); phase and action starts run synchronously (the engine may defer views
  only); a destroyed entity leaves the registry at once (its view is freed later); nothing in the rules depends on
  frames. What a bot chooses from never follows instance ids, which differ between two games of one seed (the bot
  games' determinism check): `LocalPlayer.LegalAttacks` comes in the order of the attack's tiles.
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
need through parameters or interfaces), and rule constants live in core (`MovementRules.SearchIncrement`). Blueprint
classes (CLAUDE.md, code conventions) take only runtime state on top of their blueprint. Not blueprint-configured on
purpose:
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
