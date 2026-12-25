# Plan: the UEE's Marksman and Mortar abilities

Status: **proposed, to be agreed with the user (decisions below). Builds on the open PRs (below).**

## Goal

Every ability of the UEE's Marksman and Mortar does what its description says (towards the Trello milestone "All
content for UEE"), on every peer, in saves and replays, played by the bots, covered by runner scenarios:

1. **Critical Mark** (Marksman, passive): each ranged attack marks the target unit; when a friendly non-Marksman unit
   attacks the marked unit, the mark is consumed and the unit takes 5 melee damage. The mark lasts until the end of the
   next action phase.
2. **Deadly Ammunition** (Mortar, passive): each ranged attack uses 1 of 2 shells, no ranged attack without one, and
   each ranged attack deals full ranged damage to every unit adjacent to the target.
3. **Reload** (Mortar, action-phase instant): the Mortar spends its action reloading to two shells.
4. **Piercing Blast** (Mortar, passive, research Explosive Shrapnel): the main target's ranged armour is ignored when
   attacking with Deadly Ammunition.

Built generic (rule 6): being attacked as a trigger, validated on the attacker; a validator's filters; a behaviour
limiting its actor's attacks by ammunition and adding effects to them, as one area hit with the attack; a reload of a
named ammunition; an attack ignoring armour; attack previews showing what an attack sets off.

Not in it: the UEE structures behind the units' training and the research (the Military Base's Train, the Armoury's
Research: "Later"), the Hawk's Leadership (a ranged unit's +1 distance), the units' empty descriptions (the user's to
write).

## Based on the open PRs

- **The Horrior and Surfer chain** (#211 the plan, #213 to #218 its steps, each on the previous one; its clean-up,
  step 7, is in progress and not yet pushed). What this plan uses from it:
  - `Actor.FullyDisabled` and the action economy's flags (#216): an actor's attacks out of ammunition are a flag of
    the same kind, set from its behaviours as `AttacksDisabled` is set from its flags;
  - a disabled passive executing nothing (#216): a silenced Marksman marks nothing, also with an execution it requested
    before;
  - `Effect.RefusalToTell` (#215, #218): a refused reload tells nothing (only a unit's creation does).
- **#219** (independent, from `main`): the ability panel growing for a two-line subtitle and the event log skipping
  cancelled placements and doodads. The mark applied and ended shows as behaviours, its damage and the shell's splash
  as damage from the Marksman or the Mortar (the event log's existing kinds). Its merge into the chain conflicts in four
  files, all trivially (`EventLog.cs` keeps both sides' new methods; `TriggerHandler.cs`'s summary is only rewrapped;
  the chain's additions to the scenarios and the test blueprint stay).
- **Branching:** this plan's branch starts from #218's. Step 1 branches from it, with #219 and the Horrior and Surfer
  clean-up merged in if still open. Each later step branches from the previous one's branch. PRs go against `main`
  with "Depends on #n (merge in order)".
- **Scenario numbers:** the next free ones across the open PRs are C17, E12, F31, G10, H34, I24, J5 and K7. D9 is
  doubled in the chain (`main` renamed the exchanges D10), so any D scenario starts at D11. L7 is taken by both #217 and
  #219 (and #219 has L8): this plan adds no L scenario.

## Where things stand (on #218's branch)

| | State |
|---|---|
| Marksman | A UEE starting unit. Critical Mark is commented out. Trained at the Military Base, whose Train is commented out |
| Mortar | Among nobody's starting entities; its three abilities are commented out. Trained at the Military Base with the Fusion Core Upgrade |
| Explosive Shrapnel (Piercing Blast's research) | Researched at the Armoury (its Research is commented out), needing the Celestium Core Upgrade. So Piercing Blast is played only without research: the session option's default and the bot games' default |
| Icons | Placeholders for the four abilities and their five behaviours |
| The Mortar's sprites | Four (`mortar 0` to `mortar 3 indexed 1x1.png`), differing only at the launcher's tip; the game draws `mortar 0` |

Found by reading the four abilities' data against the core's handlers (each effect, behaviour, trigger, condition,
filter and modification they reach). The Trello board has no card on these units and the design document nothing on
single units: the data's descriptions are the rule.

**Critical Mark** (`Passive`, on-hit on ranged attacks) applies the mark (a `Buff` until `EndOf.Next.ActionPhase`, not
stacking, its duration renewed) to an enemy unit it hits. The on-hit path works (as the Parasite's grasp: requested
before the attack itself). But:
- **Nothing hears of an attack:** the mark's trigger, `EntityIsAttacked`, has no case in the core `TriggerHandler`, so
  the mark is never consumed. gameplay-systems.md lists it among the handled events: wrong until step 1.
- **Its condition and filters do nothing:** `TargetIsDifferentTypeThanOrigin` falls to "Unknown condition flag."
  (always failing), and a validator's filters are evaluated nowhere (the data's own "TODO not implemented"; this is the
  only validator with filters).
- **The mark's damage would hurt nobody:** it is aimed at the marked unit itself (`Self`) with the filters Enemy and
  Unit, judged from that unit's own player (a behaviour's conditional effects are its owner's), so it never passes.

**Deadly Ammunition** (`Passive`, on birth) applies an `Ammunition`: 2 shells, ranged attacks, 1 a hit, an on-hit
search, 2 back on a reload, the original attack off. But:
- **`Ammunition` isn't implemented** (`Behaviour.Create` has no case, so the passive applies nothing): no limit, no
  splash.
- **The data contradicts its description:** the original attack is off (`applyOriginalAttackToTarget: false`), and the
  search is aimed at `Inherited`, which for a search without a previous effect is the target itself
  (`Search.GetInheritedTargets`), not around it; its circle ignores its centre (ignore radius 0). As written, the main
  target would take only the splash's damage and nothing next to it would be hit. Piercing Blast ("Ranged Armour from
  the main target is ignored") needs the main target hit by the attack itself and the adjacent units by the splash.
- The splash's damage is `OverrideRanged` (the Mortar's ranged attack against each unit's attributes, then that
  unit's interceptions and ranged armour) and marked as an area's; the search takes every unit of every player
  (friendly fire), on both levels.
- gameplay-systems.md's known gap applies: "attacks can't hit an area yet (the Mortar's shell would be one area
  hit)". Without it, Pyre with its cargo next to the target would be hit twice (the attack, then the splash through
  the cargo).

**Reload** (`Instant`, action phase) applies a `Wait` until the end of this action, whose next behaviour, an instant
buff, refills the shells with a `Reload` effect. The instant takes the ability action, so the Mortar neither attacks
nor moves after it, nor uses it after moving more than a tile (the action economy). But **`Reload` isn't implemented**
(`EffectChain.CreateEffect` has no case).

**Piercing Blast** (`Passive`, on birth) applies a buff lasting until death with an `AttackModification` of the
ranged attack carrying `IgnoreArmour` (no change of amount). But **no rule reads an attack modification's flags**: the
modification is kept (`AttackStat.Modifications`), and the armour applies.

## Design

### 1. Being attacked as a trigger; Critical Mark (core, data)

- **`EntityIsAttacked`:** a behaviour's trigger fires when its owner is attacked: a melee or ranged attack aimed at it
  (`Combat.Apply`, on every peer as the attack applies, no game event), once the hit landed (on it and on those sharing
  its damage), unless the owner is being destroyed. Its validators look at the attacker (the event's subject, as
  `EntityLeftTile` gives its tile). A hit shared through a body, a splash and an ability's damage are no attack on it
  (abilities decided already: gameplay-systems.md; the rest is decision 2).
- **`TargetIsDifferentTypeThanOrigin`:** every target is an entity of another blueprint than the chain's origin (for
  the mark: the attacker isn't a Marksman, this one or another).
- **A validator's filters:** its conditions look only at the targets its filters accept, judged from the initiator and
  player the validation was given (for a behaviour's trigger: its owner and its owner's player), and a validator whose
  filters leave no target fails.
- **Data:** Critical Mark on the Marksman; the mark's damage without filters (the mark is only put on enemy units).
- **How a mark goes:** the Marksman's ranged hit marks the enemy unit it hits (requested before the attack, as on-hit
  effects are), until the end of the next action phase, renewed by its next hit. Another kind of unit attacking the
  marked unit from its enemies' side (decision 2), melee or ranged, hits it; then the mark deals 5 melee damage (the
  Marksman's, minus melee armour; shared through a body as any single hit) and is gone. A hit that kills it ends it
  with nothing more. A silenced Marksman marks nothing; its marks stay and are consumed as usual.
- **Preview** (decision 3): an attack that would consume a mark shows its extra damage with the hit, the trigger's
  conditional damage simulated as the attacker's on-hit damage is (`Actor.SimulateOnHitDamage`).
- **Visuals** (decision 6): icons; the marked unit tinted while marked (`BehaviourVisual.Mark`, no new asset).

### 2. Ammunition and Reload (core, data, engine, runner)

- **`Ammunition`** (core behaviour): its amount starts full. An attack of its types needs at least what a hit uses;
  with less, its actor has no attack action of that type: the action economy knows the attack types out of
  ammunition, set from the actor's behaviours as `AttacksDisabled` is from its flags, so the attack overlay, the
  available actions, `LocalPlayer.LegalAttacks`, the "nothing to do" skip and the bots follow, and a request is refused
  with the reason. When its owner's attack of its types applies (every peer, no game event), it loses what a hit uses,
  then its on-hit effects run on the target, continuing its chain, initiated by its owner (the damage is the Mortar's),
  after the attack's own hit unless `ApplyOriginalAttackToTarget` is off. Several ammunitions on one actor: each must
  allow the attack, and each is used.
- **The shell is one area hit:** the area damage its on-hit effects deal skips the actors the attack's hit reached
  (the target and those sharing its damage), so Pyre with its cargo next to the target, or a body, is hurt once.
- **Order within an attack** (every peer, one event): the attack's hit, then what the attacker's ammunition sets off,
  then the attacked unit's reactions (a mark); the attacker's on-hit passives came before, as their own events.
- **`Reload`** (core effect): its target's ammunition of the blueprint it names gets back what a reload recovers, up to
  its maximum (nothing in a dry run). At full it changes nothing (decision 4).
- **Data** (decision 1): the original attack on (the type's default), the search aimed at the entity (around the target,
  its centre ignored as now), "full Ranged Damage" as the data has it (`OverrideRanged`); Deadly Ammunition and Reload
  on the Mortar; a Mortar among the UEE's starting entities (decision 5).
- **How a shell goes:** the Mortar aims its ranged attack at a unit 2 to 5 tiles away. The target takes the attack (its
  ranged armour applies), and every unit of any player next to it (corners included, both levels) takes the Mortar's
  ranged damage against its own attributes, minus its own ranged armour, each once; a shell less. With none left the
  Mortar has no ranged attack (its melee one stays). Reloading is its action: the shells are back when that action
  ends, not before.
- **Silenced:** its ammunition and shells go on (a behaviour applied at birth: silencing stops abilities, not what
  they started), and it can't Reload.
- **Engine:** the panel shows the shells left: the ammunition's box has the amount in its counter and its description
  says how many of how many (an `AmmunitionNode`, a behaviour view with a description of its own, as `IncomeNode`).
- **Preview** (decision 3): the Mortar's attack preview lists every unit the shell would hurt (its on-hit effects run
  as a dry run, as an aimed ability's preview: `EffectChain.DryRun`), shown as the labels over the other actors
  (`EntityOverlay`, as shared damage is shown today).
- **Snapshot:** records each ammunition's amount, so peers parting on it are caught at the sync points.
- **Bots:** no new ability type or command (Reload is an instant, the shell an attack). A contract: an accepted attack
  of an actor with ammunition uses it, on every peer. `BotChecks`: an amount stays within 0 and its maximum, and an
  actor without enough has no attack action of its types.
- **Saves:** no event changes shape (no version bump); no smoke save has a Mortar.

### 3. Piercing Blast (core, data)

- An attack whose modifications carry `IgnoreArmour` ignores its target's armour against it: its own hit
  (`Actor.GetAttackDamage`) and the preview of it. Not the damage of what the attack sets off (each damage effect's own
  `IgnoresArmour` decides), so with a shell only the main target's ranged armour goes, as the description says.
- **Data:** Piercing Blast on the Mortar. Without research played, every Mortar has it from birth; with it, a Mortar
  born before Explosive Shrapnel gets it when its player does (`Passive.OnResearchGained`).

### What still works when only the data changes (rule 6)

- being attacked for any behaviour, by any attack type, validated on the attacker with any condition and filters;
- `TargetIsDifferentTypeThanOrigin` for any target and origin; a validator's filters on any validator;
- any ammunition: any amount, attack types (melee too), use per hit, refill, on-hit effects (searches, damage,
  behaviours), with or without the attack's own hit, several on one actor; a reload of any ammunition it names;
- the one area hit for any on-hit effects and any damage sharing (bodies, what stands for an actor);
- an attack ignoring armour for any attack type, from any buff;
- previews of any ammunition's on-hit effects and any being-attacked reaction.

No shortcut is planned.

### Considered and not chosen

- **The data as written** (the target spared, only the units next to it hit): it contradicts both descriptions.
- **The splash as the attack itself** (the original attack off, the search taking the target too): the main target
  couldn't be told apart for Piercing Blast.
- **The ammunition's on-hit effects requested by its owner's peer**, as a passive's are: a behaviour acts on every peer
  as its event applies, and the splash has to follow the attack's hit to be one area with it.
- **The ammunition checked only when an attack is requested:** the attack overlay and the available actions would
  still offer a ranged attack.
- **Shells as a resource** (as the Revelators' weapons): they are the unit's own, refilled by its own action.
- **The mark consumed by any hit reaching it** (a body's shared hit, a splash): an attack is what is aimed at a unit;
  the attacker's on-hit effects stay on the one hit too.
- **Today's attack preview** (the target and those sharing its damage only): the shell's other victims and the
  mark's damage would be unseen.

## Decisions to make

1. **The shell** (recommended): the main target takes the Mortar's attack; every unit next to it, of any player
   (friendly fire, as the data's filters say), on both levels, takes full ranged damage, each by its own ranged armour;
   each actor once. Data: the original attack on, the search aimed around the target.
2. **What consumes a mark** (recommended): a melee or ranged attack aimed at the marked unit by a unit of another kind
   than the Marksman, from the marked unit's enemies (the data's filters, judged from the marked unit's side: the same
   as "an ally of the Marksman" with two teams; with three or more, another enemy's attack would consume it too). Not a
   hit shared through a body, a splash or an ability.
3. **Previews** (recommended): the Mortar's attack preview shows every unit the shell would hurt, and an attack that
   would consume a mark shows its extra damage.
4. **Reload at full** (recommended): allowed, changing nothing (the data has no way to refuse it).
5. **Starting entities for testing** (recommended): a Mortar joins the UEE's (the Marksman is one already).
6. **Visuals:** icons from the concept art's icon sheets and the game's own icon files (`assets/icons/`), shown before
   committing; the marked unit tinted. The Mortar's four sprites: are they its shells (which shows which count)? A look
   following the shells needs a look per amount in the visual data (engine work, a step of its own); otherwise the
   panel's counter shows them.

## Open questions

1. **Names and messages:** proposed in each step's PR (the refusal "Out of ammunition.", the ammunition box's
   description), the user's to change.

## Steps (one PR each)

1. **Critical Mark** (core, data, visual data, smoke save). Design 1; decisions 2, 3, 6.
   - Core tests: a being-attacked trigger fires once its owner's hit landed, validated on the attacker, not for an
     ability's damage or a shared hit; `TargetIsDifferentTypeThanOrigin`; a validator's filters narrow what its
     conditions look at and fail it when nothing is left; the attack preview with a mark's damage.
   - Scenarios (I from I24):
     - a ranged hit marks an enemy unit, not an own unit or a structure, and a melee hit marks nothing, on every peer;
     - another kind of unit's melee or ranged attack consumes it: 5 melee damage after its hit, minus melee armour,
       dealt by the marker;
     - another marker's attack doesn't consume it, and the marker's own renews it;
     - an ability's damage and a hit shared through a body don't consume it;
     - unconsumed, it ends at the end of the next action phase;
     - a hit that kills the marked unit deals nothing more;
     - a silenced marker marks nothing, its marks still consumed;
     - a continued save.
   - Gameplay test blueprint: a spotter (a ranged unit marking the enemy units it hits; another kind's attack
     consumes the mark for extra melee damage).
   - Docs: the trigger, the condition and a validator's filters in gameplay-systems.md.
   - Icons; smoke save `critical-mark.save`; looked at in the game (the mark in the panel and on the unit, the preview,
     the damage).
2. **Deadly Ammunition and Reload** (core, data, engine, runner, visual data, smoke save). Design 2; decisions 1, 3, 4,
   5, 6.
   - Core tests: the ammunition's limit, use and on-hit effects, with and without the attack's own hit, two on one
     actor; the shell as one area hit; `Reload`; the action economy without ammunition; the snapshot. Content checks:
     a reload names an ammunition; an ammunition uses at most what it holds.
   - Scenarios (G from G10, H from H34):
     - two ranged attacks use both shells; a third is refused with the reason, no ranged attack action left, the melee
       one still there, on every peer;
     - a shell hurts the target by its ranged armour and every unit next to it, of any player, on both levels, each by
       its own; a body, or a hauler with its cart, next to the target is hurt once;
     - a seized Mortar without shells must melee, its action skipped without a target;
     - Reload: the shells are back at the end of the action, not before, no move or attack after it; at full, nothing
       changes;
     - a shell's hit on a marked unit consumes the mark, its splash doesn't;
     - a continued save keeps the shells.
   - Gameplay test blueprint: a grenadier (two shells, a splash next to its target, a reload).
   - Bots: the contract and the `BotChecks` invariants.
   - Docs: `Ammunition` and `Reload` implemented (gameplay-systems.md's tables), the known gap of an attack hitting an
     area closed.
   - Icons; smoke save `deadly-ammunition.save`; looked at in the game (the counter, the refusal, the splash's preview
     and damage, the reload).
3. **Piercing Blast** (core, data, visual data, smoke save). Design 3.
   - Core tests: an attack with `IgnoreArmour` ignores its target's armour against it, its preview too, and not the
     damage of what it sets off.
   - Scenarios (G):
     - with Piercing Blast the shell's target takes the attack without its ranged armour, the units next to it with
       theirs, and without it every armour applies;
     - researched while a Mortar lives, the Mortar gets it then;
     - a continued save.
   - Gameplay test blueprint: the grenadier's armour-piercing shells (a research-gated buff).
   - Icons; smoke save `piercing-blast.save`; looked at in the game (the damage and its preview).
4. **The hard-coded solutions review** (always before the clean-up, `/implementation-plan`): the whole change read
   against rule 6. Above all:
   - the trigger, the condition and the filters for any content;
   - the ammunition for any attack type, amount and on-hit effects;
   - the one area hit for any damage sharing;
   - the armour flag for any attack;
   - no code naming the Marksman's or the Mortar's content.
5. **The clean-up** (always last, `/implementation-plan`): what lasts moves into the permanent docs, the plan is
   deleted, the context files are trimmed.
