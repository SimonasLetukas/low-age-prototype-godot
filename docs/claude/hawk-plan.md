# Plan: the UEE's Hawk abilities

Status: **agreed with the user (2026-12-26); steps 1 and 2 done (their PRs). Builds on the Marksman and Mortar plan
([marksman-and-mortar-plan.md](marksman-and-mortar-plan.md)): what it depends on is under "Dependencies on the Marksman
and Mortar plan".**

## Goal

Every ability of the UEE's Hawk does what its description says (towards the Trello milestone "All content for UEE"), on
every peer, in saves and replays, played by the bots, covered by runner scenarios:

1. **Tactical Goggles** (passive): the Hawk has +3 vision.
2. **Leadership** (action-phase targeted ability, the Hawk's action): an adjacent own or allied ranged unit gains +1
   distance (its ranged attack reaches one tile farther), lost at the end of that unit's next action or as soon as the
   two are no longer adjacent.
3. **Health Kit** (passive, research MD Practice): at the start of each planning phase, every own or allied unit next
   to the Hawk heals 1.

Built generic (rule 6): a behaviour lost when whoever applied it is no longer adjacent to its owner
(`SourceIsNotAdjacent`: any behaviour, entities of any size, both levels); a targeted ability refusing an aim it would
do nothing to (decision 3); Health Kit as data of implemented types (a periodic search at each planning phase's start,
a `Heal`).

Not in it: the UEE structures behind the Hawk's training and its research (the Military Base's Train, the Armoury's
Research: "Later"), the Hawk's empty description (the user's to write), heals reaching an actor through what stands for
it (open question 3).

## Dependencies on the Marksman and Mortar plan

That plan is agreed; its steps 1 (Critical Mark, #222), 2 (Deadly Ammunition and Reload, #225), 3 (the Mortar's look
by its shells, #226), 4 (Piercing Blast, #228) and 5 (its review, #229) and everything they were based on are merged
into `main`; its step 6 (its clean-up) is to do.

- **In code: none.** No Hawk ability needs what that plan's remaining steps build (ammunition, a reload, a look by a
  behaviour's count, an attack ignoring armour), and none of them needs this plan's. Leadership's +1 distance is an
  `AttackModification` of the ranged attack's maximum distance, implemented (the High Ground Buff's); Piercing Blast's
  carries `IgnoreArmour` and no amount (`AttackModification`'s flags-only constructor adds 0 to the damage), so the two
  meet on the Mortar's ranged attack without touching each other, in either order.
- **In decisions:** "adjacent" here is that plan's "next to" (its decision 1, 2026-12-26): tiles touching, corners
  included, on both levels (decision 2 below).
- **In play** (scenarios once both are in):
  - a led Marksman marks from 8 tiles (Critical Mark, merged: covered in step 2 here); the Hawk's knife consumes a
    mark as any other kind's attack does (that plan's I24);
  - a led Mortar shells a target 6 tiles away, with its splash (that plan's step 2: covered in step 2 here when it
    comes after it, otherwise in the later of the two);
  - a Mortar out of shells can be led (it is a ranged unit) but has no ranged attack to use it with; a Reload is its
    action, so a lead given before it is lost unused at that action's end;
  - with Tactical Goggles the Hawk sees as far as a led Marksman reaches (8 tiles): a player's units shoot what that
    player sees.
- **In files** (merge order; conflicts only when worked on side by side): the UEE's starting entities (`Factions.cs`:
  that plan's step 2 adds a Mortar, this plan's step 1 a Hawk), the icon lists (`AbilityVisualsCollection.cs`,
  `BehaviourVisualsCollection.cs`: the Mortar's lines are next to the Hawk's), the gameplay test blueprint (its
  grenadier, this plan's captain), `BotChecks` (its ammunition invariants, this plan's adjacency one),
  gameplay-systems.md's tables and trigger list, CLAUDE.md's plan rows, `data.json` and `visual.json` (regenerated).
- **Order** (decision 7): this plan's steps follow that plan's clean-up (its step 6), each step branching from the
  previous one's, so each plan's review reads only its own change and that plan's lasting rules are in the permanent
  docs before this plan starts. Nothing in code waits for it: started earlier, a step branches from that plan's latest
  step's pushed branch and its PR says "Depends on #n".
- **Scenario numbers:** the next free ones in each section when a step starts. On `main` F31, I25, D11 and L10 are
  free; that plan's remaining steps use G (from G10) and H (from H34), so this plan stays out of G, and its one H
  scenario (decision 3) takes the next H after that plan's.

## Where things stand (on `main`, 2026-12-26)

| | State |
|---|---|
| Hawk | Among nobody's starting entities; its three abilities are commented out. 9 health, 5 shields, no armour, 8 movement, initiative 45, vision 5, a melee knife (3, +3 against Celestial); light, biological. Trained at the Military Base with the Celestium Core Upgrade; that Train is commented out. Drawn (`hawk indexed 1x1.png`) |
| MD Practice (Health Kit's research) | Researched at the Armoury (its Research is commented out), needing the Fusion Core Upgrade. So Health Kit is played only without research: the session option's default and the bot games' default |
| Icons | Placeholders for the three abilities and their four behaviours |

Found by reading the three abilities' data against the core's handlers (each effect, behaviour, trigger, flag and
modification they reach); the data's descriptions are taken as the rule.

**Tactical Goggles** (`Passive`, on birth) applies a buff lasting until death that adds 3 to the maximum vision. It
works as data: on-birth effects come after the base vision is restored at birth (`Actor.OnCompleted`), vision has no
current amount of its own (`Stat.CurrentAmount` is its maximum), and vision is seen anew from the stat as it is then
(when the action phase starts, after each action, along moves: `Vision`, `GameMap.AddVision`). The buff doesn't give
its change back (`restoreChangesOnEnd` off: the 3 go into the base), harmless for a buff lasting until death; kept.

**Leadership** (`Target`, action phase, adjacent) applies to an own or allied ranged unit a buff adding 1 to its ranged
attack's maximum distance (given back when it ends), until the end of its owner's next action
(`EndsAt.EndOf.This.Action` counts the owner's actions), removed by its trigger `SourceIsNotAdjacent`. What works: the
ability takes the Hawk's action (it counts as a ranged attack for the action economy: none after moving more than a
tile, no move or attack after it), the filters (`SpecificCombatAttribute` included), and whatever reads the attack's
maximum distance (the actor's reach, `LocalPlayer.LegalAttacks`, the panel, the snapshot). But:
- **Nothing ends it by distance:** `SourceIsNotAdjacent` has no case in the core `TriggerHandler` (data "silently doing
  nothing"), so the bonus stays until the led unit's next action ends, wherever the two are.
- **A misaimed use costs the action:** aimed at an entity its filters reject (an enemy, a melee unit, a structure), it
  is accepted and executes doing nothing, as every targeted ability does today: activation checks the effects'
  validators, not whether they find anything, though the abilities diagram has "Effect Validators & Filters Pass" among
  a target ability's activation checks.
- The data summaries of `Buff.ModificationFlags` and `Buff.RestoreChangesOnEnd` say a buff removed by its trigger keeps
  them; the core gives them back however it stops (`Behaviour.Withdraw`): stale summaries.

**Health Kit** (`Passive`, research MD Practice, on birth) applies a buff on the Hawk until the start of the next
planning phase whose final effects search the units next to it (own and allied, on the highest tile of each position)
to apply an instant buff adding 1 to their current health, then apply the buff again (stacking allowed, which the data
says is "only needed because final effects happen right before this behaviour is destroyed"; the core no longer needs
it: `Behaviour.IsEnding`). It heals at each planning phase's start, but not only as described:
- **A dying Hawk heals:** a buff's final effects also run as its owner is destroyed (`Buff.End`, as the data's summary
  of `FinalEffects` says), so the Hawk's death heals its neighbours once more, during the action phase.
- **Not a heal:** a stat change, not a `Heal`, so a crippled unit (`CannotBeHealed`) is healed and nothing announces it
  (`Actor.Healed`: the event log, the metrics), unlike the Obelisk's Celestium Discharge and the Leader's One For All
  (decided for the Obelisk: a crippled unit isn't healed).
- **Silenced, it goes on** (the buff renews itself without the passive), and the Hawk carries a box counting down to the
  next planning phase.
- **One level:** `HighestPossible` misses a unit on the level below another (in a gate's passage under a unit on the
  gate).
- The core has what the description needs: a passive's periodic search at each planning phase's start
  (`SearchTriggerFlag.AppliedOnPlanningPhaseStart`, `Passive.OnPhaseStarted`; the Power Pole's Excess Distribution's
  data has that shape), gated by research as any passive's activation is (`Passive.ValidateActivation`), and `Heal`.

## Design

### 1. Tactical Goggles (data, visual data)

- **Data:** Tactical Goggles on the Hawk; a Hawk among the UEE's starting entities (decision 5).
- **How it goes:** from birth the Hawk's vision is 8 (9 on high ground, the High Ground Buff's +1 on top), used from the
  next time vision is seen anew: the fog's reach (no panel shows vision); the panel shows the buff's box.
- **Silenced or fully disabled:** the buff stays (silencing stops abilities, not what they started).

### 2. Leadership: a behaviour lost when its source is no longer adjacent (core, data, visual data, runner)

- **`SourceIsNotAdjacent`** (core trigger): fires when the behaviour's source (whoever applied it:
  `Behaviour.Applied`) is no longer adjacent to its owner. Adjacent (decision 2): their tiles, or those of what stands
  for either (`Entity.AimedAt`: Pyre's cargo is Pyre for all purposes, decided), touch, corners included, on either
  level (a circle of radius 1 around either's footprint, `ShapeExtensions`); a source no longer on the map (destroyed,
  replaced) is not adjacent (decision 4). Looked at once every applied event is over, as the high ground is
  (`HighGroundCollisions`, `Game.Apply`): on every peer in the same order (by the owners' instance ids), also while a
  save loads, never in a dry run. So however the two came apart (a move or a part of one, being carried, a push, a
  teleport, a replacement, a death) the bonus is gone before the next event, e.g. the led unit's attack. Validators as
  any trigger's; a behaviour without a source (added on build) never fires it.
- **The refusal** (decision 3): an ability aimed at an entity is refused when none of its effects would find a target
  there (their filters reject it), checked when activated and again when executed, as the effects' validators are: the
  Hawk keeps its action and the player is told why. "None of its effects", not its first: the Engineer's Repair has one
  effect per kind of target.
- **How a lead goes:** in its action the Hawk (having moved at most a tile) aims Leadership at an adjacent own or allied
  ranged unit, spending its action. That unit's ranged attack reaches one tile farther (its reach overlay, its legal
  attacks, the panel), on top of the high ground's +1; the bonus ends at the end of its next action (later in this
  action phase, or in the next one when it has acted already), or as soon as they are no longer adjacent: it stepped,
  was pushed or carried away, the Hawk moved away or died. Moving while staying adjacent keeps it. A second Hawk's lead
  adds nothing (open question 2). A silenced Hawk can't lead; a led unit keeps its bonus when its Hawk is silenced.
- **Data:** Leadership on the Hawk; the summaries of `Buff.ModificationFlags` and `RestoreChangesOnEnd` (given back
  however the buff stops).
- **Visuals** (decision 6): icons; no overlay on a led unit (its box and its reach say it).
- **Bots:** no new ability type or command (a targeted ability, which the bots use already). `BotChecks`: once an event
  is applied, no behaviour lost when its source is no longer adjacent is on an owner its source isn't adjacent to. If
  the report shows the bots rarely lead (they aim targeted abilities at random seen entities), a weight aiming them at
  entities in reach, as `TargetTileInReach` does for tiles.
- **Saves:** no event changes shape (no version bump); no smoke save has a Hawk. The snapshot has the attacks'
  distances and the behaviours, so peers parting on a lead are caught at the sync points.

### 3. Health Kit: a heal around at each planning phase's start (data, visual data)

- **Data** (decision 1): Health Kit is a passive whose periodic search (the units next to the Hawk, own and allied, on
  both levels: decision 2) runs at each planning phase's start (`AppliedOnPlanningPhaseStart`) and heals each by 1 (a
  `Heal`). Its buff renewing itself, the instant heal buff, their effects and their visuals go. Health Kit on the Hawk.
- **How it goes:** at the start of each planning phase every own or allied unit next to the Hawk heals 1, up to its
  maximum (the Hawk itself only next to another Hawk); a crippled unit isn't healed; each heal is in the event log.
  Silenced or fully disabled, the Hawk heals nobody (a disabled passive), and its death heals nobody. With research
  played: nothing until its player has MD Practice, then from the next planning phase's start (research completes as a
  planning phase ends).
- **Visuals:** icons (the ability's; the buffs and their boxes are gone).
- **Bots:** nothing new (a passive of implemented types).

### What still works when only the data changes (rule 6)

- `SourceIsNotAdjacent` for any behaviour, owner and source (units, structures, doodads, of any size, what stands for
  them), however they come apart, with any validators, alongside any other trigger or duration;
- the refusal for any targeted ability aimed at an entity, with any number of effects and any filters;
- a vision or distance change of any amount and duration, from any buff;
- Health Kit's shape for any area, height, filters, heal, phase and research.

No shortcut is planned.

### Considered and not chosen

- **Health Kit as written:** the heal at the Hawk's death, crippled units healed, heals unannounced, healing on while
  silenced.
- **A buff's final effects skipped at its owner's death** when its duration isn't death: it would change every buff
  (the data defines final effects as running before the entity is destroyed), for what a periodic search does already.
- **The periodic search with the data's instant heal buff:** crippled units healed, heals unannounced.
- **`SourceIsNotAdjacent` looked at on each move as it happens** (as auras are): more hooks (moves, pushes at once,
  teleports, deaths, replacements) for no difference here: nothing uses the bonus within the event that parted them.
- **Looking at adjacency only when the led unit attacks:** the panel and the reach would show a bonus it no longer has.
- **Leadership as an aura of the Hawk:** the data makes it a choice of one unit, costing the Hawk's action, ending with
  that unit's next action.
- **One review and one clean-up for both plans** (this plan's steps before that plan's step 5): two PRs fewer, but
  that plan's review would wait for this plan's steps, and its lasting rules for this plan's clean-up.

## Decisions (agreed with the user, 2026-12-26)

1. **Health Kit's shape** (decided): a periodic search at each planning phase's start healing 1 (`Heal`) instead of the
   buff renewing itself (design 3): no heal at the Hawk's death, crippled units not healed, heals announced, nothing
   while silenced.
2. **Adjacent** (decided): tiles touching, corners included, on both levels, as that plan's shell (its decision 1):
   Leadership's target area goes by positions already and its loss is designed so; Health Kit's search goes from
   `HighestPossible` to `All`.
3. **A misaimed targeted ability** (decided): refused with the reason when none of its effects would find a target
   there, for every targeted ability aimed at an entity (design 2). Otherwise: accepted, doing nothing, as today.
4. **The Hawk's death** (decided): it ends its leads (no longer on the map, so not adjacent). Otherwise: a lead lasts
   to the end of the led unit's next action.
5. **Starting entities for testing** (decided): a Hawk joins the UEE's.
6. **Visuals** (decided): icons from the concept art's icon sheets and `assets/icons/`, shown before committing; no
   overlay on a led unit.
7. **Order** (decided): after that plan's clean-up ("Dependencies on the Marksman and Mortar plan"); the user had step 1
   start right away (2026-12-26), from this plan's branch, before that plan's step 2.

## Open questions

1. **Names and messages:** proposed in each step's PR (the refusal's message), the user's to change.
2. **A second Hawk's lead:** the buff neither stacks nor renews, so a second lead on a led unit changes nothing and the
   bonus stays with the first Hawk's adjacency. Proposed: as the data says (`canResetDuration` would renew its
   duration, the first Hawk still its source).
3. **Heals through what stands for an actor** (an allied Pyre next to the Hawk only by its cargo): `Heal` skips doodads
   (the Obelisk's discharge too), so it isn't healed. Proposed: registered as a known gap (it needs a UEE player allied
   with a Revelators one), unless wanted in step 3.

## Steps (one PR each)

1. **Tactical Goggles; the Hawk in play** (data, visual data, smoke save). Design 1; decisions 5, 6.
   - Scenarios (F31): a unit with the goggles' buff sees that much farther (an enemy just within seen, one beyond not),
     one tile more on high ground; a continued save.
   - Gameplay test blueprint: the captain (an on-birth buff adding vision until death).
   - Icons (shown before committing); smoke save `tactical-goggles.save`; looked at in the game (the fog's reach, the
     buff's box).
   - Bots: the report read with a Hawk among the UEE's starting entities (what it exposes is a real bug).
   - **Done:** as designed, the real content needing nothing more. The test content didn't: `TestContent.Unit` gave its
     units vision with a current amount (no real actor's vision has one), so a change of its maximum didn't change how
     far they saw; it has none now, as the real content (no scenario relied on it). Gameplay test blueprint: the
     captain (its Lookout, a Watchful buff of +3 vision). Scenarios F31: the captain seeing 6 tiles (a fighter at 6
     seen, one at 7 not) on every peer, in a continued game too; 7 on high ground. Smoke save `tactical-goggles.save`:
     the Hawk walking to 6–9 tiles from the Revelators' Leader, Gorger, Pyre and Big Bad Bull, seeing them. Looked at
     in the game: the fog's edge 8 tiles from the Hawk, the goggles icon on its ability and on the buff's box. The
     user's pick (2026-12-26): the goggles face from the concept art's sheet 4.
2. **Leadership** (core, data, visual data, runner, smoke save). Design 2; decisions 2, 3, 4, 6.
   - Core tests: `SourceIsNotAdjacent` after a move, a push, a teleport, the source's death, not while adjacent
     (corners, the other level, a larger owner, what stands for one), never in a dry run; the refusal (an effect
     rejecting, one of two finding).
   - Scenarios (I25):
     - a led unit reaches one tile farther in its next action, then not, on every peer; having acted, in the next
       action phase;
     - lost when it steps away, is pushed or carried away, when the leader moves away or dies, before its attack; kept
       when it moves staying adjacent;
     - the leader's action spent (no move or attack after it, no lead after moving more than a tile);
     - a silenced leader can't lead, a led unit keeps its bonus; a second lead changes nothing;
     - a led spotter marks one tile farther; a led grenadier's shell reaches one tile farther, its splash around it
       (once that plan's step 2 is in);
     - a continued save.
   - Scenario (H, the next after that plan's): a targeted ability aimed at an entity none of its effects finds is
     refused with the reason, its owner's action kept; one with an effect that finds it isn't.
   - Gameplay test blueprint: the captain leads (an action-phase targeted ability on an adjacent own or allied ranged
     unit: +1 reach until the end of its next action, lost when they are no longer adjacent).
   - Bots: the `BotChecks` invariant (and the weight, if the report needs it).
   - Docs: the trigger (gameplay-systems.md's Logic list), the refusal (its Abilities section), the two summaries; the
     abilities diagram's target activation checks, if they differ.
   - Icons; smoke save `leadership.save`; looked at in the game (the led unit's reach one tile farther, its box, both
     gone when they part, the refusal's message).
   - **Done**, with the user's correction (2026-12-26): nothing about adjacency in code. The data says it: Leadership's
     buff has a `GameEventApplied` trigger (a new generic event: looked at once every applied event is over, by the
     game rule `GameEventTriggers` in `Game.Apply` after the high ground; fires when its validators pass, once each time
     they come to pass) with a `ResultValidator` (`NoActorTargetsFound`) whose search, `LeadershipSourceSearch`, looks
     in a circle of radius 1 around the led unit on both levels for the `Source` (the same shape as the Ballista's Aim
     Buff). For that, a trigger's result search runs from the behaviour's owner (its `Self`, as its behaviour
     conditions already did; `EffectChain.SearchResult`), its source whoever applied the behaviour. The data's
     `SourceIsNotAdjacent` is gone (nothing else used it). The refusal is `AbilityValidator.EffectsFindTargets` ("Not a
     valid target for this ability."), at activation and execution; I6 asserted the old rule (a hex on an own unit
     accepted, doing nothing) and now asserts the refusal. Test content: `TestContent.Unit` takes attributes, the
     archer, spotter and grenadier are Ranged (every real ranged unit is). Gameplay test blueprint: the captain inspires
     (Inspire, the Inspired buff, its source search). Scenarios I25 (seven): the reach one tile farther in its next
     action then not, on every peer, in a continued game; led after its action, a spotter marking from there in the
     next action phase; kept moving alongside, lost stepping away; lost when the leader is smitten; a silenced leader
     can't lead, its lead stays; a second lead changes nothing (the first one's source stays); a led grenadier's shell
     one tile farther, splashing. H35: the refusal, its owner's action kept, the right aim accepted. Not in a scenario:
     a push, a carry, a teleport or the leader moving away part them the same way (the search looks at the state after
     every event, whatever moved them). Bots: a `BotChecks` invariant (no behaviour kept that its game-event trigger
     would remove), with its test; found on the way, `ScriptedBot` had no case for toggles (a recorded toggle was
     skipped in a replay), added. Icon: the pennant from the concept art's sheet 1 (the user's pick). Looked at in the
     game: the led Marksman's distance 8 (7 + 1) with its box and attack overlay, 7 and no box once it stepped away.
   - **Found, not fixed:** `ConditionFlag.NoActorTargetsFound` counts a doodad standing for an actor (Pyre's cargo) as
     no actor, though filters judge it as that actor: a Leadership-like source standing so, or the Camou's Silent
     Assassin near an allied Pyre's cargo, would be misjudged. Not reached by the real content's Leadership (a Hawk has
     nothing standing for it).
3. **Health Kit** (passive, research MD Practice): at the start of each planning phase, every own or allied unit next
   to the Hawk heals 1.

Built generic (rule 6): a behaviour lost when whoever applied it is no longer adjacent to its owner
(`SourceIsNotAdjacent`: any behaviour, entities of any size, both levels); a targeted ability refusing an aim it would
do nothing to (decision 3); Health Kit as data of implemented types (a periodic search at each planning phase's start,
a `Heal`).

Not in it: the UEE structures behind the Hawk's training and its research (the Military Base's Train, the Armoury's
Research: "Later"), the Hawk's empty description (the user's to write), heals reaching an actor through what stands for
it (open question 3).

## Dependencies on the Marksman and Mortar plan

That plan is agreed; its steps 1 (Critical Mark, #222), 2 (Deadly Ammunition and Reload, #225) and 3 (the Mortar's
look by its shells, #226) and everything they were based on are merged into `main`; its steps 4 (Piercing Blast), 5
(its review) and 6 (its clean-up) are to do.

- **In code: none.** No Hawk ability needs what that plan's remaining steps build (ammunition, a reload, a look by a
  behaviour's count, an attack ignoring armour), and none of them needs this plan's. Leadership's +1 distance is an
  `AttackModification` of the ranged attack's maximum distance, implemented (the High Ground Buff's); Piercing Blast's
  carries `IgnoreArmour` and no amount (`AttackModification`'s flags-only constructor adds 0 to the damage), so the two
  meet on the Mortar's ranged attack without touching each other, in either order.
- **In decisions:** "adjacent" here is that plan's "next to" (its decision 1, 2026-12-26): tiles touching, corners
  included, on both levels (decision 2 below).
- **In play** (scenarios once both are in):
  - a led Marksman marks from 8 tiles (Critical Mark, merged: covered in step 2 here); the Hawk's knife consumes a
    mark as any other kind's attack does (that plan's I24);
  - a led Mortar shells a target 6 tiles away, with its splash (that plan's step 2: covered in step 2 here when it
    comes after it, otherwise in the later of the two);
  - a Mortar out of shells can be led (it is a ranged unit) but has no ranged attack to use it with; a Reload is its
    action, so a lead given before it is lost unused at that action's end;
  - with Tactical Goggles the Hawk sees as far as a led Marksman reaches (8 tiles): a player's units shoot what that
    player sees.
- **In files** (merge order; conflicts only when worked on side by side): the UEE's starting entities (`Factions.cs`:
  that plan's step 2 adds a Mortar, this plan's step 1 a Hawk), the icon lists (`AbilityVisualsCollection.cs`,
  `BehaviourVisualsCollection.cs`: the Mortar's lines are next to the Hawk's), the gameplay test blueprint (its
  grenadier, this plan's captain), `BotChecks` (its ammunition invariants, this plan's adjacency one),
  gameplay-systems.md's tables and trigger list, CLAUDE.md's plan rows, `data.json` and `visual.json` (regenerated).
- **Order** (decision 7): this plan's steps follow that plan's clean-up (its step 6), each step branching from the
  previous one's, so each plan's review reads only its own change and that plan's lasting rules are in the permanent
  docs before this plan starts. Nothing in code waits for it: started earlier, a step branches from that plan's latest
  step's pushed branch and its PR says "Depends on #n".
- **Scenario numbers:** the next free ones in each section when a step starts. On `main` F31, I25, D11 and L10 are
  free; that plan's remaining steps use G (from G10) and H (from H34), so this plan stays out of G, and its one H
  scenario (decision 3) takes the next H after that plan's.

## Where things stand (on `main`, 2026-12-26)

| | State |
|---|---|
| Hawk | Among nobody's starting entities; its three abilities are commented out. 9 health, 5 shields, no armour, 8 movement, initiative 45, vision 5, a melee knife (3, +3 against Celestial); light, biological. Trained at the Military Base with the Celestium Core Upgrade; that Train is commented out. Drawn (`hawk indexed 1x1.png`) |
| MD Practice (Health Kit's research) | Researched at the Armoury (its Research is commented out), needing the Fusion Core Upgrade. So Health Kit is played only without research: the session option's default and the bot games' default |
| Icons | Placeholders for the three abilities and their four behaviours |

Found by reading the three abilities' data against the core's handlers (each effect, behaviour, trigger, flag and
modification they reach); the data's descriptions are taken as the rule.

**Tactical Goggles** (`Passive`, on birth) applies a buff lasting until death that adds 3 to the maximum vision. It
works as data: on-birth effects come after the base vision is restored at birth (`Actor.OnCompleted`), vision has no
current amount of its own (`Stat.CurrentAmount` is its maximum), and vision is seen anew from the stat as it is then
(when the action phase starts, after each action, along moves: `Vision`, `GameMap.AddVision`). The buff doesn't give
its change back (`restoreChangesOnEnd` off: the 3 go into the base), harmless for a buff lasting until death; kept.

**Leadership** (`Target`, action phase, adjacent) applies to an own or allied ranged unit a buff adding 1 to its ranged
attack's maximum distance (given back when it ends), until the end of its owner's next action
(`EndsAt.EndOf.This.Action` counts the owner's actions), removed by its trigger `SourceIsNotAdjacent`. What works: the
ability takes the Hawk's action (it counts as a ranged attack for the action economy: none after moving more than a
tile, no move or attack after it), the filters (`SpecificCombatAttribute` included), and whatever reads the attack's
maximum distance (the actor's reach, `LocalPlayer.LegalAttacks`, the panel, the snapshot). But:
- **Nothing ends it by distance:** `SourceIsNotAdjacent` has no case in the core `TriggerHandler` (data "silently doing
  nothing"), so the bonus stays until the led unit's next action ends, wherever the two are.
- **A misaimed use costs the action:** aimed at an entity its filters reject (an enemy, a melee unit, a structure), it
  is accepted and executes doing nothing, as every targeted ability does today: activation checks the effects'
  validators, not whether they find anything, though the abilities diagram has "Effect Validators & Filters Pass" among
  a target ability's activation checks.
- The data summaries of `Buff.ModificationFlags` and `Buff.RestoreChangesOnEnd` say a buff removed by its trigger keeps
  them; the core gives them back however it stops (`Behaviour.Withdraw`): stale summaries.

**Health Kit** (`Passive`, research MD Practice, on birth) applies a buff on the Hawk until the start of the next
planning phase whose final effects search the units next to it (own and allied, on the highest tile of each position)
to apply an instant buff adding 1 to their current health, then apply the buff again (stacking allowed, which the data
says is "only needed because final effects happen right before this behaviour is destroyed"; the core no longer needs
it: `Behaviour.IsEnding`). It heals at each planning phase's start, but not only as described:
- **A dying Hawk heals:** a buff's final effects also run as its owner is destroyed (`Buff.End`, as the data's summary
  of `FinalEffects` says), so the Hawk's death heals its neighbours once more, during the action phase.
- **Not a heal:** a stat change, not a `Heal`, so a crippled unit (`CannotBeHealed`) is healed and nothing announces it
  (`Actor.Healed`: the event log, the metrics), unlike the Obelisk's Celestium Discharge and the Leader's One For All
  (decided for the Obelisk: a crippled unit isn't healed).
- **Silenced, it goes on** (the buff renews itself without the passive), and the Hawk carries a box counting down to the
  next planning phase.
- **One level:** `HighestPossible` misses a unit on the level below another (in a gate's passage under a unit on the
  gate).
- The core has what the description needs: a passive's periodic search at each planning phase's start
  (`SearchTriggerFlag.AppliedOnPlanningPhaseStart`, `Passive.OnPhaseStarted`; the Power Pole's Excess Distribution's
  data has that shape), gated by research as any passive's activation is (`Passive.ValidateActivation`), and `Heal`.

## Design

### 1. Tactical Goggles (data, visual data)

- **Data:** Tactical Goggles on the Hawk; a Hawk among the UEE's starting entities (decision 5).
- **How it goes:** from birth the Hawk's vision is 8 (9 on high ground, the High Ground Buff's +1 on top), used from the
  next time vision is seen anew: the fog's reach (no panel shows vision); the panel shows the buff's box.
- **Silenced or fully disabled:** the buff stays (silencing stops abilities, not what they started).

### 2. Leadership: a behaviour lost when its source is no longer adjacent (core, data, visual data, runner)

- **`SourceIsNotAdjacent`** (core trigger): fires when the behaviour's source (whoever applied it:
  `Behaviour.Applied`) is no longer adjacent to its owner. Adjacent (decision 2): their tiles, or those of what stands
  for either (`Entity.AimedAt`: Pyre's cargo is Pyre for all purposes, decided), touch, corners included, on either
  level (a circle of radius 1 around either's footprint, `ShapeExtensions`); a source no longer on the map (destroyed,
  replaced) is not adjacent (decision 4). Looked at once every applied event is over, as the high ground is
  (`HighGroundCollisions`, `Game.Apply`): on every peer in the same order (by the owners' instance ids), also while a
  save loads, never in a dry run. So however the two came apart (a move or a part of one, being carried, a push, a
  teleport, a replacement, a death) the bonus is gone before the next event, e.g. the led unit's attack. Validators as
  any trigger's; a behaviour without a source (added on build) never fires it.
- **The refusal** (decision 3): an ability aimed at an entity is refused when none of its effects would find a target
  there (their filters reject it), checked when activated and again when executed, as the effects' validators are: the
  Hawk keeps its action and the player is told why. "None of its effects", not its first: the Engineer's Repair has one
  effect per kind of target.
- **How a lead goes:** in its action the Hawk (having moved at most a tile) aims Leadership at an adjacent own or allied
  ranged unit, spending its action. That unit's ranged attack reaches one tile farther (its reach overlay, its legal
  attacks, the panel), on top of the high ground's +1; the bonus ends at the end of its next action (later in this
  action phase, or in the next one when it has acted already), or as soon as they are no longer adjacent: it stepped,
  was pushed or carried away, the Hawk moved away or died. Moving while staying adjacent keeps it. A second Hawk's lead
  adds nothing (open question 2). A silenced Hawk can't lead; a led unit keeps its bonus when its Hawk is silenced.
- **Data:** Leadership on the Hawk; the summaries of `Buff.ModificationFlags` and `RestoreChangesOnEnd` (given back
  however the buff stops).
- **Visuals** (decision 6): icons; no overlay on a led unit (its box and its reach say it).
- **Bots:** no new ability type or command (a targeted ability, which the bots use already). `BotChecks`: once an event
  is applied, no behaviour lost when its source is no longer adjacent is on an owner its source isn't adjacent to. If
  the report shows the bots rarely lead (they aim targeted abilities at random seen entities), a weight aiming them at
  entities in reach, as `TargetTileInReach` does for tiles.
- **Saves:** no event changes shape (no version bump); no smoke save has a Hawk. The snapshot has the attacks'
  distances and the behaviours, so peers parting on a lead are caught at the sync points.

### 3. Health Kit: a heal around at each planning phase's start (data, visual data)

- **Data** (decision 1): Health Kit is a passive whose periodic search (the units next to the Hawk, own and allied, on
  both levels: decision 2) runs at each planning phase's start (`AppliedOnPlanningPhaseStart`) and heals each by 1 (a
  `Heal`). Its buff renewing itself, the instant heal buff, their effects and their visuals go. Health Kit on the Hawk.
- **How it goes:** at the start of each planning phase every own or allied unit next to the Hawk heals 1, up to its
  maximum (the Hawk itself only next to another Hawk); a crippled unit isn't healed; each heal is in the event log.
  Silenced or fully disabled, the Hawk heals nobody (a disabled passive), and its death heals nobody. With research
  played: nothing until its player has MD Practice, then from the next planning phase's start (research completes as a
  planning phase ends).
- **Visuals:** icons (the ability's; the buffs and their boxes are gone).
- **Bots:** nothing new (a passive of implemented types).

### What still works when only the data changes (rule 6)

- `SourceIsNotAdjacent` for any behaviour, owner and source (units, structures, doodads, of any size, what stands for
  them), however they come apart, with any validators, alongside any other trigger or duration;
- the refusal for any targeted ability aimed at an entity, with any number of effects and any filters;
- a vision or distance change of any amount and duration, from any buff;
- Health Kit's shape for any area, height, filters, heal, phase and research.

No shortcut is planned.

### Considered and not chosen

- **Health Kit as written:** the heal at the Hawk's death, crippled units healed, heals unannounced, healing on while
  silenced.
- **A buff's final effects skipped at its owner's death** when its duration isn't death: it would change every buff
  (the data defines final effects as running before the entity is destroyed), for what a periodic search does already.
- **The periodic search with the data's instant heal buff:** crippled units healed, heals unannounced.
- **`SourceIsNotAdjacent` looked at on each move as it happens** (as auras are): more hooks (moves, pushes at once,
  teleports, deaths, replacements) for no difference here: nothing uses the bonus within the event that parted them.
- **Looking at adjacency only when the led unit attacks:** the panel and the reach would show a bonus it no longer has.
- **Leadership as an aura of the Hawk:** the data makes it a choice of one unit, costing the Hawk's action, ending with
  that unit's next action.
- **One review and one clean-up for both plans** (this plan's steps before that plan's step 5): two PRs fewer, but
  that plan's review would wait for this plan's steps, and its lasting rules for this plan's clean-up.

## Decisions (agreed with the user, 2026-12-26)

1. **Health Kit's shape** (decided): a periodic search at each planning phase's start healing 1 (`Heal`) instead of the
   buff renewing itself (design 3): no heal at the Hawk's death, crippled units not healed, heals announced, nothing
   while silenced.
2. **Adjacent** (decided): tiles touching, corners included, on both levels, as that plan's shell (its decision 1):
   Leadership's target area goes by positions already and its loss is designed so; Health Kit's search goes from
   `HighestPossible` to `All`.
3. **A misaimed targeted ability** (decided): refused with the reason when none of its effects would find a target
   there, for every targeted ability aimed at an entity (design 2). Otherwise: accepted, doing nothing, as today.
4. **The Hawk's death** (decided): it ends its leads (no longer on the map, so not adjacent). Otherwise: a lead lasts
   to the end of the led unit's next action.
5. **Starting entities for testing** (decided): a Hawk joins the UEE's.
6. **Visuals** (decided): icons from the concept art's icon sheets and `assets/icons/`, shown before committing; no
   overlay on a led unit.
7. **Order** (decided): after that plan's clean-up ("Dependencies on the Marksman and Mortar plan"); the user had step 1
   start right away (2026-12-26), from this plan's branch, before that plan's step 2.

## Open questions

1. **Names and messages:** proposed in each step's PR (the refusal's message), the user's to change.
2. **A second Hawk's lead:** the buff neither stacks nor renews, so a second lead on a led unit changes nothing and the
   bonus stays with the first Hawk's adjacency. Proposed: as the data says (`canResetDuration` would renew its
   duration, the first Hawk still its source).
3. **Heals through what stands for an actor** (an allied Pyre next to the Hawk only by its cargo): `Heal` skips doodads
   (the Obelisk's discharge too), so it isn't healed. Proposed: registered as a known gap (it needs a UEE player allied
   with a Revelators one), unless wanted in step 3.

## Steps (one PR each)

1. **Tactical Goggles; the Hawk in play** (data, visual data, smoke save). Design 1; decisions 5, 6.
   - Scenarios (F31): a unit with the goggles' buff sees that much farther (an enemy just within seen, one beyond not),
     one tile more on high ground; a continued save.
   - Gameplay test blueprint: the captain (an on-birth buff adding vision until death).
   - Icons (shown before committing); smoke save `tactical-goggles.save`; looked at in the game (the fog's reach, the
     buff's box).
   - Bots: the report read with a Hawk among the UEE's starting entities (what it exposes is a real bug).
   - **Done:** as designed, the real content needing nothing more. The test content didn't: `TestContent.Unit` gave its
     units vision with a current amount (no real actor's vision has one), so a change of its maximum didn't change how
     far they saw; it has none now, as the real content (no scenario relied on it). Gameplay test blueprint: the
     captain (its Lookout, a Watchful buff of +3 vision). Scenarios F31: the captain seeing 6 tiles (a fighter at 6
     seen, one at 7 not) on every peer, in a continued game too; 7 on high ground. Smoke save `tactical-goggles.save`:
     the Hawk walking to 6–9 tiles from the Revelators' Leader, Gorger, Pyre and Big Bad Bull, seeing them. Looked at
     in the game: the fog's edge 8 tiles from the Hawk, the goggles icon on its ability and on the buff's box. The
     user's pick (2026-12-26): the goggles face from the concept art's sheet 4.
2. **Leadership** (core, data, visual data, runner, smoke save). Design 2; decisions 2, 3, 4, 6.
   - Core tests: `SourceIsNotAdjacent` after a move, a push, a teleport, the source's death, not while adjacent
     (corners, the other level, a larger owner, what stands for one), never in a dry run; the refusal (an effect
     rejecting, one of two finding).
   - Scenarios (I25):
     - a led unit reaches one tile farther in its next action, then not, on every peer; having acted, in the next
       action phase;
     - lost when it steps away, is pushed or carried away, when the leader moves away or dies, before its attack; kept
       when it moves staying adjacent;
     - the leader's action spent (no move or attack after it, no lead after moving more than a tile);
     - a silenced leader can't lead, a led unit keeps its bonus; a second lead changes nothing;
     - a led spotter marks one tile farther; a led grenadier's shell reaches one tile farther, its splash around it
       (once that plan's step 2 is in);
     - a continued save.
   - Scenario (H, the next after that plan's): a targeted ability aimed at an entity none of its effects finds is
     refused with the reason, its owner's action kept; one with an effect that finds it isn't.
   - Gameplay test blueprint: the captain leads (an action-phase targeted ability on an adjacent own or allied ranged
     unit: +1 reach until the end of its next action, lost when they are no longer adjacent).
   - Bots: the `BotChecks` invariant (and the weight, if the report needs it).
   - Docs: the trigger (gameplay-systems.md's Logic list), the refusal (its Abilities section), the two summaries; the
     abilities diagram's target activation checks, if they differ.
   - Icons; smoke save `leadership.save`; looked at in the game (the led unit's reach one tile farther, its box, both
     gone when they part, the refusal's message).
   - **Done:** as designed. `SourceAdjacency` (a game rule looked at in `Game.Apply` after the high ground) tells each
     behaviour's triggers whether its source is adjacent (`Behaviour.LookAtSourceAdjacency`,
     `TriggerHandler.OnSourceAdjacencyLookedAt`: once each time they come apart). The refusal is
     `AbilityValidator.EffectsFindTargets` ("Not a valid target for this ability."), at activation and execution; I6
     asserted the old rule (a hex on an own unit accepted, doing nothing) and now asserts the refusal. Test content:
     `TestContent.Unit` takes attributes, the archer, spotter and grenadier are Ranged (every real ranged unit is).
     Gameplay test blueprint: the captain inspires (Inspire, the Inspired buff). Core tests: `SourceAdjacencyTests`
     (sides, corners, either level, a 2×2 unit, out of play). Scenarios I25 (seven): the reach one tile farther in its
     next action then not, on every peer, in a continued game; led after its action, a spotter marking from there in the
     next action phase; kept moving alongside, lost stepping away; lost when the leader is smitten; a silenced leader
     can't lead, its lead stays; a second lead changes nothing (the first one's source stays); a led grenadier's shell
     one tile farther, splashing. H35: the refusal, its owner's action kept, the right aim accepted. Not in a scenario:
     a push, a carry, a teleport or the leader moving away part them the same way (the rule looks at the state after
     every event, whatever moved them). Bots: the `BotChecks` invariant (with its test); found on the way,
     `ScriptedBot` had no case for toggles (a recorded toggle was skipped in a replay), added. Looked at in the game:
     the led Marksman's distance 8 (7 + 1) with the megaphone box and its attack overlay, 7 and no box once it stepped
     away.
3. **Health Kit** (data, visual data, smoke save). Design 3; decisions 1, 2; open question 3.
   - Scenarios (I26): at each planning phase's start every own or allied unit next to the captain heals 1, up to its
     maximum, on both levels; not an enemy, not the captain, not a crippled unit; nothing when it dies or while
     silenced; a continued save. (D11): with research played, nothing until its player has the research, then from the
     next planning phase.
   - Gameplay test blueprint: the captain heals around (named other than the builder's Tend: a research-gated periodic
     search at each planning phase's start healing the own and allied units next to it).
   - Docs: the known gap of open question 3, if kept.
   - Icons; smoke save `health-kit.save`; looked at in the game (the heals at the planning phase's start, the event log,
     no box on the Hawk).
4. **The hard-coded solutions review** (always before the clean-up, `/implementation-plan`): the whole change read
   against rule 6. Above all:
   - the trigger for any behaviour, owner, source and size, and what stands for them;
   - the refusal for any targeted ability and its effects;
   - no code naming the Hawk's content.
5. **The clean-up** (always last, `/implementation-plan`): what lasts moves into the permanent docs, the plan is
   deleted, the context files are trimmed.
