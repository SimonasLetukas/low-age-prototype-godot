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
while being built; the damage pipeline is core (`Vitals`, of every entity that can be hurt), notifications are `EntityRegistry` events, and `ActorNode` keeps the
health bars and views). Structures can be multi-tile and rotatable. The core `EntityRegistry` holds all entities;
`Entities` (client map) creates their views and handles selection; the player's commands go through
`Game.LocalPlayer`.

**Doodads** (core `Doodad`) are created by effects only (`CreateEntity`), complete at once, for the effect's player, on
the level of the tile they are created on (the goo stays on low ground by its validator). Searches find them (their
filters decide); they are seen like units (by their player always, by others while one of their tiles is visible),
drop with the high ground under them, are hovered after the actors over them, drawn by their look (architecture.md,
"Client composition"), and named without the actor they come from ("Wondrous Goo"). No attack or ability targets one
but as the actor it stands for (`Tether`, below), or when it stands in as one itself. Of the data's fields these work:
- **Standing in as a unit or structure** (`CanBeAttacked` with `StatsCopiedFromSource`: `Doodad.StandsIn`; the Omen's
  rendition, decided): what its creator is, it is taken for wherever the rules look for a unit or structure
  (`Entity.CountsAsUnit`, `CountsAsStructure`: filters, areas, auras, abilities, forced attacks, pushes, occupation), of
  its player's side (the creating chain's: the enemy's for a rendition, who sees with it and passes through it). It has
  the stats of that moment (current Health and Shields, buffs included), its creator's attributes and faction and
  `Vitals` of its own, so it is hurt, healed, previewed and logged as an actor is. Standing in as a unit, it also stands
  partly on high ground as one, and nothing is placed on it; as a structure, players remember it once seen and no tether
  moves it. It isn't that very unit (no formation, no Population, no game lost with a Leader's) and no actor (no action,
  abilities or initiative); damage of its fall is its creator's (`Entity.ActorBehind`). `CanBeAttacked` without copied
  stats makes it only stand for whom its tether names; one that neither stands in nor shares is refused by a content
  check.
- **Stacking** (`AlliesCanStack`, `OnlyOneCanExist`: their summaries; `Doodad.CanShareTile`): only about doodads of
  the same type, different types always share a tile, each doing its part to who is there (decided; scenario I28).
  Checked on the tile's level when one is created (growing over another is fine).
- **Occupying space** (`OccupiesSpace`): an occupant of its tiles and a pathfinding entity like a unit (allies pass,
  enemies don't, nobody stops there). Otherwise it only covers its tiles (`Tile.GetDoodads`), blocking nothing.
- **Size**, also changed by a buff's `SizeModification`: around its centre, cut at the map's edges; or its creator's
  (`SizeCopiedFromSource`), so that a search around it reaches as far as one around the creator.
- **A periodic effect** (`PeriodicEffect`): a search acting on who enters and leaves its area (`LastingAreas`).
- **Stats copied from its source** (`StatsCopiedFromSource`; never its size): its creator's as they are when it appears
  (`ActorStats.Copy`), which its buffs change (below the source's minimums too, e.g. a vision of 0: its own tiles
  only), what it deals its damage with (`Damage`) and how far it sees.
- **Vision:** it gives its player vision only with a buff saying so, on any entity: for the player whose effects applied
  it (`ProvidesVisionToOriginPlayer`, the Radar's sweep) or their allies too (`ProvidesVisionToOriginAllies`, the
  Cannon's Heat Up, decided). Nothing else shares vision among allies: units and structures show what they see to
  their own player only. With a vision of 0 each tile it covers sees itself, so nothing blocks it.
- **Moving:** only dragged by a tether. Any entity but a structure can be dragged (`Entity.MoveAlong`): it spends
  nothing, an actor sees along its way, and it is reported only with the move of what drags it (`Unit.Dragging`), so
  it is no move of its own for its passives or the metrics (defaults for a tethered unit, scenario F17).
- **Collision effect** (`OnCollisionEffect`, a search; `CollisionFilters` decide whom it affects), run by the core
  `Collisions` (its summary: when each trigger flag acts, a move made in parts, once per entity on a move) on every
  peer at once, without a game event. Leaving a doodad does nothing, and what it applied stays when it goes. What a
  move leaves behind (`Entity.LeftTile`) appears after the whole move (decided).
- **Durations counted in actions** on a doodad count those of the closest actor in the chain that created it
  (`Entity.ActionsCountedFor`, decided).

## Abilities (`app/shared/game/abilities`)

Data type → core `Ability` (created by `Actor.PopulateAbilities`, which skips types that are not implemented yet — how
not-yet-implemented abilities are hidden) → runtime view node (a `switch` in `Abilities.OnAbilityAdded`):

| Data (`data/Domain/Abilities`) | Runtime | Notes |
|---|---|---|
| `Build` | core `Build` → `BuildNode` (view) | Planning; placement area (an attack's reach too: `Data.AttackReach`), helpers, payment progress, candidate entities |
| `Instant` | core `Instant` → `InstantNode` (view) | Executes effects on self immediately (or at phase), validators re-checked at execution |
| `Passive` | core `Passive` → `PassiveNode` (view) | No button use; periodic `Search`, on-hit effects (requested before the attack itself: when they kill the target, the attack still uses the attacker's action), on-birth effects (an owner born before the research they need gets them when its player gains it: `ResearchState.ResearchGained`), on-build behaviour |
| `Research` | core `Research` → `ResearchNode` (view) | Selection of researchable items, progress per player |
| `Target` | core `Target` → `TargetNode` (view) | Target area/entity selection, then effects. Aimed at a tile when its first effect targets `Location.Point` (`Target.TargetsTiles`: the UI shows and focuses the highest tile at each position, `UseTarget` drops the entity), otherwise at an entity; with `PointAreaAfterTarget` at an entity, then at a tile near it ("A second aim", below) |
| `AttackOverride` | core `AttackOverride : Target` → `AttackOverrideNode` (view) | A targeted ability standing in for one attack type of its actor (its summary), used by attacking |
| `Toggle` | core `Toggle` → `ToggleNode` (view) | Two modes, off at first (its summary); the mode is in the snapshot and replayed from saves. Replaced (`ModifyAbility`), the new one starts off. The panel shows the mode and the next switch's description |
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
like a core's, goes on alone until its entity is complete). A cost over several turns pays its consumable part once, with
the activation (`ActiveAbility.PaysConsumableCost`); a looping ability pays it anew for each loop. A replayed save
requeues as the saved game did, so what is still being paid goes on alike in a continued game.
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
that refunds what its activation paid, and its execution, if already on its way, is skipped on every peer, so no peer
has paid it: its owner died earlier in the planned actions or when its planned action started, its ability was disabled,
or what it was aimed at or builds was destroyed (`Ability.StillStands`, judged alike on every peer; scenarios H31, E6).
Whatever cancels a focus on its player's peer belongs there too, or the peers part. A build's entity already placed
stays, unpaid. A focus every peer has paid is never refunded: cleaned up when the action phase ends, or its ability
disabled after it executed (silenced, or by its own effect, as the Shack's exchanges disable the Shack's planning
abilities), its cost is spent (scenarios D10). Disabling an ability cancels only the focuses still to execute (and a
looping ability's, ending its loop): an executed one stays queued until its phase's clean-up
(`ActiveAbilityLifecycle.HasExecuted`), so its owner keeps working on it and an action spent in the planning phase
isn't given back for the action phase (scenario H31).

The core `AbilityValidator` (`core/Abilities`) provides composable checks (`ActorIsCompleted`, `PlayerHasResearch`,
`CorrectTurnPhase`, `ActorHasEnoughAction`, `ActorHasAttackAction`, `CooldownCompleted`, `HasEnoughConsumableResources`,
`TargetWithinArea`, `HelpApplicableAndAllowed<THelper>`, `BuildableEntityCanBePlaced`, `EffectsFindTargets`,
`EffectsValidatorsPass`); add new checks there. `AbilityReservationResult` (what an activation reserved) is core too.

**An actor still being placed, built or trained uses no ability**, whatever the ability's type: it is refused with that
reason (`AbilityValidator.ActorIsCompleted`, the first check of each type; a new type needs it too). Its ability action
is given back only once it is completed (`Actor.RestoreActionEconomy`), so an activation of it would part the peers:
its player's keeps it queued over the turns, while the others drop it after each and spend the action anew for the next
(scenarios E20). Its passives act from its birth on.

**An aim an ability would do nothing to is refused** (decided): a targeted ability aimed at an entity none of its
effects finds a target for (each effect's filters rejecting it, and none acting on another target, e.g. its owner) is
refused with the reason, as it is activated and again as it executes (`AbilityValidator.EffectsFindTargets`), so its
owner keeps its action; "none of its effects", not its first, as the Engineer's Repair has one effect per kind of
target. An ability aimed at a tile isn't checked so. For the same reason an effect that found no target while another
did refuses nothing (`EffectsValidatorsPass`): the aim is judged by the effects that act on it.

**Attack overrides** (decided; the Ballista's Aim, the Cannon's Heat Up; the rules in both `AttackOverride`
summaries): the player attacks as with any unit, and `Combat` uses the override instead (`Actor.OverrideOf`; the
attack overlay, `LegalAttacks` and the attack preview take its area and damage: `Actor.GetAttackableTiles`,
`Vitals.PreviewAttack`), or, with `FallbackToAttack`, the plain attack where it can't be used. Like an attack, it can't
be cancelled by the player. Its area is the data's, as any targeted ability's: the reach of the attack it replaces
only when it says so (`AttackReach`). All its effects are judged before the first runs, so one's result can't let
another in: Aim's first use only aims, the next ones only hit. One whose effects aim at a tile (`Target.TargetsTiles`;
Heat Up) attacks tiles instead of entities (`Combat.RequestAttack` of a tile), empty ones too.

**A second aim** (`Data.Target.PointAreaAfterTarget`, decided: one ability aimed twice rather than one executing
another; the Omen's Rendition): first an entity within the ability's area, then a tile within the second area around
that entity's footprint. Both are chosen before anything is sent, so it is one activation, one focus and one event
(`TargetRequest` has both); the first is judged alone while aiming (`Target.ValidateFirstAim`). The effects are aimed at
the entity, and a `Location.Point` anywhere in what follows (e.g. a buff's initial effects) is the tile the chain was
aimed at (`EffectChain.AimedTile`). What the ability would create there is previewed by a dry run
(`Target.PreviewCreations`: what, on which tiles, or why not), and the same check refuses the activation
(`AbilityValidator.CreationsPass`), so what was previewed is created, unless its place is taken by the time it executes.

**Aiming into the fog** (decided, one rule for targeted abilities and attack overrides): what is aimed at a tile may be
aimed at one its player doesn't see; what is aimed at an entity needs it seen (`LocalPlayer`; scenarios H38, H39).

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
| `ApplyBehaviour`, `CreateEntity` (doodads, units, and structures replacing an entity), `Damage`, `Destroy`, `Force`, `Heal`, `ModifyAbility`, `ModifyCounter`, `ModifyPlayer`, `ModifyResearch`, `Reload`, `RemoveBehaviour` (a removal by default, `TreatAsDeath` as its end), `Search`, `Teleport` | none (an unknown type throws) |

`CreateEntity` (its summary: where a doodad and a unit appear, what it checks) creates a unit placed and born at once:
its creation token comes after every placed entity's (initiative ties then go by instance id), and created during an
action phase it acts from the next one (decided). It needs no path from its creator (a leap, high ground included),
and the aimed tile isn't held while a planned creation waits: taken by then (a placement confirmed at the planning
phase's end, an earlier creation), nothing is created and no cooldown starts, as for any execution whose effects don't
validate (decided). What it creates keeps the creating chain (`Entity.CreatedBy`, decided: a build passes none, and it
handles help, cost and progress), and its initial behaviours continue it (a `Wait` with a next behaviour times what
happens to it); the unit's own abilities start chains of their own. A unit dying leaves its tiles before its
behaviours end, so one lasting until death can create another where it died (the Surfer's Dismount; nothing where its
tile is taken, e.g. by a Parasite freed onto it).

A creation that can't happen as it executes tells its player why (decided): an effect type says what its refusal tells
(`Effect.RefusalToTell`, a creation's when it creates a unit or a structure, or a doodad on a place its player chose:
any other doodad left out, as a flame where one burns, is no news), the code executing effects tells it
(`EffectChain.TellRefusal`, `EffectContext.RefusalTold`, on every peer alike, no game event) and the client shows its
own player's, who started the chain, as a validation error.

A replacing creation (`CreateEntity.Replaces`, e.g. the Horrior's Mount, a core's upgrade) puts a unit or a structure
(turned as the replaced one), fresh (it keeps nothing of the replaced one, decided), in the place of the entity it is
created on; everyone is told (`EntityRegistry.EntityReplaced`: the client keeps the selection on the new one, the event
log writes one entry); where it can't stand, nothing happens (the player is told). With `TakesOverWork` it goes on with
what the replaced one was working on (`Actor.TakeOverWork`: a core's builds), executions still on their way to the
replaced one included (`EntityRegistry.GetWorkingActor`). A key structure's upgrade never loses the game (decided): the
replaced one leaves without its on-death behaviours, and a player without entities is looked for once the event is over.
What on-birth effects give comes some events later, so what must be there at once is one of the creation's initial
behaviours too (a core's Power Grid). What creations don't do: "Known gaps".

`ModifyAbility` (its summary; `Actor.ReplaceAbility`) turns an ability into another, in its place (the same button),
with what is left of its cooldown (at most the new one's own: a modification neither resets nor starts one); what the
old one did stays, and there is no undo. Its executions that arrived finish first as its own (decided: a planned
activation runs as planned), so the replacement waits while it holds such focuses and happens right after the phase or
action end that leaves it none. It is decided on what every peer knows: an activation its player's peer hasn't sent yet
is cancelled and refunded (research completes when the planning phase ends, after its player's activations were sent, so
content doesn't meet it). A passive taken off takes back what its periodic search applied; a new one is born with its
owner.

**High ground, doodads' areas and auras** (their rules: `LastingAreas`, `Auras`). A doodad's periodic effect (the
Vessel's Fortification) acts as a high ground's collision effects do, in the area of its search. A high ground's
collision effects are searches only (`HighGround.OnCollisionSearchEffects`, by default the shared search giving the High
Ground Buff; a content check refuses other effects: a search says who is on the high ground and when what it applies
comes and goes), for the units of every player, a larger one by its own level (decided; two high grounds give one
non-stacking buff, scenarios F30). What an aura gave goes with leaving it; of a behaviour each owner has their own of
(`Behaviour.BelongsTo`), the owner's whose aura is left, while another's stays. An aura (a periodic search acting on
entering or leaving) acts on a move as it happens (decided), so a unit stepping out of one onto Pyre's flames is burnt
without it; it judges every entity the move carried along (`Unit.Dragging`: a body's other member, a hitched unit) as
well as the mover, and its whole area when its owner moved (scenarios I21 to I23).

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
run moved so far, the doodads a push enters run their collision searches, creations are planned (`DryRun.Created`), and
other effect types do nothing (each type says whether it acts in a dry run: `Effect.ActsInDryRun`). So the
preview is the execution's own code; the client shows it over each actor while aiming (`EntityOverlay`), and the bots
check it against every executed target ability during which nothing dies (`CommandContracts`; heals aren't previewed,
so an actor the preview says nothing about may gain). Known limitation
(decided, accepted for the prototype): the preview may be wrong where something it doesn't simulate changes the
outcome (a buff applied before a hit; what a death during it sets off: an explosion, a population deficit ending, an
aura leaving). Players are told previews may be off; making them more accurate is out of scope (decided),
and a bot finding of a preview off is registered as a known issue, not fixed.

**An attack's preview** (`Vitals.PreviewAttack`): each actor it would hurt, with the attack's damage, the attacker's
on-hit damage and what the target's reactions to the attack would deal (its being-attacked triggers that would fire for
that attacker, their conditional effects as a dry run, e.g. a mark consumed: `Entity.SimulateAttackedDamage`), and those
taking a share of it. The attacker's on-hit passives count only through their own damage effects
(`Passive.GetValidOnHitDamageEffects`), not through a longer chain (a search): a gap until content needs it.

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
| `Ammunition`, `Ascendable`, `Buff`, `Buildable` (added separately), `Counter`, `ExtraAttack`, `HighGround`, `Income`, `InterceptDamage`, `MaskProvider`, `Tether`, `Wait` | `MovementBlock` |

`Ammunition` (its summary; out of it, an actor has no attack action of its types:
`ActionEconomy.AttackTypesOutOfAmmunition`). Decided: the attack and what its ammunition sets off are one area hit (`EffectChain.ReachedByAttack`: an area's damage counts
the actors the attack's hit reached), so each actor is hurt once whatever its size or tethers, while a single hit among
the effects still adds to the target. Its effects run on every peer as the attack applies (not requested by its
owner's peer, as a passive's on-hit effects are), so they follow the attack's hit. Its count (`Behaviour.Count`: stacks,
or what an ammunition holds) shows in its box (`AmmunitionNode`) and the snapshot; the attack preview adds its effects'
dry run. The Mortar's shell (decided): its search covers the target's tiles and every tile next to them on both levels,
so what stands above or below the target is hit too (with two levels, next in height is both; more levels would need a
search height relative to the target's), every unit of any player but the Mortar, each by its own ranged armour; a
reload at full changes nothing.

`Counter` (its summary) is changed by `ModifyCounter`; its count always shows in its box (`CounterNode`), 0 too. A
machine (the Cannon, the Ballista, the Radar, the Vessel) counts its operators and is fully disabled until it has them
all, acting from the next action phase. An Engineer operating one leaves the game without dying (decided;
`Destroy.IgnoreOnDeath`, core `Departure`, `Entity.Depart`): no on-death behaviours and no kill, logged as leaving the
game through its ability; what lasts only while it is there still ends.

A behaviour with `OwnerAllowed` is kept apart by its owner (the `Behaviour` summary; given by its effect's
`BehaviourOwner`); a condition or a removal naming an owner means that owner's.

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

**Masks** (`Masks`' summary; the content's one is Power): areas a side has something in, from the `MaskProvider`s in
play. One creates its mask around its owner (the UEE's cores), one with `Relays` passes it on only while the mask comes
to a tile of its owner, through any chain from one creating it (the Power Pole): cut off, it provides nothing at once,
with everything behind it. A `MaskCondition` asks for it (`Exists`: one tile of the targets is enough; `DoesNotExist`:
none has it): a buildable's placement, a trigger's or an effect's validator. Decided: allies share a mask, enemies have
nothing of it; what is judged within an event uses the masks as of the event before. A starting entity needing one is
judged by what those placed before it will provide, so providers come first in a faction's list. `Masks.AreasFor` says
what is shown of them (data-pipeline.md, "Visual data"). What depends on Power (the UEE's structures but its cores, the
Collector and the Extractor; the Radar) is hurt and disabled as an action phase starts without it, not as its own action
does (decided: it plans once more, and a planned ability is its action too); the Collector's and the Extractor's bonuses
and the Temple's Faith follow Power at once (`GameEventApplied`).

Entity flags with rules (their meaning in `EntityModificationFlag`'s summaries): `AbilitiesDisabled`,
`PlanningAbilitiesDisabled`, `ActionAbilitiesDisabled` and `MustExecuteAttack` (which abilities, one rule:
`Actor.Disables`), `CannotAttack` and `MovementDisabled` (the action economy), `CanAttackAnyTeam`
(`Combat.ValidateAttack`), `OnlyVisibleToAllies` and `OnlyVisibleInFogOfWar` (`Vision.IsVisibleTo`; a view asks it for
an entity with either, `EntityNode.SetRevealed`), `CannotBeHealed`, `MovesThroughEnemyUnits`, `BlocksEveryone`,
`BlocksNobody`, and
`FullyDisabled` (`Actor.FullyDisabled`: the first, the attack and move ones, and its actor sits out the action phase:
skipped in the initiative order, its action ended at once when disabled after it was rolled). A disabled passive
executes nothing, also what it requested before (`Passive.Execute`); enabled again, it gives the on-birth effects it
missed, and searches at once only when its search acts on entering (`Passive.SetDisabled`).
`MustExecuteAttack` also makes its actor attack a unit while it has a legal attack (`LocalPlayer.LegalAttacks`: in the
reach of its melee or ranged attack, seen, any team its rules allow), its action skipped when it has neither a legal
attack nor a move (architecture.md, "Turn and phase flow"). A buff takes its flags and its initial modifications back
however it stops, removed by its trigger too (`Behaviour.Withdraw`); a `StatCopyModification` is resolved when its buff
starts (`ModificationApplier.Resolve`) and given back as applied.

Damage pipeline: core `Vitals.ReceiveAttack` → `GetAttackDamage` → `GetDamage` (resolve damage type → intercept with
its `InterceptDamage` behaviours → resolve again → armour) → `AbsorbDamage` (shields, then health, destroy) →
`DealShares`: what interceptions share (`Data.InterceptDamage.ShareWith`, e.g. the Vessel's Absorbent Field) is dealt by
the attacker to who applied them, through its own armour and shields, never shared on. A share isn't a hit: nothing
reacts to it, and an area reaching who takes it hurts it by itself too. With several owners' interceptions on one entity
the data says whether the hit is reduced once or by each in turn (`ReduceOnceForAllOwners`: decided for the Vessels).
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
  `ResourceCondition`, `TileCondition`, `MaskCondition`, `AttackDistanceCondition`, `TargetedAbilityCondition`, `ResultValidator`) with
  `ConditionFlag`s. Runtime: core `ValidationHandler` (`core/Logic`, fluent: `Validate(...).With(targets).With(history,
  resultSearch).Handle()`, over core targets `ITarget` = core `Entity`/`Tile`). An `EntityCondition` counts the entities
  on a tile (`WithEntitiesOn`, `TileGrid.EntitiesOn`: those occupying it and a high-ground tile's provider, so the
  Ballista's "onto a Watchtower or Bastion"). An `AttackDistanceCondition` measures as that attack's reach is, with
  all its modifications (the Ballista's aim: decided, looked at after every applied event, as the two come apart in
  more ways than the target's move).
- `Trigger` = `Event` (+ validators). Runtime: core `TriggerHandler`, which listens to the game's turn flow, destroyed
  entities, resources and its entity's moves once its behaviour listens (`TriggerHandler.Listen`). Events:
  `OriginIsDestroyed` and `SourceIsDestroyed` (also fired at once when that entity was destroyed before the behaviour
  started, e.g. a grasping Parasite killed by flames on its way onto its prey: `Behaviour.CatchUp`; a tether whose
  source is gone ends then too), `OriginIsInterrupted` (an ability of the chain's origin disabled by a change of its flags:
  silenced, stunned, its phase's abilities disabled; `Actor.Interrupted`; not damage, and not its destruction, which is
  `OriginIsDestroyed`, so content stopped by both names both, as the Slave's Repair does), `EntityIsAttacked` (an attack
  aimed at the entity, once its hit landed, unless it destroyed it: `Entity.Attacked`; its validators look at the
  attacker; decided: a hit shared through another entity, an area's or an ability's damage is no attack on it, so none
  consumes Critical Mark: to be watched in play, easy to widen),
  `GameEventApplied` (once every applied event is over, as the high ground is looked at, by `GameEventTriggers`: fires
  when its validators pass, once each time they come to pass; e.g. Leadership's buff, lost when its result validator's
  search, a circle of radius 1 around the led unit on both levels filtered to its `Source`, no longer finds an actor,
  however they came apart, the Hawk's death included; adjacent is corners included, on both levels, decided),
  `EntityStartedAction`, `EntityStartedActionPhase`, `EntityStartedPlanningPhase`,
  `PlayerResourcesStockpileUpdated`, `EntityLeftTile` (each tile of its footprint the entity left on a move, its own
  or dragged, in order, once the move and its collisions are done: `Entity.LeftTile`; the behaviour's effects get that
  tile, so a `Point` effect lands there), `EntityBehaviourEnded` (any behaviour of the entity ended or was taken off,
  once it has left: `Entity.BehaviourEnded`, so a `BehaviourCondition` no longer finds it), ... (see
  `data/Domain/Logic/Event.cs`).
- Filters (`FilterGroup`, `SpecificEntity`, `SpecificFaction`, `SpecificFlag`, `SpecificCombatAttribute`) → core
  `FilterEvaluator` with `FilterContext` (initiator, player, chain as `IEffectHistory`). An entity standing for an actor
  (`Entity.AimedAt`) is judged as that actor (decided: Pyre's cargo is Pyre for all purposes). One standing in as a unit
  or structure passes `Unit` or `Structure`, its creator's attributes and `SpecificFaction`, but not `SpecificEntity` or
  `Self` as its creator.
- **When data uses a flag/event/condition not handled by the handlers, it silently does nothing**: check the handler
  `switch`es when implementing content. What is known not to work, or must agree with other data, is refused by the
  content's tests instead: `ContentChecks` (run on the real content by `RealContentTests` and on the test content by
  `GameplayTestBlueprintTests`) and `RealContentTests`' own. A new type's limits get a check there.

## Other building blocks

- data `EndsAt` → core `EndsAt` (shown by `EndsAtNode`) — durations & cooldowns counting down at the start/end of
  planning phases, action phases or the owner's actions, until death, or instant (once attached to the game,
  `EndsAt.Attach`); `GetText()` for UI. What an action-phase ability applies counts from the owner's next action
  ("Known gaps").
- Shapes (`ShapeExtensions`): a circle around an entity's footprint is "bubbly" (radius 1 has the corners: adjacent
  always includes them, decided); custom areas are offsets from the entity's first tile written for its default
  rotation, and turn with it about its footprint (a tile (x, y) of a W×H footprint goes to (H − 1 − y, x) a quarter
  turn), so they keep their place around a rotated structure of any size (the Barricade's shield and spikes ends).
- data `Amount` → core `Amount` — numeric values
  that can scale (multiplier of the inherited amount or of an actor's health/vitals/missing health/missing vitals).
- Stat minimums: a combat stat's maximum and current amount never go below its `MinAmount` (0 by default, 1 for
  vision), and an attack's maximum distance never below its minimum distance, however much is subtracted. Vision has
  no current amount (every actor's, the test content's too): its maximum is how far the actor sees, so a change of its
  maximum (the High Ground Buff's, Tactical Goggles') is seen from the next time vision is seen anew.
- Movement left (`MovementStat`) is never more than the maximum as it is now plus the 0.5 it is restored with
  (`MovementRules.SearchIncrement`, for rounder movement areas): a slow landing between the phase's start and the unit's
  action (Quickdraw's Cripple) counts at once, also when it moves in parts. Its data allows overflow for that 0.5 only.
  Movement given for a time (the Temple's) is spent as the rest and leaves nothing behind.
- Modifications (`StatModification`, `AttackModification`, ...) applied/restored on an actor's core `ActorStats` (a
  `SizeModification`: on a doodad) via the core `ModificationApplier`/`ModificationRestorer` (other modification types
  are not handled yet). A `DurationModification` changes what is left of the entity's named behaviours, for good
  (`EndsAt.Modify`); with nothing left they end as if run out (the Engineer's Repair on a mounting Horrior).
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
- Research (core, `core/Researches`): `ResearchState` — per-player research acquired, how far the started ones got
  (kept whatever interrupts one, and taken up by any of the player's abilities offering it, one at a time: decided,
  `Research`) + research definitions, and
  `ResearchGained` when a player gains research (while an event applies, on every peer); access via
  `Context.Research`. Whether research is played is a session option (`IGameOptions.ResearchEnabled`, the starting
  player's "Research enabled" setting, off by default): without it nothing is locked by research, neither abilities
  (`Ability.MissingResearch`) nor selection items (`MissingResearchFor`), so a research-gated passive gives its
  on-birth effects at birth.
- What a faction starts with (`Faction.StartingSetups`: entities and resources) is a session option too
  (`IGameOptions.StartingSetup`, the starting player's "Starting Setup" setting): the first setup unless another is
  chosen, the same one for every player.
- High ground and larger units: a larger unit may stand partly on an ascendable high ground (from either level) and
  then reaches entities on both; on a high ground without an ascendable it must stand fully on it. The pathfinding
  decides; an entity is on high ground while any of its tiles is (decided: `Entity.IsOnHighGround`, architecture.md,
  "Movement and occupation").

## Known gaps and decided rules

Not implemented yet (content or rules to add when needed):
- **`SizeModification`** on units and structures (their size is a pathfinding matter).
- **A second aim beyond the content's needs**: after an aim at a tile, or in an area that is an attack's reach (both
  refused by a content check); of several creations each is judged as if the others weren't there; what a wait or a
  trigger would create later isn't previewed.
- **What costs only consumables to build** completes at once, but with the 1 health it started with (health grows with
  the non-consumable part paid, `Buildable.Advance`): only the test content's; everything real costs Celestium too.
- **Refused by content checks until content needs them:** a counter's changes lasting separately
  (`Counter.SeparateDurations`), changing its maximum or multiplying its count (`ModifyCounter`), and behaviours of
  types not implemented; taking research away (`ModifyResearch.ResearchToRemove`); a mask's own behaviours (`Mask.MaskBehaviours`).
- **Dragging a line of structures** (`Buildable.CanBeDragged`, the Wall): read nowhere; placing several while
  holding shift (`repeat_placement`) is good enough for now (decided).
- **A being-attacked trigger's effects** start from the attacked entity: none can be aimed at the attacker yet (no
  content needs it).
- **A selection without any cost can't be built**: an entity without a cost has no build progress, and the build
  ability refuses it ("This entity cannot be built!"). No real selection is free; an entity with only a consumable
  cost completes at once.
- **A placed entity being built can't be cancelled** by its player (only a candidate, placed this planning phase,
  can); its builders can stop, and it stays on the map.
- **"Already working on this"** can't show for builders whose build takes their action: the action check runs first
  ("Ability action is not available.").
- **Starting entities that can't be placed** (e.g. a mine without a material tile nearby) are silently left out.
- **An entity the server hasn't confirmed yet is on its player's peer only**, so nothing the peers share may depend on
  it: while a game event applies, it is off the map (`Placement.LiftCandidates`, `PutBack`), and no search ever finds it
  (`EntityLifecycle.IsOnEveryPeer`). If something took its place meanwhile and it no longer fits, its placement is
  cancelled and refunded. A placement confirmed where a unit came in the way is dropped on every peer alike.
- **A search located at a point** looks around the first of the tiles it is given only, a 1×1 assumption when a
  trigger's search is centred on its owner's tiles; such searches are centred on `Self` (the owner's whole footprint),
  as Leadership's is.
- **Creating beyond the content's needs**: a structure that replaces nothing (refused by a content check); while aiming
  a creating ability, showing only the tiles the unit could appear on; holding a waiting creation's tile (a
  reservation), if losing it to a placement feels wrong in play.
- **Tethers and shared damage beyond the grasp's needs**: letting go (the data has no way to), a body dragging more
  than one follower or a follower's own follower, an entity with two sources, a stat copy following its source's later
  changes; an area's lingering effect shared with the one it missed skips the effect's filters and validators (its
  behaviours' stacking decides); the area mark isn't carried into the actor's own pipeline (`ReceiveAttack`,
  `ReceiveDamage`; the Vessel's Absorbent Field would read the mark, sharing `Always`).
- **An action-phase ability executes as its action ends**, after durations counted that end, so a behaviour it applies
  "until the end of this action" lasts to the end of its owner's next action (the Cannon's Heat Up uses it so: its
  blast and its wait end with the Cannon's next action; the Mortar's Reload applies its reload at
  once for that reason).
- **An attack's area isn't drawn while aiming** (the Mortar's shell): the preview labels each unit it would hurt; draw
  the area too (its tiles on both levels, as an ability's preview does) only if the labels prove not enough in play.
- **`FilterFlag.Self`'s summary says the other flags never include the initiator, but `Player` does**
  (`FilterEvaluator`): searches that must spare their initiator exclude `Self` (the Mortar's shell does).
- **A skip for every actor with nothing to do**: decided for an actor whose action can hold nothing at all
  (`Actor.ActionHoldsNothing`, e.g. the Cannon heating up) and for `MustExecuteAttack`'s (its
  decision area is small). One that only has nothing worth doing left (it moved and attacked, its ability is on
  cooldown) isn't skipped: that needs a check intelligent enough to judge whether a move or an ability is worth
  something to its player.
- **The ability action's icon after a long move** stays while its actor has an ability allowed after moving, also when
  that one isn't ready (cooldown, research, silence); using it is refused. Polish, not needed for now (the user).
- **Pushes beyond Unleash the Rage's needs**: pushing structures and doodads that don't stand for a unit.
- **Previews** (their accuracy is out of scope, decided): where pushed units go, more than damage (heals, buffs);
  Unleash the Rage's damage can differ from its preview (`BotGames.KnownIssues`:
  `$env:LOWAGE_BOT_SEEDS="380454677:269732752"` replays it, the preview saying 29 to a unit that lost 11).

Decided (by the user), each rule where it applies, marked "decided": in the summary of the class it belongs to, or
for one piece of content in a `// Decided:` comment at its definition in `data/Collections` (`git grep -n -i decided`
lists them all):
- Starting entities: `StartingPlacement`, `TurnCoordinator`. Planned actions: `Ability.IsPlannedAction`. An ability
  taking the ability action as a ranged attack, and which may follow any move: `ActionEconomy`,
  `Data.Ability.AllowedAfterMoving`. Toggles: `Toggle`. Pushes: `Force`. Passing units:
  `Unit.Passage`. Melee needing a path: architecture.md, "Movement and occupation". Line of sight:
  `TileGrid.AddVision`, `Movement.GetReach`. Losing and the game's end: `Defeat`. Flags only on buffs: `Data.Buff`.
  The high ground's bonus: `HighGround`. An ability's area that is its owner's attack reach: `Data.AttackReach`.
  Attacks replaced by an ability: `Data.AttackOverride`. Doodads sharing a tile: `Data.Doodad.AlliesCanStack`. A unit
  placed onto high ground: `Placement`. An entity's level: `Entity.IsOnHighGround`, `Destruction`. A closing path's
  lock: `Data.Ascendable.ClosingEnabled`, `Locks`. Shared damage: `DamageSharing`, `Data.Damage.AreaOfEffect`,
  `Data.ApplyBehaviour.AreaOfEffect`. Heals through what stands for an actor: `Heal`. An attacker destroyed before its
  attack applies (it first has to arrive to deal damage): `Combat.Apply`. Leaving the game without dying:
  `Data.Destroy.IgnoreOnDeath`, `Departure`. A research started: `Research`. A unit in training lost with its
  structure: `Destruction`. Damage shared by an interception: `InterceptDamage`,
  `Data.InterceptDamage.ReduceOnceForAllOwners`. Masks: `Data.MaskProvider.Relays`, `Data.MaskCondition`, `Data.Mask`.
- Content: Wondrous Goo, Wall of Flames, Unleash the Rage, Spawn Roach, Degrading Carapace, Paralysing Grasp,
  Celestium Discharge, Health Kit, the Barricade, the Shack's exchanges, population (the Revelators' deficit
  behaviour), Vantage Point, Battlement, Assemble Machine, Operate, Repair, Aim, Heat Up, Resonating
  Sweep, Radio Location, Power Dependency.

Open:
- The Trello card "Research should consume caster's action" (no description): the Workshop's research already takes
  its action (`AbilityValidator.ActorHasEnoughAction`), so what is wrong is the user's to say.
- Validation knows every entity, so a creation (or a move, a placement) aimed at a tile with a unit its player
  doesn't see is refused, which tells them something is there. Kept so unless the user wants a rule for what
  validation may reveal.
- When a storage structure is destroyed in a running game, should the stockpile above the remaining storage be
  lost? (Today it stays.)
