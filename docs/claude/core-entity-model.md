# Core entity and map model — design proposal (option A)

Status: **proposal for review** (2026-12-09), nothing implemented yet. Context: step 3 of the core refactor
(architecture.md "Layering"). Everything that could move to `core/` without deciding who owns entity and map state
has moved; this document proposes how the rest moves.

## Goal

The core owns **all game state and rules**; Godot nodes become **views** (rendering, animation, input) and the game
layer becomes an **adapter** (transport, saves, UI). Then the game can run without Godot: scenario tests, the
random-player bot, faster save replays, and later possibly server-side simulation or another client.

Non-goals: changing gameplay, the lockstep networking model (clients simulate, the server relays and coordinates
phases), the save format (event lists) or `data.json`.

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
  path headlessly. A core model makes server-side simulation possible but this proposal does not require it.
- **Rule order comes from node lifecycle today.** `EventBus` handlers run in subscription order, and nodes subscribe
  in `_Ready`, i.e. in creation order (`PhaseStarted` has 10 subscriber files, `EntityDestroyed` 9). `Turns` defers
  `PhaseStarted`/`ActionStarted` to the end of the frame, and the event queue waits for them
  (`HasPendingDeferredEvents`). Destroyed entities/behaviours are `QueueFree`d and filtered out of queries until freed.
- **Some rules read the local player** (`Players.Instance.Current`, 12 uses in `app/shared/game`): e.g. only the owner
  requeues a focus or requests execution, an entity is visible on placement only to its owner. These are
  perspective/intent decisions, not shared rules.
- **Movement animation gates only input** (`Entities.EntityMoving`), not rules: the position changes immediately.
- **Focus types are serialized** inside `AbilityExecutionRequestedEvent` by simple name (`BuildNode+Focus`).

## Target shape

```
data (blueprints, IDs) ◄── core (state + rules + domain events) ◄── game (views, input, transport, saves, UI)
```

Core types (names follow `Data X → core X → Godot XNode`; final names after the namespace step):

- **Root `GameState`** (name open, see questions): one per game and peer. Owns the players, `TurnFlow`, resources,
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
- **Local-player intents out of the rules**: what the local player is allowed to request (owner-only requeue, which
  focuses to send) moves into a client-side controller that issues game events; the core stays perspective-free
  except for explicit per-player queries (vision, "is ally").

Godot side: `EntityNode` & co. become views created by a view registry when the core raises `EntityCreated`, reading
core state and playing animations; `Entities`/`ClientMap` keep input, selection, overlays and placement preview;
`ClientGame` forwards game events to `GameState.Apply` and saves; UI reads core state.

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

Gate for every step: build, all tests, and `Invoke-SaveReplay.ps1 -CheckDeterminism -AllPerspectives` matching the
baselines. Where an exact reproduction would mean keeping an accidental order (a bug), the step updates the baselines
deliberately and explains each difference in its PR.

## Migration steps

Each step is a PR (or a short chain), behaviour-preserving unless stated.

0. **Namespaces** (already planned): one namespace per project, `Core`/`Data` aliases, rename the `Data` autoload and
   the research-definition `Research`. Prerequisite: the steps below add many same-name core types.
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
5. **Ability lifecycle and focuses.** Activation, reservation, execution, requeue and cancel to core, local-player
   intents to a client controller. Focus types move, so their serialized names change: add the old names to
   `GameEventTypeBinder.legacyNames` (old saves keep loading) and bump `Constants.GameVersion`. High risk.
6. **`GameState` and domain events.** Event application moves from `ClientGame` into the core root; `GameContext`
   moves to core; `EventBus` subscribers switch to domain events one by one, then `EventBus` is deleted;
   `HasPendingDeferredEvents` and the `Turns` adapter's deferral are removed. High risk (ordering).
7. **Headless runner.** Run `GameState` from a save or a scripted scenario without Godot: core-level save replay
   (fast, in `dotnet test`), scenario builders, then the random-player bot. Optional later: server-side simulation
   for validation.

Rough size: 10–15 PRs. Steps 3, 5 and 6 carry most of the risk; steps 1–2 are mostly mechanical.

## Alternatives considered

- **Option B — core rules over interfaces the nodes implement** (like `TurnFlow<TActor>` with `ITurnActor`). Less churn
  per step and useful as a bridge inside a step, but the state stays in nodes, so the game still cannot run without
  Godot and the goal (headless simulation) is not reached.
- **Big-bang rewrite of the simulation in core** next to the existing nodes, switching over at the end: avoids the
  mixed states but cannot be verified until the very end and blocks content work for its whole duration.

## Open questions

1. Name of the core root (`GameState`, `Match`, …): `Game` clashes with the existing `Game` node.
2. Is moving local-player intents (owner-only requeue, which focuses to send) into a client controller acceptable,
   i.e. the core never asks "who is the local player"?
3. Baselines: strict equality in every step, or allowed deliberate updates (with explanations) where the current order
   is accidental?
4. Step 5 changes focus type names: OK with the `GameVersion` bump (old saves still load via legacy names)?
5. Should the server simulate eventually (affects how much of `ServerGame` stays a relay)?
6. Timing relative to content work and the `camou-infiltration` branch (step 0 touches most files; steps 1–6 touch
   all rule code).
