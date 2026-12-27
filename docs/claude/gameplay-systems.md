# Gameplay systems (rules engine)

Content is defined as data (`data/Domain` types + `data/Collections` instances → `data.json`). At runtime each data
*type* has a core class (`core/`) of the same name, and a view node in `app/shared/game` where it shows. The
vocabulary below matches both sides; each type's own rules are in its class summary.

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
the level of the tile they are created on (the goo stays on low ground by its validator). Searches find them (their
filters decide); they are seen like units (by their player always, by others while one of their tiles is visible),
drop with the high ground under them, are hovered after the actors over them, drawn by their look (architecture.md,
"Client composition"), and named without the actor they come from ("Wondrous Goo"). No attack or ability targets one
but as the actor it stands for (`Tether`, below). Of the data's fields these work:
- **Stacking** (`OnlyOneCanExist`, `AlliesCanStack`), checked on its level when one is created; growing over another
  is fine.
- **Occupying space** (`OccupiesSpace`): an occupant of its tiles and a pathfinding entity like a unit (allies pass,
  enemies don't, nobody stops there). Otherwise it only covers its tiles (`Tile.GetDoodads`), blocking nothing.
- **Size**, also changed by a buff's `SizeModification`: around its centre, cut at the map's edges.
- **Moving:** only dragged by a tether. Any entity but a structure can be dragged (`Entity.MoveAlong`): it spends
  nothing, an actor sees along its way, and it is reported only with the move of what drags it (`Unit.Dragging`), so
  it is no move of its own for its passives or the metrics (defaults for a tethered unit, scenario F17).
- **Collision effect** (`OnCollisionEffect`, a search; `CollisionFilters` decide whom it affects), run by the core
  `Collisions` (its summary) by the search's flags: `AppliedOnEnter` (came onto it, or passed over it on a move),
  `AppliedOnLanding` (it was created or grew on them), `AppliedOnActionStart`, `AppliedOnEveryAction`; other flags
  aren't implemented for doodads, and leaving does nothing. A unit's move and what it drags are one move, made in parts
  that stop where a doodad acting on entering is entered: each doodad acts once per entity on a move (an actor once,
  also through what shares its damage), every doodad entered acts on its own, a unit a doodad destroys dies where it
  entered it, and what the move leaves behind (`Entity.LeftTile`) appears after the whole move (decided). It runs on
  every peer at once, without a game event; what it applied stays when the doodad goes.
- **Durations counted in actions** on a doodad count those of the closest actor in the chain that created it
  (`Entity.ActionsCountedFor`, decided).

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
| `Toggle` | core `Toggle` → `ToggleNode` (view) | Two modes, off at first; a use switches it the other way (its cost and cooldown for switching on only), as the owner's action, executed like an instant: the switch's effects, then the mode (in the snapshot, replayed from saves). Silenced, a switched-on toggle stays on. Replaced (`ModifyAbility`), the new one starts off. The panel shows the mode and the next switch's description |
| `Produce` | — | **Not implemented** |

Core hierarchy (`core/Abilities`): `Ability` (cooldown as a core `EndsAt`, consumable/non-consumable cost split,
`Disabled`, owner, game services) → `ActiveAbility<TRequest, TFocus>` (activation: validate, cancel the same request,
reserve the action and consumable resources — "working on" —, queue a focus; refunds; hosts the
`ActiveAbilityLifecycle`, which runs the focus queue: execution requests, payment, requeue between phases, clean-up,
cancellation) → `Instant`, `Target`, `Research`, `Build`, `Toggle`; `Passive` has its own queue (activate,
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
stays, unpaid. A focus every peer has paid is never refunded: cleaned up when the action phase ends, or its ability
disabled after it executed (silenced, or by its own effect, as the Shack's exchanges disable the Shack's planning
abilities), its cost is spent (scenarios D10). Disabling an ability cancels only the focuses still to execute (and a
looping ability's, ending its loop): an executed one stays queued until its phase's clean-up
(`ActiveAbilityLifecycle.HasExecuted`), so its owner keeps working on it and an action spent in the planning phase
isn't given back for the action phase (scenario H31).

The core `AbilityValidator` (`core/Abilities`) provides composable checks (`PlayerHasResearch`, `CorrectTurnPhase`,
`ActorHasEnoughAction`, `CooldownCompleted`, `HasEnoughConsumableResources`, `TargetWithinArea`,
`HelpApplicableAndAllowed<THelper>`, `BuildableEntityCanBePlaced`, `EffectsFindTargets`, `EffectsValidatorsPass`); add
new checks there. `AbilityReservationResult` (what an activation reserved) is core too.

**An aim an ability would do nothing to is refused** (decided): a targeted ability aimed at an entity none of its
effects finds a target for (each effect's filters rejecting it, and none acting on another target, e.g. its owner) is
refused with the reason, as it is activated and again as it executes (`AbilityValidator.EffectsFindTargets`), so its
owner keeps its action; "none of its effects", not its first, as the Engineer's Repair has one effect per kind of
target. An ability aimed at a tile isn't checked so.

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
| `ApplyBehaviour`, `CreateEntity` (doodads and units), `Damage`, `Destroy`, `Force`, `Heal`, `ModifyAbility`, `ModifyPlayer`, `Reload`, `RemoveBehaviour` (a removal by default, `TreatAsDeath` as its end; not `BehaviourOwner`, refused by a content check), `Search`, `Teleport` | `ExecuteAbility`, `ModifyCounter`, `ModifyResearch` |

`CreateEntity` (its summary) puts a doodad where its target is, on its level: by default on the initiator (`Self`), on a
chosen tile (`Point`) or on an entity it was given (`Entity`), centred on it (decided). A unit gets the target tile as
its primary tile, on its level, only where a unit of its size and player could stand, climbing as the effect's initial
behaviours make it climb (`GameMap.CanStandOn` for a unit not on the map yet); it is placed and born at once (no cost,
help or progress, unlike a build), its creation token after every placed entity's (initiative ties then go by instance
id), and created during an action phase it acts from the next one (decided). It needs no path from its creator (a leap,
high ground included), and the aimed tile isn't held while a planned creation waits: taken by then (a placement
confirmed at the planning phase's end, an earlier creation), nothing is created and no cooldown starts, as for any
execution whose effects no longer validate (decided). What it creates keeps the creating chain (`Entity.CreatedBy`,
decided: a build passes none, and it handles help, cost and progress), and its initial behaviours continue it (a `Wait`
with a next behaviour times what happens to it); the unit's own abilities start chains of their own. A unit dying leaves
its tiles before its behaviours end, so one lasting until death can create another where it died (the Surfer's Dismount;
nothing where its tile is taken, e.g. by a Parasite freed onto it). A creation that can't happen as it executes tells
its player why (decided): an effect type says what its refusal tells (`Effect.RefusalToTell`, a creation's when it
creates a unit: a doodad left out, as a flame where one burns, is no news), the code executing effects tells it
(`EffectChain.TellRefusal`, `EffectContext.RefusalTold`, on every peer alike, no game event) and the client shows its
own player's as a validation error. A replacing creation (`CreateEntity.Replaces`, e.g. the Horrior's Mount) puts a unit
in the place of the entity it is created on: it may stand there as if that entity weren't (the pathfinding's ignored
entities), which leaves without its on-death behaviours as the unit appears, fresh (it keeps nothing of it, decided);
everyone is told (`EntityRegistry.EntityReplaced`: the client keeps the selection on the new unit, the event log writes
one entry); where it can't stand, nothing happens (the player is told). What it doesn't create yet: "Known gaps".

`ModifyAbility` (its summary; `Actor.ReplaceAbility`) turns an ability into another, in its place (the same button),
with what is left of its cooldown (at most the new one's own: a modification neither resets nor starts one); what the
old one did stays, and there is no undo. Its executions that arrived finish first as its own (decided: a planned
activation runs as planned), so the replacement waits while it holds such focuses and happens right after the phase or
action end that leaves it none. It is decided on what every peer knows: an activation its player's peer hasn't sent yet
is cancelled and refunded (research completes when the planning phase ends, after its player's activations were sent, so
content doesn't meet it). A passive taken off takes back what its periodic search applied; a new one is born with its
owner. A high ground's collision searches (`HighGround.OnCollisionSearchEffects`, by default the shared search giving
the High Ground Buff; searches only, a content check refusing other effects: a search says who is on the high ground
and when what it applies comes and goes) run for the units on it, however they got there or left, of every player, a
larger unit by its own level (decided): looked at once every applied event is over (`HighGroundCollisions`), never in a
dry run; leaving takes back
what that high ground's chain applied, and the other high grounds a unit still stands on apply theirs again, so two
give one non-stacking buff (scenarios F30). A periodic search acting on entering or leaving (an aura) acts on a move as
it happens (`Auras`, decided): on every peer while the move applies, without a game event, after each part of the
move and before the doodads entered act, so a unit stepping out of an aura onto Pyre's flames is burnt without it.
It judges every entity the move carried along (`Unit.Dragging`: a body's other member, a hitched unit) as well as
the mover, and its whole area when its owner moved (scenarios I21 to I23).

`Damage` is dealt by the chain's source; when that is no actor (a doodad), by the closest actor before it in the chain:
who made the doodad, also once they are gone.

`Teleport` (its summary) moves the chain's unit to the target tile at once, spending no movement, optionally after a
wait that holds the tile (from a targeted ability it runs when the owner's action ends: Camou's Infiltration holds its
tile until the end of the action phase).

`Force` (its summary) pushes away from where it comes from, as a move spending nothing (`Movement.Push`; each step is
the pathfinding's, `GetPushPath`: architecture.md, "Movement and occupation"); what stopped it gets the collision
effects. A `Line` searched at a tile is laid from its initiator along the side facing the tile
(`Search.IsLaidFromInitiator`), and `SideLines` is the four lines out of an entity's sides: both follow the user's
size.

**Damage preview of an aimed ability** (`Target.PreviewDamage`, decided): its effect chains run as a dry run
(`DryRun`, `EffectChain.DryRun`) on the same targets in the same order as the execution, changing nothing: damage is
simulated through the damage pipeline (interceptions used in turn and given back after), pushes are planned with what the
run moved so far, the doodads a push enters run their collision searches, and other effect types do nothing (each type
says whether it acts in a dry run: `Effect.ActsInDryRun`). So the
preview is the execution's own code; the client shows it over each actor while aiming (`EntityOverlay`), and the bots
check it against every executed target ability during which nothing dies (`CommandContracts`). Known limitation
(decided, accepted for the prototype): the preview may be wrong where something it doesn't simulate changes the
outcome (a buff applied before a hit; what a death during it sets off: an explosion, a population deficit ending, an
aura leaving). Players are told previews may be off; don't chase it.

**An attack's preview** (`Actor.PreviewAttack`): each actor it would hurt, with the attack's damage, the attacker's
on-hit damage and what the target's reactions to the attack would deal (its being-attacked triggers that would fire for
that attacker, their conditional effects as a dry run, e.g. a mark consumed: `Entity.SimulateAttackedDamage`). The
attacker's on-hit passives count only through their own damage effects (`Passive.GetValidOnHitDamageEffects`), not
through a longer chain (a search): a gap until content needs it.

`Effect` base: `Location` targeting (`Self`, `Entity`, `Point`, `Inherited` (from previous effect), `Source`
(initiator of previous effect), `Origin` (initiator of first effect)) → `FilterEvaluator` with `GetFilters()` →
`Validate()` (blueprint `Validators` via `ValidationHandler`) → `Execute()`.

**The chain carries on through what it applies and creates** (decided): a behaviour keeps the chain that applied it
(`Behaviour.History`), a created entity the chain that created it (`Entity.CreatedBy`), and what they initiate
continues it. Seen from them (`AppliedEffectChain`), the source is who applied or created them and the origin the
chain's first initiator (a flame Pyre's cargo created: the cargo, then Pyre); the chain's own view is its latest
effect's.

## Behaviours (`app/shared/game/behaviours`)

Status effects / traits attached to entities. The core creates them (`Behaviour.Create`, data type → core type); the
`Behaviours` container gives each the generic view `BehaviourNode`, or a subclass for view work of its own
(architecture.md, "Layering", view nodes):

| Implemented | Not implemented yet |
|---|---|
| `Ammunition`, `Ascendable`, `Buff`, `Buildable` (added separately), `ExtraAttack`, `HighGround`, `Income`, `InterceptDamage`, `Tether`, `Wait` | `Counter`, `MaskProvider`, `MovementBlock` |

`Ammunition` (its summary): the attack types its actor has too little for leave no attack action of them
(`ActionEconomy.AttackTypesOutOfAmmunition`: the overlay, the available actions, the bots and the refusal "Out of
ammunition." follow); each attack of its types uses it and runs its on-hit effects on the target after the attack's own
hit (left out when `ApplyOriginalAttackToTarget` is off), then the target's being-attacked reactions follow. Decided:
the attack and what its ammunition sets off are one area hit (`EffectChain.ReachedByAttack`: an area's damage counts
the actors the attack's hit reached), so each actor is hurt once whatever its size or tethers, while a single hit among
the effects still adds to the target. Its count (`Behaviour.Count`: stacks, or what an ammunition holds) shows in its
box (`AmmunitionNode`) and the snapshot; the attack preview adds its effects' dry run.

`Tether` (its summary): its source comes from the chain that applied it, and it ends with its source. Calculated for
the source's pathfinding (false isn't implemented), its owner is the source's follower (architecture.md, "Movement and
occupation"): the source is offered only moves leaving it where it may end, and drags it (never a structure). Its owner
stands for its source (decided): with `ExtendsSelection` what is aimed at it is aimed at the source (`Entity.AimedAt`:
targeting, range where the owner is, the source's armour, attributes, on-hit effects and preview, a target ability's
effects); with `SharedDamage` a hit on either hurts the other too (`DamageSharing`, `Entity.HitReaches`: the one hit
first, each as if hit itself, along a chain each actor once; attacks, damage effects, falls and the previews), an
area's hit (`Damage.AreaOfEffect`, a fall) and lingering effect (`ApplyBehaviour.AreaOfEffect`) shared as
`SharesAreaOfEffect` says, a hit dealt by what such an effect left never shared; other effects reaching it stay on it.
On a leash of 0 between two entities that occupy space, the two stand as one body (architecture.md, "Movement and
occupation"); starting out of its leash, the one its `Joining` names comes within it at once, and it doesn't take hold
of an entity following another source, from one held in a body, or where the one coming can't stand (the whole
application refused). `RealContentTests` checks that a tether's choices are ones it acts on (`Joining` only when
calculated for the source's pathfinding, a way of sharing area damage only with `SharedDamage`).

Entity flags with rules (their meaning in `EntityModificationFlag`'s summaries): `AbilitiesDisabled`,
`PlanningAbilitiesDisabled`, `ActionAbilitiesDisabled` and `MustExecuteAttack` (which abilities, one rule:
`Actor.Disables`), `CannotAttack` and `MovementDisabled` (the action economy), `CanAttackAnyTeam`
(`Combat.ValidateAttack`), `CannotBeHealed`, `MovesThroughEnemyUnits`, `BlocksEveryone`, `BlocksNobody`, and
`FullyDisabled` (`Actor.FullyDisabled`: the first, the attack and move ones, and its actor sits out the action phase:
skipped in the initiative order, its action ended at once when disabled after it was rolled). A disabled passive
executes nothing, also what it requested before (`Passive.Execute`).
`MustExecuteAttack` also makes its actor attack a unit while it has a legal attack (`LocalPlayer.LegalAttacks`: in the
reach of its melee or ranged attack, seen, any team its rules allow), its action skipped when it has neither a legal
attack nor a move (architecture.md, "Turn and phase flow"). A buff takes its flags and its initial modifications back
however it stops, removed by its trigger too (`Behaviour.Withdraw`); a `StatCopyModification` is resolved when its buff
starts (`ModificationApplier.Resolve`) and given back as applied.

Damage pipeline: core `Actor.ReceiveAttack` → `GetAttackDamage` → `GetDamage` (resolve damage type → intercept with
the actor's `InterceptDamage` behaviours → resolve again → armour) → `AbsorbDamage` (shields, then health, destroy).
Decided rule: a special damage type (current/override/target melee or ranged) is sized with the raw attack damage
against the target's attributes (no interception, no armour); the resolved total then goes once through each
interceptor and armour, so a hit uses each interception at most once.

The core `Behaviour` owns its duration (`EndsAt`, shown by `EndsAtNode`), stacking (`CanStack`, `CanResetDuration`,
`Stack`), `Triggers` (OR between triggers, AND between events inside) with `ConditionalEffects` and
`RemoveOnConditionsMet`, and its lifecycle: created by `Behaviour.Create`, put on an entity by `Entity.ApplyBehaviour`,
listening to the game itself (`Behaviour.Listen`), doing its game work when it starts (`StartInGame`: income, extra
attacks, high ground) and undoing it when it leaves the game (`LeaveGame`), ended by `End`. `Buff` adds initial and
final modifications and effects (a buff that is ending doesn't count as there for one of its kind added meanwhile, so
its final effects can apply it again: a buff renewing itself, `Behaviour.IsEnding`); taken off without its ending
(`Behaviour.TakeOff`: its trigger, `RemoveBehaviour`) it gives back what it changed. A destruction blocking on-death
behaviours (`Destroy.BlocksBehaviours`) blocks a buff lasting until death too: it ends with the death, not as a
completed duration. `Wait` completes only when its
duration runs out (raising `Completed`, then applying its `NextBehaviour`). Views: `BehaviourNode` (`Alignment` colours
it), `BuildableNode` (an entity's `CreationProgress`, over the core `Buildable<BuildNode>`: costs, helpers and their
efficiencies, progress steps).

## Logic: validators, conditions, triggers, filters (`app/shared/game/misc`)

- `Validator` = list of `Condition`s (**any** passes) + filters, which narrow the targets its conditions look at (judged
  from the initiator and player it was given: for a trigger, its behaviour's owner and that owner's player); a validator
  whose filters accept none fails. Multiple validators on an item = **all** must pass. A `ResultValidator`'s conditions
  look at what its search finds; in a trigger the search runs from the behaviour's owner (its `Self`), its `Source`
  whoever applied the behaviour (`EffectChain.SearchResult`). A trigger's validators look at the owner's tiles as they
  are at each validation, wherever it stands then.
- `Condition` subclasses in `data/Domain/Logic` (`EntityCondition`, `BehaviourCondition`, `ResearchCondition`,
  `ResourceCondition`, `TileCondition`, `MaskCondition`, `TargetedAbilityCondition`, `ResultValidator`) with
  `ConditionFlag`s. Runtime: core `ValidationHandler` (`core/Logic`, fluent: `Validate(...).With(targets).With(history,
  resultSearch).Handle()`, over core targets `ITarget` = core `Entity`/`Tile`). Not evaluated yet: `EntityCondition` (fails as
  an unknown condition, so e.g. the Ballista's "placed onto a Watchtower or Bastion" never passes) and `MaskCondition`
  (always passes).
- `Trigger` = `Event` (+ validators). Runtime: core `TriggerHandler`, which listens to the game's turn flow, destroyed
  entities, resources and its entity's moves once its behaviour listens (`TriggerHandler.Listen`). Events:
  `OriginIsDestroyed`, `OriginIsInterrupted` (an ability of the chain's origin disabled by a change of its flags:
  silenced, stunned, its phase's abilities disabled; `Actor.Interrupted`; not damage, and not its destruction, which is
  `OriginIsDestroyed`, so content stopped by both names both, as the Slave's Repair does), `EntityIsAttacked` (an attack
  aimed at the entity, once its hit landed, unless it destroyed it: `Entity.Attacked`; its validators look at the
  attacker; decided: a hit shared through another entity, an area's or an ability's damage is no attack on it),
  `GameEventApplied` (once every applied event is over, as the high ground is looked at, by `GameEventTriggers`: fires
  when its validators pass, once each time they come to pass; e.g. Leadership's buff, lost when its result validator's
  search, a circle of radius 1 around the led unit on both levels filtered to its `Source`, no longer finds an actor,
  however they came apart, the Hawk's death included; adjacent is corners included, on both levels, decided),
  `EntityStartedAction`, `EntityStartedActionPhase`,
  `PlayerResourcesStockpileUpdated`, `EntityLeftTile` (each tile of its footprint the entity left on a move, its own
  or dragged, in order, once the move and its collisions are done: `Entity.LeftTile`; the behaviour's effects get that
  tile, so a `Point` effect lands there), `EntityBehaviourEnded` (any behaviour of the entity ended or was taken off,
  once it has left: `Entity.BehaviourEnded`, so a `BehaviourCondition` no longer finds it), ... (see
  `data/Domain/Logic/Event.cs`).
- Filters (`FilterGroup`, `SpecificEntity`, `SpecificFaction`, `SpecificFlag`, `SpecificCombatAttribute`) →
  core `FilterEvaluator` with `FilterContext` (initiator, player, chain as `IEffectHistory`). An entity standing for an
  actor (`Entity.AimedAt`) is judged as that actor (decided: Pyre's cargo is Pyre for all purposes).
- **When data uses a flag/event/condition not handled by the handlers, it silently does nothing** — check the handler
  `switch`es when implementing content.

## Other building blocks

- data `EndsAt` → core `EndsAt` (shown by `EndsAtNode`) — durations & cooldowns counting down at the start/end of
  planning phases, action phases or the owner's actions, until death, or instant (once attached to the game,
  `EndsAt.Attach`); `GetText()` for UI.
- Shapes (`ShapeExtensions`): a circle around an entity's footprint is "bubbly" (radius 1 has the corners: adjacent
  always includes them, decided); custom areas are offsets from the entity's first tile written for its default
  rotation, and turn with it about its footprint (a tile (x, y) of a W×H footprint goes to (H − 1 − y, x) a quarter
  turn), so they keep their place around a rotated structure of any size (the Barricade's shield and spikes ends).
- data `Amount` → core `Amount` (adapted by `AmountNode`, which picks the actor for a location) — numeric values
  that can scale (multiplier of the inherited amount or of an actor's health/vitals/missing health/missing vitals).
- Stat minimums: a combat stat's maximum and current amount never go below its `MinAmount` (0 by default, 1 for
  vision), and an attack's maximum distance never below its minimum distance, however much is subtracted. Vision has
  no current amount (every actor's, the test content's too): its maximum is how far the actor sees, so a change of its
  maximum (the High Ground Buff's, Tactical Goggles') is seen from the next time vision is seen anew.
- Modifications (`StatModification`, `AttackModification`, ...) applied/restored on an actor's core `ActorStats` (a
  `SizeModification`: on a doodad) via the core `ModificationApplier`/`ModificationRestorer` (other modification types
  are not handled yet).
  `ClimbingModification` (up and down extra cost, null = not allowed) in a buff's initial modifications makes the unit
  climb straight up or down where no ascendable leads (`Unit.Climbing`: the cheapest cost per direction of its buffs);
  melee reaches where it could climb. Graphs and movement cost: architecture.md, "Movement and occupation".
  An `AttackModification`'s flags (`AttackModificationFlag`) stay with its attack while the modification lasts, for good
  when applied to the base value (`AttackStat`): `IgnoreArmour` makes the attack's own hit and its preview ignore the
  target's armour against it, not the damage of what the attack sets off (each damage effect's `IgnoresArmour`), as
  the Mortar's Piercing Blast: the shell's target loses its ranged armour, the splash doesn't.
- Resources (core, `core/Resources`): `ResourceLedger` (per-player stockpile, income providers, payments, per-phase
  income, income effects to trigger), `ResourceCalculator` (pure payment/income math), `IncomeProvider`. Consumable vs
  non-consumable (e.g. population) resources; payment can be spread over turns. The core `Game` starts each phase's
  income and executes the income effects. Access via `Context.Resources`. An `Income` with `Payouts` ends once the
  ledger has paid it that many times (`IResourceService.IncomePaidOut`; a planning phase it waits for storage doesn't
  count), e.g. the Shack's exchanges' outputs, given once (scenarios D10). A behaviour waiting for others to be gone
  (`EntityBehaviourEnded` and `DoesNotExist` conditions, one validator each, all must pass) names every behaviour
  applied with it, which a content check makes sure of.
- Research (core, `core/Researches`): `ResearchState` — per-player research acquired + research definitions, and
  `ResearchGained` when a player gains research (while an event applies, on every peer); access via
  `Context.Research`. Whether research is played is a session option (`IGameOptions.ResearchEnabled`, the starting
  player's "Research enabled" setting, off by default): without it nothing is locked by research, neither abilities
  (`Ability.MissingResearch`) nor selection items (`MissingResearchFor`), so a research-gated passive gives its
  on-birth effects at birth.
- Map/tiles: `ClientMap`, `Tiles` (`TileInstance` implements `ITargetable`), multi-level (high ground / ascendables),
  `pathfinding/` libraries, fog of war via shadowcasting.
- High ground and larger units: a larger unit may stand partly on an ascendable high ground (from either level) and
  then reaches entities on both; on a high ground without an ascendable it must stand fully on it. The pathfinding
  decides (architecture.md, "Movement and occupation", also for the open question of a larger unit's elevation).

## Known gaps and decided rules

Not implemented yet (content or rules to add when needed):
- **Doodads beyond the goo's and the cargo's needs**: being attacked, stats copied from their source (the Cannon),
  periodic effects (the Vessel), revealing tiles (the Radar), and
  `SizeModification` on units and structures (their size is a pathfinding matter).
- **Duration modifications** (`DurationModification`) aren't applied (`ModificationApplier`): the Engineer's Repair
  taking a turn off a mounting Horrior's wait (its mounting buff ends with the wait, so it would shorten too).
- **Entity conditions** aren't evaluated (see "Logic" above).
- **A being-attacked trigger's effects** start from the attacked entity: none can be aimed at the attacker yet (no
  content needs it).
- **Behaviours of one owner each** (`Behaviour.OwnerAllowed`, set by the UEE's Ballista aim and Vessel absorbent field)
  aren't kept apart by owner, and a removal of one owner's behaviour (`RemoveBehaviour.BehaviourOwner`) isn't
  implemented (a content check refuses it).
- **A selection without any cost can't be built**: an entity without a cost has no build progress, and the build
  ability refuses it ("This entity cannot be built!"). No real selection is free; an entity with only a consumable
  cost completes at once.
- **A placed entity being built can't be cancelled** by its player (only a candidate, placed this planning phase,
  can); its builders can stop, and it stays on the map.
- **"Already working on this"** can't show for builders whose build takes their action: the action check runs first
  ("Ability action is not available.").
- **Starting entities that can't be placed** (e.g. a mine without a material tile nearby) are silently left out.
- **A search located at a point** looks around the first of the tiles it is given only, a 1×1 assumption when a
  trigger's search is centred on its owner's tiles; such searches are centred on `Self` (the owner's whole footprint),
  as Leadership's is.
- **Creating beyond the Mummy's needs**: structures (also a structure replacing another, the UEE's core upgrades,
  which could then replace as units do), `CreateEntity.BehaviourOwner`;
  while aiming a creating ability, showing only the tiles the unit could appear on; holding a waiting creation's tile
  (a reservation), if losing it to a placement feels wrong in play.
- **Tethers and shared damage beyond the grasp's needs**: letting go (the data has no way to), a body dragging more
  than one follower or a follower's own follower, an entity with two sources, a stat copy following its source's later
  changes; an area's lingering effect shared with the one it missed skips the effect's filters and validators (its
  behaviours' stacking decides); the area mark isn't carried into the actor's own pipeline (`ReceiveAttack`,
  `ReceiveDamage`; the Vessel's Absorbent Field would read the mark, sharing `Always`).
- **An action-phase ability executes as its action ends**, after durations counted that end, so a behaviour it applies
  "until the end of this action" lasts to the end of its owner's next action (the Mortar's Reload applies its reload at
  once for that reason).
- **`FilterFlag.Self`'s summary says the other flags never include the initiator, but `Player` does**
  (`FilterEvaluator`): searches that must spare their initiator exclude `Self` (the Mortar's shell does).
- **A skip for every actor with nothing to do**: decided as `MustExecuteAttack`'s alone (its decision area is small);
  for any unit it needs a check intelligent enough to judge whether a move or an ability is worth something to its
  player.
- **Pushes beyond Unleash the Rage's needs**: pushing structures and doodads that don't stand for a unit, a preview of
  where pushed units go, previewing more than damage (heals, buffs).
- **Unleash the Rage's damage can differ from its preview** (a bot game, a known issue in `BotGames.KnownIssues`:
  `$env:LOWAGE_BOT_SEEDS="380454677:269732752"` replays it, the preview saying 29 to a unit that lost 11): not looked
  into yet.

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
- Wall of Flames (Pyre): the cargo, on a leash of 1, stands for Pyre for all purposes and goes with it; Pyre may
  circle it, passes it but never stops on it. A flame hurts whoever moves onto or over it or starts an action on it
  (Pyre too, once per flame also through its cargo), never as it appears, and goes at the start of Pyre's next action
  or with Pyre. The tether is drawn as a line between them (the cargo's hook to Pyre's hand).
- Pushes (`Force`, e.g. Big Bad Bull's Unleash the Rage): a pushed unit takes only steps it could take and stand at
  the end of: units of any team, structures, terrain, the map's edge, reservations, a ledge it can't climb down (no
  falling) and its leash stop it, and it gets the collision effects, its blocker nothing. What stands for a unit (Pyre's
  cargo) is pushed like one; each damage effect hurts each actor once within one search, collision damage included. A
  push spends nothing, has no passage, drags what is tethered and enters doodads like a move; damage comes first, and
  a unit it destroys isn't pushed. Unleash the Rage hits every unit next to the aimed side of the Bull, of any player,
  on low ground.
- Spawn Roach (the Mummy): a planned action, so the Mummy sits out the action phase it spawns in, and the Roach acts in
  it by its initiative. A spawn planned in the planning phase Humanflesh Rations completes in still happens as the plain
  one; the farther spawn (Leap of Hunger) takes its place when that action phase ends.
- Degrading Carapace (the Roach): at the end of each of its own actions it loses 1 health more than at the previous one
  (1, 2, 3…; pure damage, so armour doesn't reduce it, an interception does: a population deficit doubles it), so a
  Roach of 5 health dies at the end of its third action. A behaviour whose start destroys its owner ends there
  (`Entity.ApplyBehaviour`).
- Paralysing Grasp (the Parasite): its melee touch (1 damage: an attack never deals less than 1 after armour, so the
  data says what happens) seizes the enemy unit it is aimed at, Pyre through its cargo too. The Parasite comes onto the
  seized unit's tile closest to where it stood, spending nothing, the two then one body (architecture.md, "Movement and
  occupation") that no unit passes or stops on (`BlocksEveryone` on both buffs, so a larger host's other tiles too);
  what the host drags follows the pair. Never three on one tile: the grasp's data refuses a target that is possessed
  or possessing and a possessed Parasite's touch, and a tether never takes hold of an entity following another source
  (two sources would pull it apart). Damage: the one hit is hurt first, then the other, each as if hit itself (its
  armour, attributes, interceptions, shields), both decided when the hit lands, so the first one's death doesn't spare
  the second (when both die, in that order); other on-hit effects stay on the one hit. An area reaching both hurts each
  once, one reaching only one (by its filters, or by its shape: a larger host's tiles without the Parasite's) hurts the
  other through it (`WhenMissed`, as Pyre's cargo's). An area's lingering effect (the goo, the disease) is shared when
  the area applies it, and the damage it deals later is each one's own: shared when it hurts, whom the area reached
  would no longer be known, so one stay in the goo would hurt twice. Whether a hit is an area's is marked in the data,
  not deduced: a debuff's later damage can't be told from a single hit's by its chain, and a damage type of its own
  would change armour and interceptions. On its turn the Parasite only moves the pair, with the host's maximum movement
  as copied when the grasp took hold. The host keeps its passives (so not `AbilitiesDisabled`), uses no planning-phase
  ability, and in its action must attack a unit of any team in its melee or ranged reach (never the Parasite on it),
  its action skipped when it has none. "Enemy to all players" means only these rules: otherwise each stays its own
  player's (filters, auras, vision, panels). Neither lets go until the other dies; the survivor is then free where it
  stands, its own look back.
- An ability that takes the ability action (e.g. Corrosive Spit) counts as a ranged attack for the action economy (no
  other attack in that action, none after moving more than a tile, no move after it), but isn't an attack for what
  reacts to attacks (on-hit passives, being-attacked triggers), and gets no high ground bonus distance.
- Passing units (any unit with `MovesThroughEnemyUnits`, e.g. Pyre once its player has Questionable Cargo): it passes
  every unit of every team, occupying doodads unless they stand for a structure and reservations held for a unit (also
  blocking ones), never stopping on any of them; structures and closing gates judge it by its team. Passing costs only
  the terrain's movement, its melee reaches past units, and what it drags lands only where it can stand (so not right
  past a line of units it went through). How it is searched: architecture.md, "Movement and occupation".
- Melee needs a path to its target, also for a distance over 1 (through what it can pass); only ranged attacks
  ignore paths. A unit on high ground without a path down can't melee the low ground next to it
  (architecture.md, "Movement and occupation").
- Line of sight (the `UseLineOfSight` option): mountains, missing tiles and high ground block the view of what
  stands on the ground; a unit standing on high ground (any, an enemy's too) sees over all high ground
  (`VisionSource.OnHighGround`, `TileGrid.AddVision`). A high-ground tile is seen with the ground below it, so who
  stands on a remembered structure is seen only while its ground is, and the reach shown when hovering a unit is its
  movement left (all of it while planning) (`Movement.GetReach`).
- Population is a balance, not a stock: the sum of its incomes every turn (shacks and the Citadel give, every
  Revelators unit takes 1); a deficit (more units than supported population) makes the units take double damage, from
  the next action phase's start for as long as it lasts (its behaviour goes once the stockpile is updated with
  enough population, e.g. at a planning phase's start), so also during planned actions.
- Losing (decided, for every faction): a player loses when an effect says so (their lose condition, e.g.
  the Leader's All For One) or when none of their entities is left on the map (units, structures and doodads alike;
  candidates aren't on the map), once they have had one. The player's own peer asks for the loss once (one
  `GameLostEvent`, also when both happen together), checked after each event it applied so an entity replaced within
  one event doesn't count as none left (`Defeat.CheckEntitiesLeft`).
- A player who loses loses all their entities, destroyed in the same order on every peer (by instance id), without
  their on-death behaviours: a defeat sets nothing off (no Horrior reemerging, no explosion outliving it).
- Once the game is over, its turns stop where the loss came: no action or phase starts after it (the peers ignore
  the server's turn events, e.g. the end of the action a key unit died in).
- Celestium Discharge (the Obelisk): its heals are `Heal` effects, so a unit that can't be healed (crippled) isn't;
  every unit around is healed, of any player ("all nearby units"), the adjacent ones more and weakened.
- Health Kit (the Hawk): a passive's periodic search at each planning phase's start, healing (`Heal`) the own and
  allied units next to the Hawk on both levels, not itself; so a unit that can't be healed isn't, each heal is in the
  event log, a silenced Hawk heals nobody and its death heals nobody.
- A heal reaches an actor through what stands for it (decided): `Heal` heals the actor a target is aimed at as
  (`Entity.AimedAt`, Pyre's cargo standing for Pyre), as filters judge it, each actor once over one search even when
  found with what stands for it (the search's record, as for damage); so Pyre next to the Hawk only by its cargo is
  healed (the Obelisk's discharge alike).
- The Barricade's sides are the user's drawing (its two custom areas: each end's column and the one beyond it, three
  rows, none in both), turning with it.
- Toggles (Decompose): a switch executes when the planning phase ends, as every planning ability does (so the opponent
  learns of it then), as its owner's planned action; silenced, a switched-on toggle stays on (what it applied stays),
  a pending switch is cancelled and refunded.
- Flags stay on buffs: a buff changes its actor's state and stats; flags on other behaviours would blur which
  behaviour does which job (taken further, one behaviour holding everything). So the Shack's exchange disables the
  Shack through a buff that ends with the exchange's income, waiting for it (`EntityBehaviourEnded` and the income's
  absence) rather than the income removing it, which would miss an income removed another way.
- The weapon exchange (the Shack): the input is taken when it is queued and refunded only if cancelled in that planning
  phase; the output comes at the next planning phase's start with the incomes, or waits for storage by the producers'
  rule (the most valuable kind first, then the smallest provider); the Shack destroyed while it waits, nothing arrives;
  silenced, it still arrives (silencing stops abilities, not what they started).
- The high ground's bonus comes from each high ground's collision searches, not from the attack and vision rules (a
  rule there would hard-code the default and ignore a high ground's own searches, as the Watchtower's).
- Open: the UEE's high grounds' own effects (Watchtower, Bastion) and any toggles of theirs come with the UEE's
  content; the Revelators' empty descriptions (the faction, the Citadel, Leader, Pyre, Big Bad Bull, Mummy, Roach,
  Parasite) are the user's to write; the Trello card "Research should consume caster's action" (no description): the
  Workshop's research already takes its action (`AbilityValidator.ActorHasEnoughAction`), so what is wrong is the
  user's to say.
- Open: validation knows every entity, so a creation (or a move, a placement) aimed at a tile with a unit its player
  doesn't see is refused, which tells them something is there. Kept so unless the user wants a rule for what
  validation may reveal.
- Open: when a storage structure is destroyed in a running game, should the stockpile above the remaining storage be
  lost? (Today it stays.)

## Typical "add content" outcomes

1. New unit/structure/ability using only implemented types → **data-only change** (+ its visuals in
   `data/visual/`, images, regenerate).
2. Needs a new flag/condition/event/filter → data + handler `switch` case.
3. Needs a not-yet-implemented effect/behaviour/ability type → new runtime class + `switch` registration (+ UI if it
   has a button/selection) + possibly a new game event.
Use the `/add-content` skill for the checklist.
