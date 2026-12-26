# Plan: the UEE's Marksman and Mortar abilities

Status: **agreed with the user (2026-12-25 and 2026-12-26); steps 1 to 5 merged (#222, #225, #226, #228, #229), the
clean-up to do. The Hawk plan ([hawk-plan.md](hawk-plan.md)) builds on this one.**

## Goal

Every ability of the UEE's Marksman and Mortar does what its description says (towards the Trello milestone "All
content for UEE"), on every peer, in saves and replays, played by the bots, covered by runner scenarios:

1. **Critical Mark** (Marksman, passive): each ranged attack marks the target unit; when a friendly non-Marksman unit
   attacks the marked unit, the mark is consumed and the unit takes 5 melee damage. The mark lasts until the end of the
   next action phase.
2. **Deadly Ammunition** (Mortar, passive): each ranged attack uses 1 of 2 shells, no ranged attack without one, and
   each ranged attack deals full ranged damage to every unit adjacent to the target: one area hit with the attack,
   each actor hurt once. The Mortar's sprites show its shells.
3. **Reload** (Mortar, action-phase instant): the Mortar spends its action reloading to two shells.
4. **Piercing Blast** (Mortar, passive, research Explosive Shrapnel): the main target's ranged armour is ignored when
   attacking with Deadly Ammunition.

Built generic (rule 6): being attacked as a trigger, validated on the attacker; a validator's filters; a behaviour
limiting its actor's attacks by ammunition and adding effects to them, as one area hit with the attack; a reload of a
named ammunition; an attack ignoring armour; attack previews showing what an attack sets off; a behaviour's look by its
count (its stacks, an ammunition's amount).

Not in it: the UEE structures behind the units' training and the research (the Military Base's Train, the Armoury's
Research: "Later"), the Hawk's Leadership (a ranged unit's +1 distance: the Hawk plan), the units' empty descriptions
(the user's to write).

## Based on the open PRs

- **All merged into `main`** (2026-12-26): the chain, #219, this plan (#221) and step 1 (#222), so step 2 branches from
  `main`, and each later step from the previous one's branch while its PR is open.
- **The Horrior and Surfer chain** (#211 the plan, #213 to #218 its steps, each on the previous one, and #220 its
  clean-up, docs only: it deletes that plan and its CLAUDE.md row, next to this plan's, a trivial conflict). What this
  plan uses from it:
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
- **`main` moved on:** since the Revelators PRs were merged into `main` (2026-12-25), the chain's PRs (#213 to #220)
  and the plan's (#221) conflict with it in `TriggerHandler.cs`, the behaviour scenarios and the test blueprint. #219
  has `main` in it, so a step's branch, merging #219 in, has it too (step 1 resolved those conflicts, both sides kept)
  and merges cleanly; merging a step's PR merges everything under it.
- **Branching:** this plan's branch starts from #218's. Step 1 branches from #220's (the chain's tip), with #219 merged
  in if still open. Each later step branches from the previous one's branch. PRs go against `main` with "Depends on
  #n (merge in order)".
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
| The Mortar's sprites | Four (`mortar 0` to `mortar 3 indexed 1x1.png`), drawn for three shells: the glow at the launcher's tip shrinks from `mortar 0` to none at `mortar 3`; the game draws `mortar 0` |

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
- **Visuals** (decision 6): icons; while marked, the unit shows a red crosshair over it, no tint (`BehaviourVisual.Mark`
  with an overlay, as Wondrous Goo's drips; a new sprite, shown before committing).

### 2. Ammunition and Reload (core, data, engine, runner)

- **`Ammunition`** (core behaviour): its amount starts full. An attack of its types needs at least what a hit uses;
  with less, its actor has no attack action of that type: the action economy knows the attack types out of
  ammunition, set from the actor's behaviours as `AttacksDisabled` is from its flags, so the attack overlay, the
  available actions, `LocalPlayer.LegalAttacks`, the "nothing to do" skip and the bots follow, and a request is refused
  with the reason. When its owner's attack of its types applies (every peer, no game event), it loses what a hit uses,
  then its on-hit effects run on the target, continuing its chain, initiated by its owner (the damage is the Mortar's),
  after the attack's own hit unless `ApplyOriginalAttackToTarget` is off. Several ammunitions on one actor: each must
  allow the attack, and each is used.
- **The shell is one area hit** (decision 1): the attack's own hit is the area's hit on its target. The actors that hit
  reached (the target and those sharing its damage) count as reached for the area damage the ammunition's effects deal
  (an area's damage hurts each actor once: `Data.Damage.AreaOfEffect`, `Search.ExecuteOn`), so every actor is hurt
  once, whatever its size: a 2×2 target, Pyre with its cargo next to the target, a body. A single hit (not an area's)
  among those effects still hurts the target (e.g. an ammunition adding damage to each hit).
- **Order within an attack** (every peer, one event): the attack's hit, then what the attacker's ammunition sets off,
  then the attacked unit's reactions (a mark); the attacker's on-hit passives came before, as their own events.
- **`Reload`** (core effect): its target's ammunition of the blueprint it names gets back what a reload recovers, up to
  its maximum (nothing in a dry run). At full it changes nothing (decision 4).
- **Data** (decision 1): the original attack on (the type's default); the search aimed at the target entity with
  nothing ignored (ignore radius -1: the target's tiles and every tile next to them, the circle being drawn from each
  of its tiles, `ShapeExtensions`); "full Ranged Damage" as the data has it (`OverrideRanged`); Deadly Ammunition and
  Reload on the Mortar; a Mortar among the UEE's starting entities (decision 5).
- **How a shell goes:** the Mortar aims its ranged attack at a unit or a structure 2 to 5 tiles away. The target takes
  the attack (its ranged armour applies; a structure too, the Mortar's bonus being against Armoured), and every other
  unit of any player on its tiles or next to them (corners included, both levels) takes the Mortar's ranged damage
  against its own attributes, minus its own ranged armour; each actor once; a shell less. With none left the Mortar has
  no ranged attack (its melee one stays). Reloading is its action: the shells are back when that action ends, not
  before.
- **Heights:** what stands above or below the target (on its tiles, on the other level: units standing on a structure
  it hits, a unit under or over a unit it hits) is next to it, as are both levels of the tiles around: the map has two
  levels, so next in height is both (decided). Only the target itself is the attack's; the rest is the splash's.
- **Silenced:** its ammunition and shells go on (a behaviour applied at birth: silencing stops abilities, not what
  they started), and it can't Reload.
- **A behaviour's count** (core): its stacks, an ammunition's amount, told when it changes; its box's counter shows it
  (stacks when more than one, an amount always). Design 3's looks follow it too.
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

### 3. A behaviour's look by its count (visual data, engine)

- A behaviour's visual can give its entity a look while it lasts (`BehaviourVisual.EntityLook`, as the Parasite's
  clinging look); with several, the latest one's shows. Extended (decision 6): looks by the behaviour's count
  (`EntityLooksByCount`: each from a count up, with its back side), the count of design 2 (its stacks, an
  ammunition's amount). The latest behaviour giving a look still shows, the one for its current count, changing as the
  count does (a stack added or gone, a shell used or reloaded); below its lowest count, its `EntityLook` or the
  entity's own.
- **Data** (decision 6): the Mortar's ammunition: no shell `mortar 3`, one `mortar 2`, from two (full) `mortar 0`;
  `mortar 1` (drawn for two of three shells) unused. The Mortar's own look (buttons, boxes) stays `mortar 0`.

### 4. Piercing Blast (core, data)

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
- the one area hit for any on-hit effects, any target size and any damage sharing (bodies, what stands for an actor),
  a single hit among them still hurting the target;
- an attack ignoring armour for any attack type, from any buff;
- previews of any ammunition's on-hit effects and any being-attacked reaction;
- a look by count for any behaviour that stacks or holds an amount, any counts and looks, back sides; a count past the
  highest takes the highest's look.

No shortcut is planned.

### Considered and not chosen

- **The data as written** (the target spared, only the units next to it hit): it contradicts both descriptions.
- **The splash as the attack itself** (the original attack off, the search taking the target too; the user's proposal
  on 2026-12-25): one search and one damage would hurt each actor once by themselves, but a shell aimed at a structure
  would leave it unharmed (the splash takes units, as "all adjacent units" says, and no filter names the attack's
  target), and Piercing Blast's main target would have to be singled out within the splash.
- **The ammunition's on-hit effects requested by its owner's peer**, as a passive's are: a behaviour acts on every peer
  as its event applies, and the splash has to follow the attack's hit to be one area with it.
- **The ammunition checked only when an attack is requested:** the attack overlay and the available actions would
  still offer a ranged attack.
- **Shells as a resource** (as the Revelators' weapons): they are the unit's own, refilled by its own action.
- **The mark consumed by any hit reaching it** (a body's shared hit, a splash): an attack is what is aimed at a unit;
  the attacker's on-hit effects stay on the one hit too.
- **Today's attack preview** (the target and those sharing its damage only): the shell's other victims and the
  mark's damage would be unseen.
- **The target's tiles left out of the area** (the data's ignore radius 0, which leaves out every tile of the target on
  both levels): what stands above or below the target would be spared while the other level next to it is hit.
- **A search height relative to the target's level** (its own and the next): with two levels it is both, as `All`; a
  map with more levels would need it.
- **Tinting the marked unit:** a crosshair says what the mark is (decision 6).
- **The shells shown only in the panel:** the Mortar's sprites were drawn for them (decision 6).

## Decisions

The user's answers of 2026-12-25 and 2026-12-26.

1. **The shell** (decided 2026-12-26, after the user asked how a 2×2 target avoids the attack and the splash both, and
   proposed the attack as the splash): the main target takes the Mortar's attack, and the attack's hit counts as the
   area's hit on it; the area is the target's tiles and every tile next to them, whatever the target's size, on both
   levels, so what stands above or below the target is hit too (intended, as units standing on a structure it hits);
   every other unit of any player in it (friendly fire, as the data's filters say) takes full ranged damage by its own
   ranged armour; each actor once (design 2). The attack as the splash: "Considered and not chosen".
2. **What consumes a mark** (decided): a melee or ranged attack aimed at the marked unit by a unit of another kind than
   the Marksman, from the marked unit's enemies (the data's filters, judged from the marked unit's side: the same as
   "an ally of the Marksman" with two teams; with three or more, another enemy's attack would consume it too). Not a
   hit shared through a body, a splash or an ability: to be watched in play, and easy to widen later.
3. **Previews** (decided): the Mortar's attack preview shows every unit the shell would hurt, and an attack that would
   consume a mark shows its extra damage.
4. **Reload at full** (decided): allowed, changing nothing.
5. **Starting entities for testing** (decided): a Mortar joins the UEE's (the Marksman is one already).
6. **Visuals** (decided): icons from the concept art's icon sheets and the game's own icon files (`assets/icons/`),
   shown before committing; the marked unit shows a red crosshair on it instead of a tint (design 1); the Mortar's
   sprites follow its shells, the look a behaviour gives its entity (the Parasite's) extended to looks by the
   behaviour's count (design 3). The sprites were drawn for three shells (2026-12-26): full `mortar 0`, one shell
   `mortar 2`, none `mortar 3`, `mortar 1` skipped.

## Open questions

1. **Names and messages:** proposed in each step's PR (the refusal "Out of ammunition.", the ammunition box's
   description), the user's to change.
2. **The shell's area while aiming:** the preview labels every unit it would hurt, on both levels (decision 3); should
   the area itself be drawn too (its tiles on both levels, as an ability's preview draws its areas)? Proposed: not
   unless the labels turn out not to be enough in play.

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
   - Icons and the crosshair sprite (shown before committing); smoke save `critical-mark.save`; looked at in the game
     (the mark in the panel, the crosshair on the unit, the preview, the damage).
   - **Done:** as designed, on #220's branch with #219 and this plan merged in (#219 met the chain in the event log,
     the trigger handler's summary, the scenarios and the test blueprint: both sides kept). The trigger is
     `Entity.Attacked`, raised by `Combat.Apply` once the hit landed unless it destroyed the target; a validator's
     filters apply to result validators too, and can't be judged without a player and a chain (the validator fails);
     the preview is `Entity.SimulateAttackedDamage` (with `Damage.DealtBy`, the actor a damage effect is dealt by). The
     user's picks (2026-12-26): the scope icon from the concept art's sheet 8 (for the ability and the mark's box) and
     the corner brackets as the crosshair, in the palette's reddest colour (it blends somewhat into rust-coloured
     units, e.g. the Big Bad Bull). Gameplay test blueprint: the spotter. Scenarios I24 (ten): a ranged hit marking an
     enemy unit, not a structure, nor a melee hit; another kind's melee or ranged attack consuming it, its damage after
     the hit, dealt by the spotter, as previewed; another spotter's hit not consuming it and a later hit renewing it;
     its end; an ability's damage and a hit shared through a body not consuming it; a hit killing the marked unit; a
     silenced spotter; a continued save. Core tests: a validator's filters, the condition, a trigger validated on the
     attacker. Smoke save `critical-mark.save`: a Marksman marking a Big Bad Bull, a Surfer's attack consuming the mark
     (looked at in the game: the brackets while marked, the mark's box, both gone with it). Fixed on the way:
     `Combat.Apply`'s summary was never closed.
2. **Deadly Ammunition and Reload** (core, data, engine, runner, visual data, smoke save). Design 2; decisions 1, 3, 4,
   5, 6; open question 2.
   - Core tests: the ammunition's limit, use and on-hit effects, with and without the attack's own hit, two on one
     actor; the shell as one area hit (a single hit among its effects still hurting the target); `Reload`; the action
     economy without ammunition; a behaviour's count; the snapshot. Content checks: a reload names an ammunition; an
     ammunition uses at most what it holds.
   - Scenarios (G from G10, H from H34):
     - two ranged attacks use both shells; a third is refused with the reason, no ranged attack action left, the melee
       one still there, on every peer;
     - a shell hurts the target by its ranged armour and every unit next to it, of any player, on both levels, each by
       its own; a 2×2 target, a body, or a hauler with its cart next to the target is hurt once;
     - a shell aimed at a structure hurts it, the units next to it and those standing on it; one aimed at a unit on
       high ground hurts the units next to it on both levels;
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
   - **Done:** on `main` after #222. `Ammunition` and `Reload` in the core, the action economy's attack types out of
     ammunition, the shell as one area hit (`EffectChain.ReachedByAttack`), a behaviour's count (`Behaviour.Count`,
     the box's counter, `AmmunitionNode`, the snapshot's format 4), the preview with the ammunition's dry run, the bots'
     contract and invariants. Data, beyond the plan: **the Reload applies its reload at once** and the wait is gone,
     because an action-phase instant executes as its action ends, after durations counted it, so "until the end of this
     action" ran to the end of the next one (confirmed by the user 2026-12-26; the engine alternative, counting an action's
     end for what its own ending applies, would change Cripple, Wondrous Goo and Degrading Carapace too); **the shell
     spares the Mortar itself** (it hit itself shooting a 3×3 target from 2 tiles: `Player` includes the initiator,
     unlike `FilterFlag.Self`'s summary). Fixed: an instant buff applied by an effect crashed the behaviour views
     (`Behaviours.OnBehaviourStarted`). Icons: falling shells (concept art sheet 8) and power cells (sheet 4), shown to
     the user. Gameplay test blueprint: the grenadier. Scenarios G10 (five) and H34 (three). Not covered: an ammunition
     without the attack's own hit (no content), a seized Mortar without shells, units standing on a shelled
     structure.
3. **The Mortar's look by its shells** (visual data, engine). Design 3; decision 6.
   - Tests: the look chosen for a count (from a count up; below the lowest, the behaviour's own look or the entity's;
     past the highest, the highest's), back sides.
   - Docs: `BehaviourVisual`'s summary; data-pipeline.md if it lists what a behaviour's visual can give.
   - Looked at in the game (on `deadly-ammunition.save`): the Mortar's sprite after each shell, empty, and after a
     reload, from both sides.
   - **Done:** depends on #225. `CountedLook` and `BehaviourVisual.EntityLooksByCount`, the look chosen by
     `BehaviourVisual.EntityLookAt(count)` (`GivesEntityLook`); the entity's behaviour views show the latest look-giving
     behaviour's look for its count and follow its `CountChanged`. Data: the Mortar's ammunition, `mortar 3` from 0,
     `mortar 2` from 1, `mortar 0` from 2. Tests: `BehaviourVisualTests`, every counted look's image checked by
     `RealVisualsTests`. Looked at in the game on `deadly-ammunition.save`: two shells, one, none, two after the
     reload (a unit is drawn from one side only: "from both sides" applies to structures, whose back side the counted
     looks carry).
4. **Piercing Blast** (core, data, visual data, smoke save). Design 4.
   - Core tests: an attack with `IgnoreArmour` ignores its target's armour against it, its preview too, and not the
     damage of what it sets off.
   - Scenarios (G):
     - with Piercing Blast the shell's target takes the attack without its ranged armour, the units next to it with
       theirs, and without it every armour applies;
     - researched while a Mortar lives, the Mortar gets it then;
     - a continued save.
   - Gameplay test blueprint: the grenadier's armour-piercing shells (a research-gated buff).
   - Icons; smoke save `piercing-blast.save`; looked at in the game (the damage and its preview).
   - **Done:** an `AttackModification`'s flags kept by `AttackStat` (temporary ones with the modification, those
     applied to the base value for good: Piercing Blast's buff is never restored, so its flag would otherwise be
     lost), `AttackStat.IgnoresArmour` read by the actor's attack damage (its hit and preview). Data: Piercing Blast on
     the Mortar. Tests: `IgnoreArmourTests` (temporary and base modifications, removal, the other attack type, on-hit
     damage keeping armour). Gameplay test blueprint: the grenadier's Shrapnel passive behind the Piercing research.
     Scenarios G11 (two: researched while the grenadier lives, then its shell's target without its ranged armour and
     the units next to it with theirs, as previewed; a continued save). Icon: a blast hole (concept art sheet 8; the cracked shield first tried is the Shields stat's icon).
     Smoke save `piercing-blast.save` (real content, research off). In the real content every shell kills here (the
     Revelators without population space take double damage), so the armour's difference shows in the scenarios and
     the core tests, not in the save's numbers.
5. **The hard-coded solutions review** (always before the clean-up, `/implementation-plan`): the whole change read
   against rule 6. Above all:
   - the trigger, the condition and the filters for any content;
   - the ammunition for any attack type, amount and on-hit effects;
   - the one area hit for any target size and damage sharing;
   - the armour flag for any attack;
   - the look by count for any behaviour, counts and looks;
   - no code naming the Marksman's or the Mortar's content.
   - **Done** (the diff from `main` before #222 to #228's merge: core, engine, runner, data, visual data). Found
     and fixed: an attacked unit's reaction was previewed only when its conditional effect was itself a damage effect
     (`Behaviour.SimulateAttackedDamage`); it now runs the reaction's conditional effects as a dry run, as the
     ammunition's preview does, so any chain counts (a search, a longer chain), with a test that failed on the old
     code (`AttackPreviewTests`); `Damage.DealtBy` private again (only that preview used it). Fixed on the way:
     `Actor.RefreshAmmunition` had been put between `OnModificationFlagsChanged` and its summary; two summaries
     rewrapped (`GameSnapshot`, `BotChecks`). Checked and kept: no code names the Marksman's or the Mortar's content;
     the trigger, `TargetIsDifferentTypeThanOrigin` and a validator's filters work for any entity, attack type and
     filters; the ammunition for any attack type (the action economy has the two there are), amount, use, refill and
     on-hit chain, several on one actor; a reload finds its ammunition by the id it names (checked against the content:
     `RealContentTests`); the one area hit for any target size and sharing (`EffectChain.ReachedByAttack`, the area's
     own bookkeeping); the armour flag for any attack type, from a temporary modification or the base value; the look
     by count for any behaviour's count, any counts, looks and back sides. Not part of this plan and kept: an
     attacker's on-hit passives are previewed only through their own damage effects
     (`Passive.GetValidOnHitDamageEffects`), the same shape as the reaction preview had; to be moved to a dry run when
     content needs it.
6. **The clean-up** (always last, `/implementation-plan`): what lasts moves into the permanent docs, the plan is
   deleted, the context files are trimmed.
