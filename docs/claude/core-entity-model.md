# Core entity and map model — design proposal (option A)

Status: **proposal for review** (2026-12-09), nothing implemented yet. Context: step 3 of the core refactor
(architecture.md "Layering"). Everything that could move to `core/` without deciding who owns entity and map state
has moved; this document proposes how the rest moves.

## Decisions (2026-12-09)

1. **The core root is called `Game`.** The conflicting engine node `Game` is renamed to `GameNode` (step 0);
   `ClientGame`/`ServerGame` keep their names (no core counterparts).
2. **One `Game` per perspective.** A `Game` is created for a local player (or none: an observer or a test) and keeps the
   local-player logic in the core, as an explicit part of the instance. Several `Game`s must be able to coexist in
   one process (e.g. one per AI opponent, all fed the same events, only one rendered). See "Perspectives" below.
3. **Deviations are decided one by one.** No blanket updates: each behaviour change a step causes (a failing runner
   scenario or bot problem; until 2026-12-15 a save replay baseline difference) is investigated and either fixed
   (behaviour-preserving) or accepted as a deliberate change, explained individually in the PR — so bugs are not
   hidden by updating expectations.
4. **Step 5 may bump `Constants.GameVersion`** for the moved focus types; old saves keep loading through
   `GameEventTypeBinder` legacy names.
5. **No server-side simulation in this migration.** Anti-cheat is a post-prototype concern; the server stays a relay
   and phase coordinator. The per-perspective model allows a perspective-less `Game` on the server later.
6. **`camou-infiltration` is adapted after the migration.** Its conflicts are resolved then (by Claude), so the
   migration does not wait for it.

## Goal

The core owns **all game state and rules**; Godot nodes become **views** (rendering, animation, input) and the game
layer becomes an **adapter** (transport, saves, UI). Then the game can run without Godot: scenario tests, the
random-player bot, faster save replays, and later possibly another client.

Non-goals: changing gameplay, the lockstep networking model (clients simulate, the server relays and coordinates
phases), server-side simulation (post-prototype, decision 5), the save format (event lists) or `data.json`.

## Where we are

Already core: `ResourceLedger`, `ResearchState`, `TurnFlow`/`TurnCoordinator`, `ActorStats` + `Stat`s,
`EntityLifecycle`, `StructureFootprint`, `DamageTypeResolver`, `ActionEconomy`, `EndsAt`, `Amount`, `Behaviour` and its
subclasses (`Buildable`, `Buff`, `ExtraAttack`, `Income`, `InterceptDamage`), `Ability`, `AbilityValidator`, all game
events and their serializer.

Still app-side, all because they work on `EntityNode`/`ActorNode`/`Tiles.TileInstance` objects:

| Area | Where (lines) | Depends on |
|---|---|---|
| Entity state and orchestration | `EntityNode` (520), `ActorNode`, `UnitNode`, `StructureNode` | renderer, `EventBus`, nodes |
| Entity registry, creation, placement, movement, attacks | `Entities` (735, **client only**) | nodes, input, renderers |
| Map, tiles, occupation, high ground, vision, pathfinding | `ClientMap` (1152), `Tiles` (782), **client only** | Godot tile maps, `MultipurposePathfinding` (pure .NET) |
| Effect chains, targeting, filters | `Effects`, `EffectNode`s, `FilterEvaluator`, `SearchNode` | entity/tile nodes |
| Validators and triggers | `ValidationHandler`, `TriggerHandler` | entity/tile nodes, effect chains |
| Ability lifecycle | `ActiveAbilityNode` (activation, reservation, execution, requeue, cancel), `*Node.Focus` | entity nodes, local player |
| Behaviour wiring | triggers, conditional/initial/final effects, modification flags, `HighGroundNode`/`AscendableNode` | effect chains, map |
| Services and notifications | `GameContext` (+ `IEntityQueries`, `IMapQueries`, `ITurnQueries`), `EventBus` (21 subscriber files) | node types |

Facts that shape the design:

- **The server does not simulate.** Map, entities and tiles exist only on clients; the save replay runs the client
  path headlessly. This migration keeps it that way (decision 5).
- **Rule order comes from node lifecycle today.** `EventBus` handlers run in subscription order, and nodes subscribe
  in `_Ready`, i.e. in creation order (`PhaseStarted` has 10 subscriber files, `EntityDestroyed` 9). `Turns`
  deferred `PhaseStarted`/`ActionStarted` to the end of the frame, and the event queue waited for them
  (`HasPendingDeferredEvents`; removed in step 6, the notifications are synchronous now). Destroyed entities/behaviours are `QueueFree`d and filtered out of queries until freed.
- **Some rules read the local player** (`Players.Instance.Current`, 12 uses in `app/shared/game`), in three kinds:
  *intents* (only the owner requests execution, requeues, ends its action: `ActiveAbilityNode`, `PassiveNode`,
  `TurnFlow`), *own plans applied early* (the owner applies its reservation — action, consumable resources, build
  helpers, "targeted by" — at activation, other peers only when the execution event arrives: `ActiveAbilityNode`,
  `BuildNode`, `TargetNode`), and *vision* (placed entities visible to their owner, fog of war: `EntityNode`,
  `UnitNode`). During planning each peer's state therefore legitimately differs (hidden information) and converges
  when the events execute.
- **Movement animation gates only input** (`Entities.EntityMoving`), not rules: the position changes immediately.
- **Focus types are serialized** inside `AbilityExecutionRequestedEvent` by simple name (`BuildFocus`; core types
  since v0.6.5, the old nested names such as `BuildNode+Focus` are legacy names).

## Target shape

```
data (blueprints, IDs) ◄── core (state + rules + domain events) ◄── game (views, input, transport, saves, UI)
```

Core types (names follow `Data X → core X → Godot XNode`; final names after the namespace step):

- **Root `Game`**: one per game and perspective (see "Perspectives"). Owns the players, `TurnFlow`, resources,
  research, the entity registry, the map, `SharedRandom`, and **applies game events** (`Apply(IGameEvent)`, the
  switch that is in `ClientGame.ExecuteGameEvent` today). Replaces the app's `GameContext` as the composition root;
  the typed services (`IEntityQueries`, `IMapQueries`, `ITurnQueries`, `IResourceService`, `IResearchService`) become
  core interfaces over core types.
- **Entities**: `Entity` → `Actor` → `Unit` / `Structure` (later `Doodad`, which has data but no runtime yet), each
  `IClassFromBlueprint` of its data type. An entity owns its instance id, player, position, rotation, footprint, `EntityLifecycle`, modification
  flags and behaviours; an actor adds `ActorStats`, `ActionEconomy`, abilities and "working on". The orchestration that
  `ActorNode` does today (damage pipeline with interception, heal, destroy, creation progress) moves here.
- **`EntityRegistry`**: creation (from blueprint + event), lookup, destruction, iteration in a **deterministic order**
  (creation order, matching today's node order), plus "being destroyed" handling without `QueueFree`.
- **Map**: core `Tile` (position, terrain, target type, occupants, high-ground points), the map grid, occupation,
  placement validity, high ground and pathfinding (wrapping `MultipurposePathfinding`), and vision per player
  (revealed tiles). `Tiles`/`ClientMap` keep tile maps, overlays and coordinates (`GetGlobalPositionFromMapPosition`
  leaves the queries).
- **Targets**: a core `ITargetable` implemented by `Entity` and `Tile`; "targeted by" becomes a view concern or a core
  relation without node types.
- **Effects**: core `EffectChain` (today's `Effects`) and effect classes named after their blueprints (`Damage`,
  `Heal`, `Destroy`, `ModifyPlayer`, `ApplyBehaviour`, `Search`), `FilterEvaluator`, `ValidationHandler`,
  `TriggerHandler`.
- **Abilities**: the activation/execution/requeue lifecycle and the ability subclasses (`Build`, `Instant`, `Passive`,
  `Research`, `Target`, `Toggle`) with their activation requests and focuses.
- **Domain events** instead of `EventBus`: typed C# events on the core objects (e.g. `EntityRegistry.EntityCreated/
  Destroyed`, `Actor.Damaged/Healed`, `TurnFlow.PhaseStarted`, `ResourceLedger.PlayerResourcesUpdated`). Views
  subscribe to them; rules call each other directly in a fixed order instead of reacting to broadcasts.
- **Perspective inside the `Game`, explicit**: the local player is a constructor parameter, not a global; the
  perspective-dependent parts (intents, own pending plans, vision) are isolated behind it, the shared rules never
  read it. Controllers (human input, AI) decide what to send and issue game events through a relay.

Godot side: `EntityNode` & co. become views created by a view registry when the core raises `EntityCreated`, reading
core state and playing animations; `Entities`/`ClientMap` keep input, selection, overlays and placement preview;
`ClientGame` forwards game events to `Game.Apply` and saves; UI reads core state.

## Perspectives (one `Game` per player)

A `Game` is built for a perspective: `new Game(content, players, localPlayer, seed, rules)` with `localPlayer` null
for an observer or a test. Every `Game` applies the same ordered event stream; the perspective only decides:

- **intents**: which requests its controller may send (only for its own actors and focuses);
- **own pending plans**: reservations applied at activation for its own player, and for others only when their
  execution event arrives;
- **vision**: what its player has revealed (fog of war), and what a view may show.

Shared rules never read the perspective. The current all-perspectives replay check (end states equal across
perspectives once the events executed) becomes a core test that runs one `Game` per player side by side.

Requirements this sets:

- **No global state reachable from the core**: content data, players, configuration rules (e.g.
  `AllowSameTeamCombat`), random seed and logging are passed in; `Players.Instance`, `Data.Instance`, `EventBus`,
  `Config.Instance` stay engine-side. Then any number of `Game`s can coexist in one process.
- **A relay feeds all instances**: over the network the server does it (as today); offline (e.g. against AIs) an
  in-process relay delivers each event to every `Game` in the same order.
- **AI opponents** are a `Game` (their perspective) plus an AI controller that issues events like a human client; the
  engine renders only the human player's `Game`. An AI therefore cannot see more than a human in its seat. Cost:
  every AI simulates the whole game, which is acceptable for a turn-based game.

Alternative considered: a single shared `Game` with per-player view objects. Cheaper to run, but it needs a redesign
of planning (pending plans as per-player layers on top of shared state) and makes it easy to leak hidden information
to an AI.

## Determinism and ordering (main risk)

Today's outcomes depend on the order in which nodes were created (handler order), end-of-frame deferral of phase/action
starts, and "queued for deletion" filtering. The core model makes all three explicit:

1. **Order**: wherever a broadcast drives rules (phase start/end, action start/end, entity destroyed), the core
   iterates its registry in creation order and calls the rule directly. Each step reproduces the current order for
   the handlers it moves; mixed states (some handlers core, some still on `EventBus`) keep the `EventBus` raise at the
   same point.
2. **Deferral**: phase/action starts run synchronously in the core; the engine may still defer the view update.
   `HasPendingDeferredEvents` goes away once no rule listens to the deferred `EventBus` events.
3. **Destruction**: a destroyed entity/behaviour is removed from the registry immediately (today's
   "`IsQueuedForDeletion` is false" filter becomes the default); the view frees its node later.

Gate for every step: build, all tests (the runner scenarios and bot games included) and the Godot smoke test clean.
Each deviation is decided individually (decision 3): fixed, or — if the current order is an accidental bug — accepted
as a deliberate change and explained on its own in the PR; never a blanket update of the tests' expectations.

## Migration steps

Each step is a PR (or a short chain), behaviour-preserving unless stated. Progress is tracked in architecture.md
"Layering".

0. **Namespaces and renames** (already planned): one namespace per project, `Core`/`Data` aliases, rename the `Data`
   autoload, the research-definition `Research` and the `Game` node (→ `GameNode`, with `Game.tscn` and the two
   inheriting scenes). Prerequisite: the steps below add many same-name core types.
1. **Core entities, re-homed state.** `Entity`/`Actor`/`Unit`/`Structure` holding what is already core
   (lifecycle, stats, footprint, behaviours, abilities, action economy) plus position, player, rotation, modification
   flags. Nodes get an `Entity` property and delegate; they still subscribe to `EventBus`. Moves the damage/heal/
   destroy orchestration from `ActorNode`. Low risk.
2. **`EntityRegistry` and core `ITargetable`.** `IEntityQueries` returns core entities; a view registry maps core
   entity → node. Callers that need a node look it up through the view registry. Medium risk (many call sites).
3. **Core map.** `Tile`, occupation, target types, placement validity, high ground points, pathfinding, vision;
   `IMapQueries` in core; `HighGroundNode`/`AscendableNode` rules move. High risk (largest area, pathfinding
   initialisation order).
4. **Effects, filters, validation and trigger handlers** to core (their targets are core now). Behaviour wiring
   (triggers, conditional/initial/final effects) moves with them. Medium risk.
5. **Ability lifecycle and focuses.** Activation, reservation, execution, requeue and cancel to core, with the
   local-player parts (intents, own pending plans) behind the `Game`'s perspective. Focus types move, so their serialized names change: add the old names to
   `GameEventTypeBinder.legacyNames` (old saves keep loading) and bump `Constants.GameVersion`. High risk.
6. **`Game` and domain events.** Event application moves from `ClientGame` into the core `Game` (built for the
   local player); `GameContext` moves to core; `EventBus` subscribers switch to domain events one by one, then `EventBus` is deleted;
   `HasPendingDeferredEvents` and the `Turns` adapter's deferral are removed. High risk (ordering).
   Status (2026-12-10): done — the turn flow, map and pathfinding are in the core `Game`, notifications are synchronous
   core domain events, `EventBus` is deleted, and events are applied by `Game.Apply(event, IGameHost)`, including
   ability execution, entity creation and placement, and a lost game; the host (`ClientGame`) only shows them.
6b. **Rules still driven by the engine** (audit 2026-12-10, before step 7). Each is one PR, behaviour-preserving
   unless noted:
   1. ✔ vision: the core game sees anew at the action phase's start and after each action, and units see along their
      path (`GameMap.UpdateVision`/`AddVision`); rule options (line of sight, initiative ties, same team combat)
      are `IGameOptions` (`Config` on a client).
   2. notifications forwarded by nodes. The core objects subscribe themselves at the moments their nodes did:
      handlers run per entity in creation order (entity, each ability's cooldown then the ability, each
      behaviour's duration then the behaviour), after the game-level ones.
      - ✔ income at a phase's start (`Resources`), cooldowns and durations (`EndsAtNode`), abilities'
        notifications and execution requests (`ActiveAbilityNode`, `PassiveNode`, `BuildNode`), restoring movement
        and action economy (`UnitNode`/`ActorNode.OnPhaseStarted`);
      - ✔ behaviours: triggers (`TriggerHandlerNode`), the owner's destruction (`BehaviourNode`), the work done when
        they start (`IncomeNode`, `HighGroundNode`, `AscendableNode`, `ExtraAttackNode`.`OnStarted`);
      - the turn flow hearing about destroyed actors (`Turns`) moves with destruction (6), since it runs after the
        map's destruction handling.
   3. ✔ initiative order (`Game.GetActorsSortedByInitiative`) and placing the starting entities
      (`Game.PlaceStartingEntities`, `StartingPlacement`); candidates are placed by `Game.PlaceCandidate`.
   4. ✔ map initialization: the core game creates its map on `MapCreatedEvent` and initializes it at once
      (`GameMap.Initialize`: ground tiles, pathfinding, points); the engine only paces the tile visuals.
   5. ✔ attack targeting: `Actor`/`Unit.GetAttackTargetTiles`, `Unit.Reach`, `Entity.CanBeTargetedBy`,
      `Game.ValidateAttack`/`RequestAttack` (passives react, the attack is requested through `Game.EventRequested`).
   6. ✔ destruction in the core (the former "Follow-ups" item): the game drops units off a destroyed entity's high
      ground (fall damage) and removes its occupation, the turn flow hears about destroyed actors, behaviours leave
      the game when they end (`Behaviour.LeaveGame`: stop listening, unregister income, remove high ground, revoke
      extra attacks), destroyed entities leave the game (abilities and the entity stop listening) and the
      registry. Baselines did not change; before, extra logging changed 14 of 20 replays (frame timing), now the
      same probe changes none.
   7. ✔ the local player's requests in the core: moves (`Game.RequestMove`, `GetAvailableMoves`), cancelling
      candidates (`Game.CancelCandidate`; a destroyed own candidate sends its cancellation), losing through an
      effect (the game sends `GameLostEvent`), plus a unit's starting movement and the occupation of confirmed
      placements. Together with `RequestAttack`, `PlaceCandidate`, `PlaceStartingEntities`, ability activation and
      `TurnFlow.RequestEnd`, a player (or a bot) can play through the core game alone.

   Left in the engine on purpose (not rules): input and the UI's own checks (hovered tiles, whose turn it is,
   reachable tiles for larger units), rendering and pacing of visuals, the map file being read into a
   `MapCreatedEvent` (`Creator`, Godot image loading), saving, and the server's session work (relaying events,
   waiting for every client to load before `InitializationCompletedEvent`); a headless runner provides its own.
6c. **Review follow-ups** (2026-12-11):
   1. ✔ tests build their own content (`TestContent`, `TestBlueprints`); only `RealContentTests` reads `data.json`.
   2. ✔ `Game` composes rule components (`core/Game/Rules`) instead of holding the rules itself; `Game.LocalPlayer`
      is the local player's entry point.
   3. the UI still orchestrates rules. Reviewed spots (UI → core), one PR per batch:
      - ✔ A. who may act and when: `ClientMap` ("It is not your turn!" from the view's `Map.ActorInAction`, "Cannot
        execute actions for another player"), `EntityPanel.AbilityActivationAllowed` (owner, the ability's phase, the
        actor in action), `SelectionPanel`/`TurnPanel`/`Camera`/`InformationalText` (owner checks through the
        peer-id based `Players.IsActionAllowedForCurrentPlayerOn`) → the turn flow's actor in action and
        `LocalPlayer.Owns`/`CanActWith`/`CanUse`, checked by the commands themselves.
      - ✔ B. using abilities: `EntityPanel` (instants, cancelling), `ClientMap.ExecuteTarget` (targeted abilities,
        helping to build), `OnInterfaceSelectedToResearch`, and placement (`OnInterfaceSelectedToBuild`,
        `Entities.SetEntityForPlacement`/`UpdateEntityInPlacement`, `ExecutePlacement`: the build ability is activated
        before the entity becomes a candidate, without undoing it when that fails) → `LocalPlayer` commands with core
        requests and a core placement preview (begin, move, rotate, confirm atomically, cancel); the node
        `ActivationRequest` DTOs and `ToCoreRequest` go away.
      - ✔ C. what can be chosen: `BuildNode`/`ResearchNode.IsSelectableItemDisabled` (research needed,
        `Config.ResearchEnabled`, already researched), `AbilityButton` (research needed) → core queries on the
        abilities, the research switch as an `IGameOptions` option.
      - ✔ D. where to move and attack: `ElevatableTiles.SetAvailableTiles` (`CanTileBeMovedOn`, dilation for the
        unit's size), the attack type of a hovered tile (melee over ranged) → `Movement`/`Combat` queries the
        overlays draw.
      Staying in the UI: input, selection, drawing overlays and texts from core queries, animation gating.
7. **Headless runner.** Run `Game`s from a save or a scripted scenario without Godot, one per perspective, with an
   in-process relay: core-level save replay (fast, in `dotnet test`), scenario builders, then the random-player bot
   (a `Game` plus an AI controller).

Rough size: 10–15 PRs. Steps 3, 5 and 6 carry most of the risk; steps 1–2 are mostly mechanical.

## Alternatives considered

- **Option B — core rules over interfaces the nodes implement** (like `TurnFlow<TActor>` with `ITurnActor`). Less churn
  per step and useful as a bridge inside a step, but the state stays in nodes, so the game still cannot run without
  Godot and the goal (headless simulation) is not reached.
- **Big-bang rewrite of the simulation in core** next to the existing nodes, switching over at the end: avoids the
  mixed states but cannot be verified until the very end and blocks content work for its whole duration.

## Follow-ups (must be done, tracked here)

None at the moment (destruction moved into the core in step 6b.6).

## Open questions

None at the moment; new ones are added here as the steps are designed in detail.
