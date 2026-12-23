# Gameplay systems (rules engine)

Content is defined as data (`data/Domain` types + `data/Collections` instances → `data.json`). At runtime each data
*type* has a core class (`core/`) of the same name, and a view node in `app/shared/game` where it shows. The
vocabulary below matches both sides.

## Entities

`data`: `Entity` → `Actor` (has stats, abilities, faction) → `Unit` / `Structure`; plus `Doodad` (scenery).
Runtime: `EntityNode` → `ActorNode` → `UnitNode` / `StructureNode`, and `DoodadNode` (`app/shared/game/entities`), each
adapting a core `Entity` → `Actor` → `Unit` / `Structure`, or `Doodad`, that owns the state (id, player, position, size, flags, stats, action
economy, rotation, footprint). Each entity has a core `Lifecycle` (`EntityLifecycle`: InPlacement → Candidate → Placed → Completed, placement validity, cost, destroy guard);
each structure a core `Footprint` (`StructureFootprint`: size, center point, walkable areas, rotation). Each actor has
children `Abilities` and `Behaviours` containers, `ActionEconomy` (pure class: move / melee / ranged / ability actions
per phase) and `StatBlock` (core `ActorStats`: core `CombatStat`s and `AttackStat`s with base values plus
temporary modifications, and the vitals rules — healing, shields-then-health damage, armour, attack bonus damage, vitals
while being built; the damage pipeline is core (`Actor`), notifications are `EntityRegistry` events, and `ActorNode` keeps the
health bars and views). Structures can be multi-tile and rotatable. The core `EntityRegistry` holds all entities;
`Entities` (client map) creates their views and handles selection; the player's commands go through
`Game.LocalPlayer`.

**Doodads** (core `Doodad`) are created by effects only (`CreateEntity`), complete at once, for the effect's player, on
the level of the tile they are created on (`Entity.IsOnHighGround`; the goo stays on low ground by its validator). A
doodad covers its level's tiles at its positions without occupying them (`Tile.GetDoodads`, apart from the occupants;
the pathfinding doesn't know it), so it blocks no moving, standing, placing or targeting, and no attack or ability can
target it but as the actor it stands for (`Tether`, below). When the high ground under it goes, it drops to the low
ground with the units there. Searches find doodads (their filters decide). It is seen like a unit: by its player always,
by others while one of its tiles is visible to them. `DoodadNode` draws it with its look, a patch on its tiles
(data-pipeline.md, "Visual data"); it is hovered and selected like other entities, after the actors over it
(architecture.md, "Client composition"), and selected it shows its description and behaviours. Doodads are named without
the actor they come from ("Wondrous Goo"). Of the data's fields these work:
- **Stacking** (`OnlyOneCanExist`, `AlliesCanStack`), checked on its level when one is created. Growing over another
  is fine.
- **Occupying space** (`OccupiesSpace`, `Entity.OccupiesSpace`): the doodad stands on its tile like a 1×1 unit, an
  occupant there (no ground cover) and a pathfinding entity of its player's team: allies pass, enemies don't, nobody
  stops there. So moving, placing, teleporting and `TargetIsUnoccupied` treat its tile as occupied.
- **Being dragged** by a `Tether` (see "Behaviours"): the only way a doodad moves. Any entity but a structure can be
  dragged (`Entity.MoveAlong`, shown by `IMapView.ShowDragged`): it spends nothing, an actor sees along its way, and
  it is reported only with the move of what drags it (`Unit.Dragging`), so being dragged is no move of its own for its
  passives or the metrics (defaults chosen for a tethered unit, e.g. Parasite's grasp, scenario F17; the user may decide
  otherwise with that design).
- **Size**, also changed by a buff's `SizeModification`: around its centre, cut at the map's edges.
- **Collision effect** (`OnCollisionEffect`, a search around the doodad; `CollisionFilters` decide whom it affects), run
  by the core `Collisions` as the search's flags say: `AppliedOnEnter` on those that came onto it (moved, dragged,
  teleported or placed there) or passed over it during a move (its tiles at the height of the step; nothing is removed
  when they leave, there is no `RemovedOnExit` for doodads), `AppliedOnLanding` on those the doodad landed or grew on
  (the goo has both; Pyre's flames only enter, so a flame appearing under a unit hurts it only at the start of its
  action; the user, 2026-12-22), `AppliedOnActionStart` on an actor starting an action on it (after the durations
  ending with that start, `AfterActionStarted`) and `AppliedOnEveryAction` on everyone there after each action. Other
  flags aren't implemented for doodads. A unit's move and the move of what it dragged (`Unit.Dragging`) are one move:
  each doodad runs its search once on all they brought onto or over it, so the hauler entering an ember through itself
  and its cart is hurt once by it; every doodad entered hurts on its own (crossing three flames: three times; the user,
  2026-12-23). A move is made in parts (`Movement.Apply`), each ending where the unit or what it drags enters a doodad
  acting on entering (`Collisions.ActingOnEntering`), whose collisions run before the next part: a unit a doodad
  destroys dies where it entered it and goes no further (its on-death effects there too; the user, 2026-12-23), and
  over the parts each doodad still acts once on each entity and each of its damage effects hurts each actor once, as in
  a move made at once (what is dragged collides by its whole footprint). What the move leaves behind (the
  flames, `Entity.LeftTile`) appears once the whole move is over, so it never acts on the move itself. The view shows
  the parts as one move, and a unit destroyed on it is seen reaching where it died before it goes. Unlike a passive's
  search it runs on every peer at once, without a game event. What it applied stays when the doodad goes.
- **Durations counted in actions** on a doodad count the actions of the closest actor in the chain that created it
  (`Entity.ActionsCountedFor`; the user, 2026-12-22): a flame the cargo created ends at the start of Pyre's next
  action.

## Abilities (`app/shared/game/abilities`)

Data type → core `Ability` (created by `Actor.PopulateAbilities`, which skips types that are not implemented yet — how
not-yet-implemented abilities are hidden) → runtime view node (a `switch` in `Abilities.OnAbilityAdded`):

| Data (`data/Domain/Abilities`) | Runtime | Notes |
|---|---|---|
| `Build` | core `Build` → `BuildNode` (view) | Planning; placement area, helpers, payment progress, candidate entities |
| `Instant` | core `Instant` → `InstantNode` (view) | Executes effects on self immediately (or at phase), validators re-checked at execution |
| `Passive` | core `Passive` → `PassiveNode` (view) | No button use; periodic `Search`, on-hit effects (requested before the attack itself: when they kill the target, the attack still uses the attacker's action), on-birth effects (an owner born before the research they need gets them when its player gains it: `ResearchState.ResearchGained`), on-build behaviour |
| `Research` | core `Research` → `ResearchNode` (view) | Selection of researchable items, progress per player |
| `Target` | core `Target` → `TargetNode` (view) | Target area/entity selection, then effects. Aimed at a tile when its first effect targets `Location.Point` (`Target.TargetsTiles`: the UI shows and focuses the highest tile at each position, `UseTarget` drops the entity), otherwise at an entity |
| `Toggle` | `ToggleNode` | **Node exists but is not wired** (skipped by `Actor.PopulateAbilities`) |
| `Produce` | — | **Not implemented** |

Core hierarchy (`core/Abilities`): `Ability` (cooldown as a core `EndsAt`, consumable/non-consumable cost split,
`Disabled`, owner, game services) → `ActiveAbility<TRequest, TFocus>` (activation: validate, cancel the same request,
reserve the action and consumable resources — "working on" —, queue a focus; refunds; hosts the
`ActiveAbilityLifecycle`, which runs the focus queue: execution requests, payment, requeue between phases, clean-up,
cancellation) → `Instant`, `Target`, `Research`, `Build` (`Toggle` is a stub); `Passive` has its own queue (activate,
request, execute). Requests are core types (`InstantRequest`, `TargetRequest`, ...); focuses are core data
(`TargetFocus`, ..., serialized in `AbilityExecutionRequestedEvent`), turned back into a request by
`ToActivationRequest(focus, forRequeue)`. A requeued build is validated again as help for an already placed entity; the
builder itself, still listed among the entity's helpers, doesn't count as helping (so a build that can't be helped,
like a core's, goes on alone until its entity is complete).
The UI uses abilities through `Game.LocalPlayer` (`UseInstant`, `UseTarget`, `HelpBuild`, `Research`,
`CancelActivations`, and building with a `PlacementPreview`: `BeginPlacement`, `MoveTo`/`Rotate`, `ConfirmPlacement`
activating the build and placing the candidate together, `CancelPlacement`). Views: `AbilityNode` (presentation,
cooldown view) → `ActiveAbilityNode<TRequest, TFocus>` (forwards cancellations and removed foci to the UI) → concrete
nodes (UI helpers: target positions, selection texts, arrows).

Lifecycle (see `docs/abilities.excalidraw` per type): **Activate** (`ValidateActivation` via `AbilityValidator.With([...])`
→ pre-process → reserve resources/action → create & record focus) → **Execution request** (the ability, attached to
the game, sends an `AbilityExecutionRequestedEvent` to all peers through `Game.EventRequested`) → **Pre-payment / Payment /
Post-payment** → **Execute focus** (run effects, start cooldown) → **Requeue** at phase/action boundaries or **Cancel**
(refund, remove focus, stop working on it). Execution completion is acknowledged by every client
(`AbilityExecutionCompletedEvent`) so the server can gate phase/action transitions.

Who pays: the activating player's peer pays the reservation when it activates; every other peer (and a loading game)
pays it when the execution arrives (`ActiveAbilityLifecycle.IsPaidByEveryPeer` from then on). A focus cancelled before
that, e.g. because its owner died earlier in the planned actions or when its planned action started (its execution is
then skipped everywhere), refunds what its activation paid, so no peer has paid it; a build's entity already placed
stays, unpaid.

The core `AbilityValidator` (`core/Abilities`) provides composable checks (`PlayerHasResearch`, `CorrectTurnPhase`,
`ActorHasEnoughAction`, `CooldownCompleted`, `HasEnoughConsumableResources`, `TargetWithinArea`,
`HelpApplicableAndAllowed<THelper>`); add new checks there when they only need core types. Checks that still need
entity nodes or effect chains are in the app's `AbilityValidatorNode` (`BuildableEntityCanBePlaced`,
`EffectsValidatorsPass`). `AbilityReservationResult` (what an activation reserved) is core too.

## Effects (core: `core/Effects`)

Effects are core classes named after their blueprints. `EffectChain` is an effect *chain* (history): an ability starts
a chain; effects/behaviours extend it (behaviours keep it as `History`). `EffectChain.CreateEffect` is a `switch`
mapping data type → core effect; the chain needs an `EffectContext` (`GameContext.Effects`: content, services, the
entity registry, the tile grid, the map size and an `IEffectHost`); the core `Game` owns it. Its operations (the
damage pipeline, heal, destroy, adding behaviours, reserving tiles and teleporting on the map) are done by the core
`EffectHost` on core entities and the `GameMap` (told to its `IMapView`); views follow
the core entities' events, and found targets map to nodes with `CoreViews.ToNode()`.

| Implemented | Not implemented yet (data exists) |
|---|---|
| `ApplyBehaviour`, `CreateEntity` (doodads only), `Damage`, `Destroy`, `Heal`, `ModifyPlayer`, `Search`, `Teleport` | `ExecuteAbility`, `Force`, `ModifyAbility`, `ModifyCounter`, `ModifyResearch`, `Reload`, `RemoveBehaviour` |

`CreateEntity` puts a doodad where its target is, on its level: by default on the initiator (`Self`, e.g. Pyre's cargo at
Pyre's birth), with `Point` on a chosen tile (the targeted abilities' doodads), with `Entity` on an entity it was given
(the Radar's dots on what its search found; the user, 2026-12-23). On an entity it is centred where a doodad of the
entity's size would be (`Doodad.AreaAround`), so a doodad of that size covers it (scenario I17). It gives the doodad its initial
behaviours, which continue the chain (a `Wait` with a next behaviour times what happens to it). Invalid where a doodad
is that doesn't share its tile, and for units and structures (not implemented). Its `BehaviourOwner` isn't used.

`Damage` is dealt by the chain's source; when that is no actor (a doodad), by the closest actor before it in the chain:
who made the doodad, also once they are gone.

`Teleport` moves the chain's initiator (a unit) to the target tile at once, spending no movement
(`GameMap.TeleportUnit`, shown by `IMapView.ShowTeleport`). With `WaitBefore` it first reserves the tile for the unit
(passable, hovering it hovers the unit) and gives the unit the wait; when the wait completes the reservation is
released and the unit teleports if the move still holds (the effect's validators pass again and the unit can stand
there), otherwise nothing happens; the wait ending any other way (e.g. with the unit) only releases the tile. Used
from a targeted ability it runs when the owner's action ends, so Camou's Infiltration holds its tile from the end of
Camou's action until the end of the action phase.

`Effect` base: `Location` targeting (`Self`, `Entity`, `Point`, `Inherited` (from previous effect), `Source`
(initiator of previous effect), `Origin` (initiator of first effect)) → `FilterEvaluator` with `GetFilters()` →
`Validate()` (blueprint `Validators` via `ValidationHandler`) → `Execute()`.

**The chain carries on through what it applies and creates** (the user, 2026-12-22): a behaviour keeps the chain that
applied it (`Behaviour.History`), a created doodad the chain that created it (`Doodad.CreatedBy`), and the effects they
initiate continue it. From their own point of view (`AppliedEffectChain`: `Behaviour.Applied`, a doodad's collisions)
the source is the initiator of the effect that applied or created them and the origin the chain's first initiator; the
chain's own view is that of its latest effect (its source: the initiator of the effect before). So the triggers
(`SourceIsDestroyed`, `OriginIsDestroyed`), conditions and amounts of a cargo's behaviours see Pyre, whose passive
created it, as source and origin; a flame the cargo created sees the cargo as its source and Pyre as its origin.

## Behaviours (`app/shared/game/behaviours`)

Status effects / traits attached to entities. The core creates them (`Behaviour.Create`, data type → core type); the
`Behaviours` container gives each the generic view `BehaviourNode`, or a subclass for view work of its own
(architecture.md, "Layering", view nodes):

| Implemented | Not implemented yet |
|---|---|
| `Ascendable`, `Buff`, `Buildable` (added separately), `ExtraAttack`, `HighGround`, `Income`, `InterceptDamage`, `Tether`, `Wait` | `Ammunition`, `Counter`, `MaskProvider`, `MovementBlock` |

`Tether` ties its owner to a source found from the chain that applied it when it starts (`Source`: `Origin`, or
`Source`/`Inherited` for who applied it), and ends when the source is destroyed. With `CalculatedForSourcePathfinding`
(false isn't implemented), the source's moves take the owner as their follower (`Movement.FollowerOf`; architecture.md,
"Movement and occupation", followers): the source is offered only the moves that leave it where it can be, and a
confirmed move drags it by the same follow on every peer (`GameMap.MoveUnit`, no game event of its own): a doodad or a
unit, never a structure (structures don't move: no follower is made of one). Its owner stands for its source (decision of 2026-12-22): with `ExtendsSelection`, an attack or
ability aimed at the owner is aimed at the source (`Entity.AimedAt`: judged as it by `CanBeTargetedBy` and
`AbilityValidator.EntityCanBeTargeted`, in range where the owner is, resolved against the source with its armour,
attributes, on-hit effects and preview; a target ability's effects get the source); with `SharedDamage`, damage done
to the owner is done to the source instead (`Entity.TakesDamageAs`: `Damage` effects, each actor once also when a
search found both; its fall, unless the source fell too). Other effects reaching the owner without aiming at it stay on
it. A tethered unit is dragged like a doodad (scenario F17, the drover's hitch); what Parasite's grasp needs beyond that
(damage shared between two healths, the possessed unit's own moves and actions) isn't implemented.

Damage pipeline: core `Actor.ReceiveAttack` → `GetAttackDamage` → `GetDamage` (resolve damage type → intercept with
the actor's `InterceptDamage` behaviours → resolve again → armour) → `AbsorbDamage` (shields, then health, destroy).
Decided rule: a special damage type (current/override/target melee or ranged) is sized with the raw attack damage
against the target's attributes (no interception, no armour); the resolved total then goes once through each
interceptor and armour, so a hit uses each interception at most once.

`BehaviourNode` base (view of the core `Behaviour`, which owns the duration, the stacking rules and the lifecycle:
created by `Behaviour.Create`, put on an entity by `Entity.ApplyBehaviour`, ended by `End`): duration
(`EndsAt` → core `EndsAt`, shown by `EndsAtNode`), stacking (`CanStack`, `CanResetDuration`, `Stack`),
`Alignment` (UI colour), `Triggers` (OR between triggers, AND between events inside) + `ConditionalEffects`,
`RemoveOnConditionsMet`. `Buff` adds initial/final modifications & effects. `Wait` completes when it ends because its
duration ran out (`Wait.End` with `EndsAt.HasCompleted`; ending otherwise, e.g. with its owner or removed, is not
completing): it raises `Completed` (what waits on it acts then) and applies its `NextBehaviour`. The type-specific rules of `Buff`,
`ExtraAttack`, `Income` and `InterceptDamage` live in their core counterparts (`core/Behaviours`, `Buff.Start`/`End`
apply flags, modifications and effects); the `Behaviours` container creates a view node per behaviour the core attaches,
and behaviours listen to the game themselves (`Behaviour.Listen`: duration, triggers, owner destruction) and do their game
work when they start (`Behaviour.StartInGame`: income registration, extra attacks, high ground added to the core
`GameMap`), undone when they leave the game (`Behaviour.LeaveGame`, when they end or are taken off). `BuildableNode` (an entity's `CreationProgress`) adapts the core
core `Buildable<BuildNode>` (`core/Behaviours`): total cost, paid non-consumable cost, helpers with their help
efficiencies (`CalculateEfficiencyFactor`: main builder at full efficiency, each further helper multiplies in its
efficiency, averaged), `Advance` (one progress step paid from the stockpile, returning the health/shields gained in
proportion to the paid cost), `GetRemainingProductionLength`, `CanAddNewHelper`, applied income; the node keeps the
placement validation, the description text and the `Updated`/`Completed` events.

## Logic: validators, conditions, triggers, filters (`app/shared/game/misc`)

- `Validator` = list of `Condition`s (**any** passes) + filters. Multiple validators on an item = **all** must pass.
- `Condition` subclasses in `data/Domain/Logic` (`EntityCondition`, `BehaviourCondition`, `ResearchCondition`,
  `ResourceCondition`, `TileCondition`, `MaskCondition`, `TargetedAbilityCondition`, `ResultValidator`) with
  `ConditionFlag`s. Runtime: core `ValidationHandler` (`core/Logic`, fluent: `Validate(...).With(targets).With(history,
  resultSearch).Handle()`, over core targets `ITarget` = core `Entity`/`Tile`). Not evaluated yet: `EntityCondition` (fails as
  an unknown condition, so e.g. the Ballista's "placed onto a Watchtower or Bastion" never passes) and `MaskCondition`
  (always passes).
- `Trigger` = `Event` (+ validators). Runtime: core `TriggerHandler`, which listens to the game's turn flow, destroyed
  entities, resources and its entity's moves once its behaviour listens (`TriggerHandler.Listen`). Events:
  `OriginIsDestroyed`, `EntityIsAttacked`, `EntityStartedAction`, `EntityStartedActionPhase`,
  `PlayerResourcesStockpileUpdated`, `EntityLeftTile` (each tile of its footprint the entity left on a move, its own
  or dragged, in order, once the move and its collisions are done: `Entity.LeftTile`; the behaviour's effects get that
  tile, so a `Point` effect lands there), ... (see `data/Domain/Logic/Event.cs`).
- Filters (`FilterGroup`, `SpecificEntity`, `SpecificFaction`, `SpecificFlag`, `SpecificCombatAttribute`) →
  core `FilterEvaluator` with `FilterContext` (initiator, player, chain as `IEffectHistory`). An entity standing for an
  actor (`Entity.AimedAt`, e.g. Pyre's cargo) is judged as that actor: a unit-only search finds the cargo (the user,
  2026-12-23: the cargo is treated as Pyre for all purposes).
- **When data uses a flag/event/condition not handled by the handlers, it silently does nothing** — check the handler
  `switch`es when implementing content.

## Other building blocks

- data `EndsAt` → core `EndsAt` (shown by `EndsAtNode`) — durations & cooldowns counting down at the start/end of
  planning phases, action phases or the owner's actions, until death, or instant (once attached to the game,
  `EndsAt.Attach`); `GetText()` for UI.
- data `Amount` → core `Amount` (adapted by `AmountNode`, which picks the actor for a location) — numeric values
  that can scale (multiplier of the inherited amount or of an actor's health/vitals/missing health/missing vitals).
- Stat minimums: a combat stat's maximum and current amount never go below its `MinAmount` (0 by default, 1 for
  vision), and an attack's maximum distance never below its minimum distance, however much is subtracted.
- Modifications (`StatModification`, `AttackModification`, ...) applied/restored on an actor's core `ActorStats` (a
  `SizeModification`: on a doodad) via the core `ModificationApplier`/`ModificationRestorer` (other modification types
  are not handled yet).
  `ClimbingModification` (up and down extra cost, null = not allowed) in a buff's initial modifications makes the unit
  climb straight up or down where no ascendable leads (`Unit.Climbing`: the cheapest cost per direction of its buffs);
  melee reaches where it could climb. Graphs and movement cost: architecture.md, "Movement and occupation".
- Resources (core, `core/Resources`): `ResourceLedger` (per-player stockpile, income providers, payments, per-phase
  income, income effects to trigger), `ResourceCalculator` (pure payment/income math), `IncomeProvider`. Consumable vs
  non-consumable (e.g. population) resources; payment can be spread over turns. The core `Game` starts each phase's
  income and executes the income effects. Access via `Context.Resources`.
- Research (core, `core/Researches`): `ResearchState` — per-player research acquired + research definitions, and
  `ResearchGained` when a player gains research (while an event applies, on every peer); access via
  `Context.Research`.
- Map/tiles: `ClientMap`, `Tiles` (`TileInstance` implements `ITargetable`), multi-level (high ground / ascendables),
  `pathfinding/` libraries, fog of war via shadowcasting.
- High ground and larger units: a larger unit may stand partly on an ascendable high ground (from either level) and
  then reaches entities on both; on a high ground without an ascendable it must stand fully on it. The pathfinding
  decides (architecture.md, "Movement and occupation", also for the open question of a larger unit's elevation).

## Known gaps and decided rules

Not implemented yet (content or rules to add when needed):
- **Collision effects** (`HighGround.OnCollisionEffects`, by default the shared high ground search) are never run, so
  units on high ground don't get the High Ground Buff (+1 ranged distance and vision); the doodads' `Collisions` could
  run them.
- **Doodads beyond the goo's and the cargo's needs**: being attacked, stats copied from their source (the Cannon),
  periodic effects (the Vessel), revealing tiles (the Radar), `CreateEntity` of units and structures, and
  `SizeModification` on units and structures (their size is a pathfinding matter).
- **Entity conditions** aren't evaluated (see "Logic" above).
- **A selection without any cost can't be built**: an entity without a cost has no build progress, and the build
  ability refuses it ("This entity cannot be built!"). No real selection is free; an entity with only a consumable
  cost completes at once.
- **A placed entity being built can't be cancelled** by its player (only a candidate, placed this planning phase,
  can); its builders can stop, and it stays on the map.
- **"Already working on this"** can't show for builders whose build takes their action: the action check runs first
  ("Ability action is not available.").
- **Starting entities that can't be placed** (e.g. a mine without a material tile nearby) are silently left out.

Decided (by the user):
- Starting entities grow around their start area and may reach past it.
- Two players' starting entities claiming the same tiles are both cancelled, like any conflicting candidates; real
  maps keep start areas apart.
- An actor working on an action-taking planning ability sits out that turn's action phase (as designed): that ability
  is its action of the turn (a **planned action**, `Ability.IsPlannedAction`). The action starts right before the
  actor's first such execution of the turn (after the planning phase ended, in the order the server relays them), so
  "at the start of its action" effects happen then (a muddied or contaminated builder is hurt when its build goes on);
  an actor that dies of that start doesn't execute the ability. All planned actions end together, before the action
  phase starts: durations counted in actions run out, passives triggering on actions trigger, doodads affect who stands
  on them, as after any action. So a debuff counted in actions doesn't get stuck on an actor that plans every turn.
- Wondrous Goo: a unit is contaminated while in goo (the goo lands or grows on it, it enters or passes over it, or it
  stands in it when an action ends) until the end of its next action, taking the damage at that action's start;
  walking out mid-action doesn't help that action. Every unit, own and allied included. Low ground only: a throw at a
  high ground tile is refused, units on high ground are never contaminated. No throw onto a doodad
  (`OnlyOneCanExist`), but growth may overlap; a unit in two goos is contaminated once (the debuff doesn't stack).
- Wall of Flames (Pyre, the user, 2026-12-22 and 2026-12-23): Pyre is born with its cargo on its tile, tethered on a
  leash of 1 (`Tether`): it drags the cargo a tile behind, may circle it, passes it but never stops on it, and is
  offered only moves that leave the cargo where it can stand (onto high ground too, also when cut off). The cargo
  stands for Pyre (attacks, abilities, damage, its fall) and goes with it. Each tile the cargo moves off gets a flame
  (`EntityLeftTile`): every unit, Pyre included, moving onto or over it or starting its action on it takes 5 melee
  damage from Pyre, Pyre once also through its cargo; a flame never hurts as it appears; flames go at the start of
  Pyre's next action or with Pyre.
- Melee needs a path to its target, also for a distance over 1 (through what its team can pass); only ranged attacks
  ignore paths. A unit on high ground without a path down can't melee the low ground next to it
  (architecture.md, "Movement and occupation").
- Line of sight (the `UseLineOfSight` option): mountains, missing tiles and high ground block the view of what
  stands on the ground; a unit standing on high ground (any, an enemy's too) sees over all high ground
  (`VisionSource.OnHighGround`, `TileGrid.AddVision`).
- Population is a balance, not a stock: the sum of its incomes every turn (shacks and the Citadel give, every
  Revelators unit takes 1); a deficit (more units than supported population) makes the units take double damage, from
  the next action phase's start for as long as it lasts (its behaviour goes once the stockpile is updated with
  enough population, e.g. at a planning phase's start), so also during planned actions.
- A player who loses loses all their entities, destroyed in the same order on every peer (by instance id).
- Once the game is over, its turns stop where the loss came: no action or phase starts after it (the peers ignore
  the server's turn events, e.g. the end of the action a key unit died in).
- Open: when a storage structure is destroyed in a running game, should the stockpile above the remaining storage be
  lost? (Today it stays.)

## Typical "add content" outcomes

1. New unit/structure/ability using only implemented types → **data-only change** (+ its visuals in
   `data/visual/`, images, regenerate).
2. Needs a new flag/condition/event/filter → data + handler `switch` case.
3. Needs a not-yet-implemented effect/behaviour/ability type → new runtime class + `switch` registration (+ UI if it
   has a button/selection) + possibly a new game event.
Use the `/add-content` skill for the checklist.
