# Plan: the UEE's Horrior and Surfer abilities

Status: **decided (the user, 2026-12-25); step 1 in #213 (depends on #211), step 2 in #214 (depends on #213), step 3 in
#215 (depends on #214), step 4 in #216 (depends on #215), step 5 in
#217 (depends on #216), step 6 in its PR (depends on #217); step 7 next. Builds on the open PRs (below).**

## Goal

Every ability of the UEE's Horrior and Surfer does what its description says (towards the Trello milestone "All
content for UEE"), on every peer, in saves and replays, played by the bots, covered by runner scenarios:

1. **Expert Formation** (Horrior, passive): +2 ranged armour while at least one other Horrior is adjacent.
2. **Mount** (Horrior, planning-phase instant, research Hoverboard Reignition): four turns mounting, unable to act
   and its passives disabled, then at the start of the fifth planning phase it turns into a Surfer (the data's
   duration; its description changes to match, decision 2).
3. **Dismount** (Surfer, passive): upon death, it reemerges as a Horrior.

Built generic (rule 6): an aura for a unit's own kind; a unit taking the place of the entity it is created on; a
fully disabled actor (the flag the UEE's machines use too); a unit reemerging as another when it dies; nothing set off
by a defeated player's entities.

Not in it: the Engineer's Repair of a mounting Horrior, and the UEE structures behind the research and the Surfer's
training ("Later").

## Based on the open PRs

- **The Revelators chain** (#200, #203, #204, #205, #206, #208, #209 and its clean-up #210, each on the previous
  one; #210 merged #207 too). What this plan uses from it:
  - `EntityBehaviourEnded` (#206): the mounting buff ends when the mount's wait ends, however it ends;
  - the content check `ABehaviourWaitingForTheOnesAppliedWithIt_ShouldNameEachOfThem` (#209): the mounting buff
    names the wait;
  - `ActiveAbilityLifecycle.HasExecuted` (#209): the mount's own flags disable Mount right after it has executed, and
    its focus stays spent, so the Horrior stays out of that action phase (scenario H31's case);
  - auras judging what a move carries (#203): a Horrior carried next to another is in formation at once;
  - `HighGroundCollisions` (#205): a unit created or replaced on a high ground gets its bonus.
- **Independent PRs from `main`:**
  - #199 (the Repair's interruption): `OriginIsInterrupted` is raised when flags disable an ability of a chain's
    origin. The mounting buff's flags disable the Horrior's abilities, but the mount's chain has no such trigger, so
    it goes on (tested in step 4);
  - #202 (notifications, research panel, planning-phase actors): a mounting Horrior isn't among the planning-phase
    actors (its abilities are disabled), and the event log shows the turning into a Surfer;
  - #201 (the standard map's celestium): no interplay.
- **Branching:** this plan's branch starts from #210's. Step 1 branches from it, with whichever of #199, #201 and #202
  are still open merged in. Each later step branches from the previous one's branch. PRs go against `main` with
  "Depends on #n (merge in order)".
- **Scenario numbers:** the next free ones across the open PRs are C16, E12, F31, G10, H32, I22, J4, K7 and L7. D9 is
  used twice: #202's research panel and #206's exchanges both took it. Whichever of them merges second renumbers
  one of them to D10, so any D scenario of this plan starts at D11.

## Where things stand (on #210's branch)

| | State |
|---|---|
| Horrior | A UEE starting unit (with the Battery Core and the Marksman). Expert Formation and Mount are commented out. It is trained at the Military Base, whose Train is commented out |
| Surfer | Dismount is commented out. Only Mount can create one: the Military Base's Train (needing the Fusion Core Upgrade research) is commented out |
| Hoverboard Reignition (Mount's research) | Researched at the Armoury (its Research is commented out) and needs the Fusion Core Upgrade (the Battery Core's, commented out). So Mount is played only without research: the session option's default and the bot games' default |
| The Engineer's Repair | Its Horrior part takes a turn off the mount's wait. The Engineer's abilities are commented out, and the core doesn't apply a `DurationModification` (`ModificationApplier`) |
| Icons | Placeholders for the three abilities and their behaviours |

Found by reading the three abilities' data against the core's handlers (each effect, behaviour, trigger, flag and
modification they reach). The Trello board has nothing more (the UEE milestone card has no description, and there's
no card on these units), nor has the design document (nothing on single units): the data's descriptions are the rule.

**Expert Formation** (`Passive`, periodic `Search`): a circle of 1 around the Horrior, at the highest level of each
position, finding own and allied Horriors. It applies on entering and after every action, removes on leaving, and its
buff gives +2 ranged armour (`AddMax`) until the end of the action phase, not stacking, renewed. Every type is handled:
`Passive`'s tracking keeps a Horrior's buff while another Horrior's search still finds it (`IsTrackedByAnotherPassive`),
and a destroyed or disabled Horrior takes back what its search applied. But:
- **The search finds its owner:** a circle includes its centre (`Circle`'s ignore radius is −1 by default), and the
  buff goes to everything the search finds, so every Horrior has the bonus, even alone. Menacing Presence excludes its
  owner (`SpecificFlag.Self` excluded).
- **The bonus is missing at each action phase's start:** the buff ends with each action phase and comes back only once
  an action ends. Until then (the turn's first action, unless a planned action ended before it), a Horrior in formation
  is attacked without it.
- Both descriptions say "Range Armour" (the stat is Ranged Armour).

**Mount** (`Instant`, planning phase) applies a `Wait` (`StartOf.Fourth.Planning`). Its next behaviour, an instant
`Buff`, creates a Surfer on the Horrior (its initial effect) and destroys the Horrior (its final effect). An instant
is its owner's planned action, so the Horrior sits out that turn's action phase. But:
- **The wait is a turn longer than the description:** executed when the planning phase ends, `StartOf.Fourth.Planning`
  completes at the fifth turn's start, four turns of mounting. The description's three turns, "the start of the fourth
  planning phase" counting the one it is used in, is `StartOf.Third.Planning` (`EndsAt`'s summary).
- **"Unable to act" isn't in the data:** a wait carries no flags (flags stay on buffs, decided: gameplay-systems.md).
  The data's `FullyDisabled` is the flag for it ("Includes MovementDisabled, CannotAttack, AbilitiesDisabled. Action
  turn is always skipped."; the UEE's machines' buffs set it too), but **no rule reads it**: an actor with it acts as
  usual.
- **The Surfer is never created:** a unit is created only where a unit of its size could stand (`CreateEntity`,
  `GameMap.CanStandOn`), and the Horrior stands there. The final effect then destroys the Horrior, so **a mount makes
  the Horrior vanish.** This is gameplay-systems.md's known gap "a unit on its creator's tiles replacing it". The
  UEE's core upgrades use the same pattern: a structure created on the core, then the core destroyed.
- The Horrior's destruction doesn't block its on-death behaviours (the core upgrades' does), so turning into a Surfer
  would run them as if it died.

**Dismount** (`Passive`, on birth) applies a buff lasting until death, whose final effect creates a Horrior on the
Surfer. Every type is handled, and a destroyed entity leaves its tiles before its behaviours end (`Destruction` runs
first), so the Horrior can be created where the Surfer died (step 2's scenarios prove it). But:
- **A defeated player's Surfer would reemerge:** a defeat destroys the player's entities with their on-death
  behaviours, from a list taken beforehand (`Defeat.Apply`). A Horrior created then stays on the map for a player who
  has lost.
- **Blocking on-death behaviours doesn't block a buff lasting until death:** its duration hears of its owner's
  destruction before the behaviour does (`Behaviour.Listen` attaches the `EndsAt` first), so it ends as completed
  (`EndsAt.OnOwnerDestroyed`), final effects included, whatever the destruction says. That breaks
  `Destroy.BlocksBehaviours`'s promise ("Buff would not execute Buff.FinalEffects"). The Gorger's detonation (live
  content) blocks behaviours, yet its explosion is its buff's final effect, so it explodes only because of this bug. The
  UEE's core upgrades, which block too, would still run the final effects of the old core's buffs lasting until death.

## Design

### 1. Expert Formation (data)

- The search excludes its owner (`SpecificFlag.Self` excluded, as in Menacing Presence). A lone Horrior gets nothing;
  every other own or allied Horrior within a circle of 1 gets the buff. The circle includes the corners (decided for
  "adjacent"), at the highest level of each position: a Horrior on high ground and one next to it below are in
  formation, as the data's search height says.
- The search also applies at each planning phase's start (`AppliedOnPlanningPhaseStart`). Its buff (until
  `EndOf.This.ActionPhase`) then holds from each planning phase through that turn's action phase, the planned actions
  included. It is renewed after every action and on entering, and taken off when the other Horrior leaves, dies or has
  its passive disabled: a silenced or mounting Horrior gives no formation, but still gets one from the others.
- "Ranged Armour" in both descriptions.
- Data only: the core already handles all of it.

### 2. Auras acting on a move as it happens (core)

Decided (the user, 2026-12-25): a bug to fix. An aura's entering and leaving (a passive's periodic search with
`AppliedOnEnter` or `RemovedOnExit`) are requested by its owner's peer once the move is over and land as later events,
and its owner's own move is looked at only when its action ends. So a unit leaving an aura of melee armour onto Pyre's
flames is burnt as if still in it, and one entering it onto them as if not yet.

- An aura's entering and leaving are looked at on every peer while the move applies, as a doodad's collision effects
  are, without an execution event: at the end of each part of the move (each ending where a doodad acting on entering
  is entered, `Movement.Apply`), before that part's doodads act. It applies to who came into its area and takes back
  from who left it (its tracking, `IsTrackedByAnotherPassive`, unchanged); when what moved is its owner or carries it,
  its whole area is looked at anew.
- Every way of moving: a move, what it drags, a push, a teleport; its other flags (phase starts, actions) stay as they
  are.
- Saves: an execution an old save holds still applies (a search applying what is already there changes nothing), so no
  event changes shape; checked by replaying the smoke saves.
- Scenarios (I): a unit leaving an armour aura onto a doodad hurting on entering takes the full damage, one entering it
  onto one the reduced damage; the aura's owner moving away takes it off the one it left at once; a formation's pair
  stepping apart; every peer the same; a continued save.

### 3. Dismount, blocking on-death behaviours, a defeat setting nothing off (core, data)

- **Data:** Dismount on the Surfer.
- **The reemerging Horrior:** created where the Surfer died, on its level, for its player, as an effect creates a unit
  (fresh, with full health; created during an action phase, it acts from the next one); it can mount again. It
  reemerges after any death that runs on-death behaviours: an attack, a damage effect, a collision, a fall, a hit
  shared through a body. Where its tile is taken (a Parasite holding the Surfer, freed onto its tile), nothing
  reemerges, as with any creation where the unit can't stand (decided), and its player is told why.
- **A creation that can't happen tells its player why** (decision 5): when a creation no longer validates as it
  executes (no Horrior reemerging, no Surfer replacing a Horrior, a hatch whose tile was taken by then too), its
  player sees its validation message as a validation error (`ClientState.RaiseValidationError`), naming what wasn't
  created. Each effect type says whether its refusal at execution is told (a creation's is), and the code executing
  effects (a behaviour's, an ability's) raises a core notification for the effect's player when one is refused. It is
  the same on every peer, so it needs no game event; validating for a preview or an activation tells nothing.
- **Blocking on-death behaviours blocks buffs lasting until death too:** a destruction without on-death behaviours
  (`Destroy.BlocksBehaviours`, the defeat, the replacement of design 5) no longer ends such a buff as completed with
  its final effects. The Gorger's detonation stops blocking behaviours (data), so it still explodes as described, on
  its melee attack, through its Fanatic Detonation and when killed (a scenario before and after the fix).
- **A defeated player's entities set nothing off:** the defeat destroys them without their on-death behaviours. No
  Horrior reemerges for a player who has lost, and no explosion or creation outlives the defeat.

### 4. Fully disabled actors (core)

- `FullyDisabled` works as its summary says: every ability of its actor is disabled (passives too), the actor neither
  attacks nor moves on its own (it can still be moved, pushed or dragged), and it sits out the action phase. It is
  skipped in the initiative order (`Initiative`), and one fully disabled during the action phase, before its turn, has
  its action ended at once (`LocalPlayer.EndActionWithNothingToDo`).
- What the flag includes is decided in one place: `Actor.Disables` and the action economy's flags
  (`Actor.OnModificationFlagsChanged`).
- Shown by the disabled buttons, and the actor is in neither initiative panel (#202's planning-phase actors included).
- `BotChecks`: the actor in action is never fully disabled.
- The UEE's machines' buffs set it too; their content waits for its own plan.

### 5. Mount: a unit taking another's place (core, pathfinding test, data, engine)

- **`CreateEntity` replacing its target** (data and core; the field's name, e.g. `Replaces`, to agree): the created
  unit takes the place of the entity it is created on (an entity target, by default the initiator). It is validated
  as standing on that entity's primary tile, on its level, as if that entity weren't there. Executed, that entity is
  removed without its on-death behaviours (turning into another unit is no death; the core upgrades' destruction
  blocks them too), then the unit is created there, in the same effect. Where the unit can't stand (anything else on
  the tiles), nothing happens and nothing is removed. A content check refuses it with a tile target, or for anything
  but a unit (structures can't be created yet).
- **Pathfinding (rule 8):** the query already exists (`IPathfinding.CanStandOn` ignoring given entities). A test in a
  fitting test class (not `PathfindingPipelineTests`) proves that a unit of another size and team can stand where an
  entity stands, ignoring that entity, but not where a third entity stands.
- **Mount's data:**
  - the wait stays `StartOf.Fourth.Planning` (four turns, decision 2), and the descriptions say so (wording in the
    step's PR): Mount's, e.g. "Spend 4 turns mounting, unable to act and with passive abilities disabled, then turn
    into Surfer at the start of the fifth planning phase.", and the mounting buff's (decisions 2 and 3);
  - a mounting buff with `FullyDisabled` is applied with the wait and ends when the wait ends (`EntityBehaviourEnded`,
    with the wait `DoesNotExist`), so a shortened wait (the Engineer's Repair, later) shortens it too;
  - the instant buff's creation replaces the Horrior, and the separate destroy goes;
  - it is not interruptible: there is no trigger, and only the Horrior's death stops it (silenced or seized, it goes
    on).
- **How a mount goes:**
  - turn 1: Mount is queued in the planning phase (the Horrior's planned action) and executes when that phase ends.
    The Horrior sits out the action phase: its own flags don't give the action back (#209);
  - turns 2 to 4: fully disabled, it sits them out;
  - turn 5: when the planning phase starts, the wait completes and the Surfer replaces the Horrior on its tile, acting
    that turn.

  Killed meanwhile, no Surfer comes. Pushed or dragged meanwhile, the Surfer appears where the Horrior ends up. Where
  the Surfer can't stand (a Parasite holding the tile), nothing happens: the Horrior stays, free again, and its
  player is told why (design 3).
- **Engine:** if the Horrior was selected, the Surfer is selected instead (the core announces the replacement, an
  `EntityRegistry` event). The event log (#202) says the Horrior became a Surfer, rather than that it was destroyed.

### What still works when only the data changes (rule 6)

- an aura for any unit's own kind, of any stat, shape, level and stacking;
- any unit reemerging as any other wherever it fits;
- any buff lasting until death, kept from blocked destructions;
- nothing set off by any defeated player's entities;
- any actor (unit or structure) fully disabled by any buff, in either phase;
- any unit taking the place of any entity it is created on, of any size wherever it fits, on any level, for any
  player, from any chain (an instant's buff, a wait's next behaviour, a death);
- any mount's duration, ending its disabling with it.

Named shortcut: replacing structures waits until structures can be created (refused by the content check).

### Considered and not chosen

- **Destroy, then create, in the data** (the Horrior destroyed with its behaviours blocked, then the Surfer created
  where it stood). It works with today's core once blocking works, but where the Surfer can't stand the Horrior is
  already gone, and the order becomes the data's to know.
- **The core recognising a creation followed by its creator's destruction** (the known gap's wording): it would look
  for one particular chain of definitions (rule 6).
- **Flags on the wait:** flags stay on buffs (decided: gameplay-systems.md).
- **A mounting buff lasting until death, or as long as the wait:** a shortened wait, or one ending another way, would
  leave it on. Ending with the wait keeps the two from disagreeing.
- **Three turns, as the old description said** (the wait shortened): the data's four turns stay, the description
  changes (decision 2).
- **Keeping a mounting Horrior's passives** (separate flags, and a skip for an actor whose flags leave it nothing to
  do): `FullyDisabled` is the data's flag for it (decision 3).
- **The mount as a planned action held for its turns** (as a long research holds its structure): the data's wait is
  the timer the Engineer's Repair shortens, and only its player's peer requeues a held focus.
- **A skip for any actor with nothing to do:** decided as `MustExecuteAttack`'s alone. A fully disabled actor's skip
  needs no judgement, since its flags forbid everything.
- **The formation's buff lasting while in formation** (until death, taken off on leaving): every way of leaving would
  have to be noticed. The data's phase-long buff, renewed after every action, corrects itself every turn.
- **The formation applied at each action phase's start** instead: the planning phase's executions would meet Horriors
  without it.
- **Creations refused for a defeated player** (instead of nothing set off): narrower, so a defeated player's other
  on-death effects (the Gorger's explosion) would still outlive the defeat.

## Decisions (the user, 2026-12-25)

1. **Expert Formation** (agreed as proposed): the owner excluded, the bonus also from each planning phase's start, and
   "Ranged Armour". Adjacent at any level (the highest tile at each position), corners included.
2. **Mount lasts four turns**, as the data says (the user); the descriptions change to match: it turns into a Surfer at
   the start of the fifth planning phase.
3. **"Unable to act" is `FullyDisabled`** (agreed): its passives are off too, so a mounting Horrior gives no formation
   bonus but still gets it. The descriptions say so (the user).
4. **The new unit keeps nothing** (agreed): a mounting Horrior's damage and statuses go, and a Surfer's death brings
   back a full-health Horrior.
5. **Where the new unit can't stand, nothing happens, and its player sees why** (the user): a validation error message
   (design 3). The Horrior stays, free again, and no Horrior reemerges for that Surfer.
6. **A defeat sets nothing off** (agreed): its entities are destroyed without their on-death behaviours, with the
   blocking fix and the Gorger's detonation no longer blocking.
7. **Mount can't be interrupted** (agreed): only the Horrior's death stops it.
8. **Starting entities for testing** (agreed): a second Horrior (step 1) and a Surfer (step 3) join the UEE's.
9. **Icons** (the user): from the concept art's icon sheets and from the game's own icon files (`assets/icons/`),
   shown before committing. The Surfer is selected when its Horrior was (agreed).

## Open questions

1. **Names and descriptions:** proposed in each step's PR (the replacement's field, e.g. `Replaces`; Mount's and the
   mounting buff's descriptions; the refusal message), the user's to change.

## Steps (one PR each)

1. **Expert Formation** (data, visual data, smoke save). Design 1; decisions 1, 8, 9.
   - Scenarios (I from I22):
     - two Horriors side by side get +2 ranged armour each, and a lone one gets nothing;
     - three in a row: the middle one gets +2, once;
     - corners count; an allied player's Horrior counts, an enemy's doesn't;
     - stepping apart takes it off both, and a death takes it off the survivor;
     - a silenced Horrior gives none but still gets it;
     - it holds from the planning phase through the action phase's first hit;
     - across levels, by the highest tiles;
     - a continued save.
   - Gameplay test blueprint: a formation (a passive buffing the adjacent units of its own kind, its player's and
     allies', never itself).
   - A second Horrior among the UEE's starting entities (decision 8). The visual check (`RealVisualsTests`, as the
     Revelators') covers the Horrior and the Surfer, following their abilities, so each ability's icons come with it.
   - Smoke save `expert-formation.save`; looked at in the game (the buff in the panel, the armour).
   - **Done:** as designed, on #211's branch with #199, #201 and #202 merged in (#199 met the chain in the trigger
     handler and the test blueprint, #202 in `Game.Apply`: both kept). The blueprint's hoplite and its formation; the
     visual check covers the done UEE entities (the Horrior and the Surfer). Scenarios I22 (seven, each failing
     without the two data fixes) cover side by side, three in a row, corners, an enemy's hoplite, leaving and stepping
     apart, a silenced one, a death, high ground next to low ground and a continued save. The icon: the concept art's
     pair of figures behind a shield (the user). Found: an aura's entering and leaving land only after the move, and its
     owner's own move only when its action ends (the bug below, step 2). Not covered: an allied player's unit (the
     runner's sessions have no allied players; the filter is the generic one).
2. **Auras acting on a move as it happens** (core). Design 2.
   - Scenarios as design 2 lists them; the formation's I22 scenarios updated (the one left loses its buff at once).
   - Gameplay test blueprint: the palisade's aura and a puddle-like doodad hurting on entering (existing concepts).
   - **Done:** the core `Auras` (a game rule subscribed to moves before `Collisions`) has every passive look at each part
     of a move, in an order every peer shares, and `Passive.OnUnitMoved` runs the periodic search at once when someone
     came into or left its area (its whole area when its owner moved); the passive no longer hears of moves itself nor
     requests an execution for them. Scenarios I23 (the hoplite's formation and the archer's puddle, which acts on
     entering: leaving onto it, entering onto it) and the updated I22 (the one left alone loses its buff at once) fail
     on the old code. The hoplite's initiative went to 3, below the archer's.
3. **Dismount; blocking on-death behaviours; a defeat setting nothing off** (core, data, visual data, smoke save).
   Design 3; decisions 4, 5, 6, 8, 9.
   - Core tests: a buff lasting until death runs no final effects when its owner's destruction blocks on-death
     behaviours (fails on the old code), and runs them otherwise.
   - Scenarios (H from H32, J from J4):
     - a Surfer killed by an attack, a damage effect or a fall reemerges as a Horrior on its tile and level, of its
       player, with full health, acting from the next action phase when created in one;
     - seized by a leech: nothing reemerges, and its player (only) is told why; destroyed with on-death behaviours
       blocked: none;
     - a hatch whose tile was taken by then tells its player why too;
     - the Gorger explodes once, on its melee attack, through its detonation and when killed (passing before and after
       the fix);
     - J4: a defeated player's Surfer doesn't reemerge, and none of their entities is left;
     - a continued save.
   - Gameplay test blueprint: a unit reemerging as another when it dies.
   - A Surfer among the UEE's starting entities (decision 8); Dismount's icons; smoke save `dismount.save`; looked at
     in the game (the Horrior appearing where the Surfer died, the message when it can't).
   - **Done:** as designed. A buff lasting until death now ends with the death (`Behaviour` ignores its duration
     completing while its owner is being destroyed), so a blocked destruction blocks it; the Gorger's detonation no
     longer blocks (its explosion is its buff's final effect, and its on-hit destroy comes before its attack's damage,
     as before). The defeat destroys without on-death behaviours. A refused creation tells its player (core
     `EffectContext.RefusalTold`, shown by `ClientGame` as a validation error, not while a save loads). Gameplay test
     blueprint: the rider and the sapper. The icon: the concept art's figure getting up (the user). Scenarios H32 (a rider's death, a blocked death, a leech on its tile with the
     refusal told, a continued game, the sapper both ways), J4 and H26's hatch now telling its refusal; the blocked
     death and J4 fail on the old code.
4. **Fully disabled actors** (core, runner). Design 4; decision 3.
   - Scenarios (C from C16):
     - a fully disabled unit neither moves, attacks nor uses abilities (its aura gone) and sits out the action phase
       while the others act;
     - disabled during the action phase before its turn: its action ends at once;
     - the flag gone: it is back in the next action phase;
     - others can still push and drag it;
     - not among the planning-phase actors (#202);
     - a structure too;
     - a continued save.
   - Gameplay test blueprint: a stun (a buff with the flag).
   - `BotChecks`: the actor in action is never fully disabled.
   - **Done:** as designed; `Actor.FullyDisabled` (abilities, attacks and moves, one place), the initiative order skips
     it and `LocalPlayer.HasNothingToDo` ends its action when it was disabled after the order was rolled.
     `BotChecks`: an actor fully disabled when the action phase started never gets an action in it (the "no actions"
     check skips a fully disabled actor, whose action ends at once). Found and fixed: a passive's execution requested
     before it was disabled still ran when it arrived (a dazed hoplite kept buffing its neighbour); a disabled passive
     now executes nothing. Gameplay test blueprint: the bomber's Daze. Scenarios C16 (sitting out a phase and back, a
     unit dazed before its turn, the planning-phase actors, a structure, a continued game).
5. **Mount** (core, pathfinding test, data, engine, visual data, smoke save). Design 5; decisions 2, 3, 5, 7, 9.
   - The pathfinding test (rule 8). Core tests: a replacing creation is validated as if the replaced entity weren't
     there, executed as its removal without on-death behaviours and a creation on its primary tile, and refused
     (nothing removed) where the new unit can't stand; the content check.
   - Scenarios (H):
     - queued in a planning phase, the Horrior sits out four action phases unable to act; at the fifth planning
       phase's start a Surfer stands on its tile and acts that turn, on every peer;
     - killed while mounting: no Surfer;
     - pushed or dragged: the Surfer appears where the Horrior ends up;
     - on high ground: the Surfer appears up there, with the bonus;
     - a leech holding its tile: nothing happens, the Horrior is free again, and its player is told why;
     - silenced or seized while mounting: it goes on;
     - the replaced unit's on-death behaviours don't run;
     - a larger unit replaces a smaller one where it fits (blueprint);
     - a save continued mid-mount.
   - Gameplay test blueprint: a unit turning into another after a wait, fully disabled meanwhile.
   - Bots: Mount is an instant (`RandomBot.Use`), so it shows as accepted in the report; no new contract (its outcome
     comes four turns later: the scenarios cover it).
   - Mount's icons; smoke save `mount.save`; looked at in the game (the mounting, the disabled buttons, the
     descriptions, the Surfer appearing and selected, the message when it can't).
   - **Done:** `CreateEntity.Replaces` (data; the core validates with the pathfinding's ignored entities, destroys the
     replaced entity without its on-death behaviours, creates the unit and announces `EntityRegistry.EntityReplaced`);
     content check `EveryReplacingCreation_ShouldCreateAUnitOnAnEntity`; pathfinding `ReplacementTests` (no pathfinding
     code changed). Mount's data as designed (`MountingBuff`, the destroy gone). Found and fixed: a wait whose completion
     destroyed its owner completed twice (ended again by the owner's destruction while completing: two Surfers);
     a wait now ends once. The client selects the replacing unit when the replaced one was selected; the event log
     writes "X became Y". The icon: the concept art's running figure riding a drawn hoverboard (the user). Gameplay
     test blueprint: the rider's Alight. Scenarios H33 (the whole turning, killed meanwhile, silenced, a leech on its
     tile with the refusal told, a continued game) and L7. Not covered by a scenario: a larger unit replacing a smaller
     one (the pathfinding tests cover where it may stand), pushed or on high ground while turning (any creation's rules).
6. **The hard-coded solutions review** (always before the clean-up, `/implementation-plan`): the whole change read
   against rule 6. Above all:
   - the replacement for any unit size, level, player and target entity;
   - `FullyDisabled` for any actor and phase;
   - the formation as data only (no code naming the Horrior);
   - the reemergence for any unit;
   - the defeat and the blocking for any on-death behaviour;
   - the content checks.

   Recorded here.
   - **Found and fixed:** a refused creation told its player even for a doodad, so Pyre walking back over its own
     flames (one a tile) would have been told "Flames couldn't be created" on every such tile. A creation now tells
     its refusal only when it creates a unit, the thing a player waits for (`CreateEntity.RefusalToTell`; core test
     `ARefusedCreation_ShouldTellItsPlayerWhy_OnlyWhenItCreatesAUnit`, failing on the old code). Small: `ClientGame`'s
     refusal field moved up with its fields.
   - **Checked and kept:** no code names the Horrior's or the Surfer's content (core, engine, runner, AI); the
     replacement works on any target entity, size, level and player (it ignores only the replaced entity; a unit
     replacing a larger entity appears on its primary tile, as any creation on an entity); `FullyDisabled` for units
     and structures in either phase (C16); a unit reemerging is any buff lasting until death creating anything; the
     blocking and the defeat for any behaviour lasting until death; auras for any periodic search acting on entering or
     leaving, in an order every peer shares, on every way of moving (moves, drags, pushes, teleports raise the move);
     a wait ending once, any next behaviour; the event log's and the selection's replacement for any entities; the
     content checks (the replacing creation; the mounting buff naming its wait, checked by the Revelators'
     waiting-behaviour check). The research gating Mount stays as the data says (reachable with research played once
     the Armoury and the core upgrades come, "Later").
7. **Clean-up** (always last, `/implementation-plan`): what lasts goes into the permanent docs:
   - gameplay-systems.md: `FullyDisabled` among the flags with rules, the replacement in `CreateEntity`'s paragraph
     and its known gap trimmed, the blocking, and the decided rules (a defeat setting nothing off among them);
   - testing.md: the blueprint's new concepts and the smoke saves;
   - architecture.md: the initiative order's skip.

   Then delete this plan and its references, and trim the context files.

Each step is verified on its own (`/verify` with the bot report read, the smoke test, `/look-at-the-game` for what it
draws) and lists in its PR the manual verification steps and the scenarios covering them.

## Bugs found along the way

- **Expert Formation's search finds its owner** (every Horrior has the bonus, even alone): fixed in step 1.
- **Expert Formation's bonus is missing at each action phase's start:** fixed in step 1.
- **Mount's wait is a turn longer than its description:** the description changes to the data's four turns (decision
  2), in step 4.
- **A mount makes the Horrior vanish** (the Surfer can't be created where the Horrior stands, which is then
  destroyed): step 4.
- **Blocking on-death behaviours doesn't block a buff lasting until death** (the Gorger explodes only through this
  bug): step 2.
- **A defeated player's Surfer would reemerge** (the defeat runs on-death behaviours): step 2.
- **An aura's entering and leaving land after the move** (and its owner's own move after its action): a unit
  leaving an aura onto a doodad is hurt as if still in it. Step 2.
- **Two open PRs share scenario D9** (#202's research panel, #206's exchanges): to renumber when they meet, outside
  this plan.

## Later (not in this plan)

- The Engineer's Repair of a mounting Horrior: its `DurationModification` on the wait isn't applied by the core yet.
  It comes with the Engineer's abilities; the mounting buff ends with the wait, so a shorter wait shortens it too.
- Hoverboard Reignition with research played: the Armoury's Research and the Battery Core's Fusion Core Upgrade (a
  structure replacing a structure: `CreateEntity`'s replacement, once structures can be created), with the UEE's
  structures. The Surfer's training at the Military Base comes with them.
