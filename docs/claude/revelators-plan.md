# Plan: the rest of the Revelators' structures and abilities

Status: **decided (the user, 2026-12-24 and 25); the Slave's Repair fix in #199, step 1 in #200, step 2 in #203, step 3
in #204, step 4 in #205, step 5 in #206, step 6 in #208, step 7 in its PR (depends on #208); step 8 next. Builds on the Parasite plan, merged (#192 to
#198).**

## Goal

Every Revelators structure and ability in the data does what its description says (the Trello milestone "All content
for Revelators"), on every peer, in saves and replays, played by the bots, covered by runner scenarios. With the
Parasite plan every Revelators unit has all of its abilities; what is left is on the structures, plus the weapon
exchange, new content from a Trello card:

1. **The Obelisk's Celestium Discharge** (commented out): heals the units around the Obelisk, the adjacent ones more,
   but weakened for 3 actions.
2. **The Barricade's Protective Shield and Caltrops** (commented out): +2 ranged armour for the units around its
   shield end, 5 pure damage at each action phase's start for the units around its spikes end; both turn with the
   Barricade.
3. **The Barricade's Decompose** (commented out): switched on, the Barricade takes 15 pure damage at each action
   phase's start, until it is switched off.
4. **The high ground bonus** of the Citadel and the Outpost: +1 vision and +1 ranged attack distance for every unit on
   their high ground (today the high ground works for movement; the bonus never applies).
5. **The Shack's weapon exchange** (new; the user, 2026-12-24): three abilities, 3 melee → 1 ranged, 2 ranged → 1
   special and 1 special → 2 melee weapons. Queued, it reserves its input; the output arrives when the action phase
   ends, or waits for free storage as the weapon producers do; meanwhile the Shack can't queue another.
6. **No placeholder icons left** (the user, 2026-12-25): every icon of the Revelators' units, structures, abilities,
   behaviours and research a player sees comes from the concept art, none the placeholder.

Built generic (rule 6): an area of any shape turning with any actor, a toggle of any effects, removing any behaviour,
any high ground's collision effects for any unit, an income given a limited number of times, a behaviour ending when
another ends.

The Slave's Repair's interruption, first listed here, is a bug fix outside the plan's steps ("Bugs found along the
way").

## Based on the Parasite plan

- The Parasite plan is merged (#192 to #198, its clean-up included): the Parasite's Paralysing Grasp, the last
  commented-out unit ability, is on.
- This plan's steps branch from `main`, each from the previous step's branch (all regenerate `data.json` and touch the
  same docs and test files).
- What it brings that this plan uses: the area marks (Caltrops' damage is already marked `AreaOfEffect`, #193);
  `Behaviour.Withdraw`, which gives back a buff's flags and changes when it is removed before it ends (#193; used by
  `RemoveBehaviour`); `PlanningAbilitiesDisabled` (#193), the flag of the exchange's buff; bodies,
  whose carried member an aura must notice (#192, design 2); the forced attack's bot case, contract and statistics
  (#194) as the model for a new command; `RealContentTests` asking that a choice in the data is acted on (#196), the
  model for this plan's content checks.
- Scenario numbers continue after theirs (C14, D8, E11, F29, G9, H27, I19, J3, K6): this plan's scenarios start at
  D9, F30, H28 and I20 (the Repair fix took I20, step 1 H28, step 2 I21, step 3 H29, step 4 F30, step 5 D10 (#202 took D9): the next are D11, F31,
  H30 and I22).

## Where things stand (on `main`, the Parasite plan merged)

| Revelators entity | State |
|---|---|
| Citadel | Passive Income, Executive Stash, Ascendable and Promote Goons work. High Ground: the high ground works, its bonus doesn't (below) |
| Hut, Smith, Fletcher, Alchemy, Depot, Workshop | Work: incomes (with a cost, waiting for storage, updated at once), research |
| Shack | Accommodation works; the weapon exchange is new content (below) |
| Obelisk | Its build and Celestium Income (with its diminishing return) work; Celestium Discharge is commented out |
| Outpost | Ascendable (closing for enemies) works; High Ground as the Citadel's |
| Barricade | Only its build; Protective Shield, Caltrops and Decompose are commented out |
| Units (Slave, Leader, Quickdraw, Gorger, Camou, Shaman, Pyre, Big Bad Bull, Mummy, Roach, Parasite) | Every ability on and working, but the Slave's Repair's interruption (a bug, "Bugs found along the way") |

Found by reading every Revelators ability's data against the core's handlers (each effect, behaviour, trigger event,
condition, filter, search flag and modification it reaches: all handled but the gaps below), the Trello board (the
milestone card has no description; the only Revelators content card left in To Do is the weapon exchange) and the
design document (nothing on single structures: the data's descriptions are the rule).

**Celestium Discharge** (`Instant`, planning phase; cooldown until the end of the fourth action phase): two searches
around the Obelisk, units of every player: within 5 but not adjacent, +5 health; adjacent, +15 health and a debuff
(vision, melee and ranged armour −3 until the end of their third action, reset by another discharge). Every type it
uses is implemented, so it is data, but for two findings:
- The debuff's changes are `SubtractCurrent` on stats without a current amount (vision and armour: `hasCurrent: false`),
  for which the core uses the maximum (`Stat.CurrentAmount`): **the debuff would change nothing.** Every other debuff
  of these stats uses `SubtractMax`.
- The heals are buffs adding current health at once, not `Heal` effects, so they heal a unit that can't be healed
  (`CannotBeHealed`: Quickdraw's Cripple, "cannot receive healing from any sources").
- No content has used a structure's planning-phase instant yet (the UEE's core upgrades are commented out). Like the
  Workshop's research, it is the structure's planned action, executed when the planning phase ends.
- "Adjacent" is a circle of radius 1, which has the corners (`ShapeExtensions`' bubbly circle), as decided.

**The Barricade** (2×1, rotatable):
- Protective Shield: a passive's periodic search (units of every player, low ground only; applied on entering and at
  each action phase's start, removed on leaving) giving +2 ranged armour. Caltrops: a periodic search at each action
  phase's start dealing 5 pure damage. Their flags are handled (`Passive`), as for the Leader's Menacing Presence.
- **Custom areas don't turn:** `ShapeExtensions.GetPositionsForCustom` ignores the actor's rotation ("TODO implement
  rotation"), so a turned Barricade's shield and spikes would stay where they were.
- **The data's areas have the sketch's starts (decision 2) but their sizes the other way round:** (3,2), 3 wide and 2
  tall, where the sketch's are 2 wide and 3 tall. As written, both miss the row on the far side, and the spikes reach
  two tiles beyond their end, overlapping the shield's area.
- **The sketch matches the sprites:** the front sprite draws the shield at its upper left end and the spikes at its
  lower right; the map is isometric, diamond down (`MapTileSet`: x goes down to the right), so the first tile (the
  areas' origin, `entity.PrimaryPosition`) is the upper left end, the shield's. The back sprite is the same from
  behind.
- Decompose is a `Toggle` (planning phase): on, a self-renewing buff deals 15 pure damage to the Barricade at each
  action phase's start (its player's way to get rid of it: 65 health, five action phases); off, the buff is removed
  (`RemoveBehaviour`). **Neither type is implemented:** the core `Toggle` is a stub that throws and is skipped by
  `Actor.PopulateAbilities`, `ToggleNode` exists but isn't wired, the bots skip toggles (`RandomBot.Use`), and
  `EffectChain.CreateEffect` has no `RemoveBehaviour`. Decompose is the content's only toggle.
- **An aura misses carried units:** a passive judges whether a unit entered or left its area only for the unit that
  moved (`Passive.OnUnitMoved`), not for what the move carried (`Unit.Dragging`: a body's other member, a hitched unit),
  which doodads already count (`Collisions`). A possessed unit carried into Menacing Presence or next to the shield gets
  nothing until the next phase start. Units created or dropped inside an aura are to be checked in step 2.

**The high ground bonus:** a `HighGround` behaviour has collision effects, by default the shared search giving the High
Ground Buff (+1 vision, +1 ranged attack distance; applied on entering, removed on leaving, units of every player).
**They are never run** (gameplay-systems.md, "Known gaps"). It is every high ground's default (the UEE's Wall and Gate
too); the Watchtower and the Bastion have effects of their own, with the UEE's content.

**The weapon exchange:** what it can build on, and what is missing.
- Weapons are consumable, banked resources sharing one storage (`WeaponStorage`: the Citadel's 4 and each Depot's 4);
  each weapon takes one space, whatever its kind. The Revelators start with 4 melee weapons.
- The producers (Smith, Fletcher, Alchemy) are `Income` behaviours: at each planning phase's start the ledger pays
  their Celestium cost, then adds what they give if it fits the storage; what doesn't fit waits for the next one
  (`waitForAvailableStorage`; the most valuable kind waits first, then the smallest provider: `ResourceCalculator`).
- An active ability's consumable cost is paid when it is queued and refunded when cancelled in its phase: the
  reservation. A planning-phase ability is its owner's planned action, executed when the planning phase ends.
- `PlanningAbilitiesDisabled` disables an actor's planning abilities, but only buffs carry flags
  (`Buff.ModificationFlags`).
- **Missing:** an income that gives once and then ends; a buff ending when an income ends (only buffs carry flags, and
  they stay there: decision 9).
- **A bug the exchange would meet:** a cost made only of consumable resources is refunded after it was paid. When the
  action phase ends, an executed focus is cleaned up by cancelling it, and `Instant`, `Target` and `Research` refund
  the consumable cost when no non-consumable resource was paid (`Build` refunds only what not every peer has paid,
  `IsPaidByEveryPeer`). A runner test showed it on the test blueprint's research: its 5 material back after the turn.
  No real content has such a cost yet (each includes Celestium); the exchange's would be the first.

## Decisions (the user, 2026-12-24)

1. **Celestium Discharge's heals are `Heal` effects:** crippled units can't be healed. The short search heals 15 and
   applies the debuff, and the two heal buffs go. The debuff's changes become `SubtractMax` (a fix: as written they do
   nothing). Every unit around is healed, enemies too, as the data says ("all nearby units").
2. **The Barricade's sides, as the user drew them** (2×1, rotatable; H its shield end, X its spikes end, h the shield's
   area, x the spikes'):

   ```
   01234
   1hhxx
   2hHXx
   3hhxx
   ```

   The shield's area is 2 wide and 3 tall from one tile before the shield end (offset (−1,−1) from the first tile), the
   spikes' 2 wide and 3 tall from the spikes end ((1,−1)): each end's column and the one beyond it, three rows, five
   free tiles each, none in both. Both turn with the Barricade. **Adjacent always includes the corners** (a rule for
   all content; every other "adjacent" in the Revelators' content is a circle of radius 1, which has them).
3. **Decompose as a toggle** (agreed as proposed): it switches when the planning phase ends, as every planning ability
   executes (so the opponent learns of it then): on, its buff starts, the first 15 damage at that turn's action phase
   start; off, the buff is removed, no damage. It is the Barricade's planned action (every active ability's is). No
   cooldown or cost (the data has none). Silenced, a switched-on toggle stays on (what it applied stays, as a passive's
   on-birth effects do), and a pending switch is cancelled and refunded (as for every active ability).
4. **The high ground bonus** (agreed as proposed): every unit on a structure's high ground, of any player (as the search
   says), however it got there (moving, dragged or carried, pushed, teleported, created); gone when it leaves, falls
   (the structure destroyed) or dies. A larger unit standing partly on high ground counts by its own level
   (`Unit.IsOnHighGround`), as its vision does. Two high grounds under a unit give one buff (it doesn't stack).
5. **The Slave's Repair works; its interruption is a bug fix, not content:** out of the plan's steps ("Bugs found
   along the way"). A repair queues itself for the next turn and can be cancelled, as a build can; damage doesn't
   interrupt it.
6. **Icons** (agreed) from the concept art's icon sheets for the new abilities and buffs (Caltrops has one), shown
   before committing.
7. **Starting entities for testing** (agreed): an Outpost (step 4) joins the Revelators' starting entities, so the bot
   games play it from the first turn. The Obelisk stays a build (as a starting entity it needs Celestium next to it, or
   it is left out). **The Barricade stays a build too** (the user, 2026-12-25): as a starting entity, the units placed
   next to its spikes were hurt when setup turn 0's action phase started (5, doubled by the early population
   overflow), killing the Slave and the Gorger.
8. **The weapon exchange** (the user): three abilities on the Shack (3 melee → 1 ranged, 2 ranged → 1 special, 1
   special → 2 melee). Queued in a planning phase, an exchange reserves its input weapons; the Shack works on it through
   the action phase; at its end the output is given, or waits until there is free storage, as the weapon producers do;
   while it waits, the Shack's planning abilities are disabled, so another exchange can't be queued. How: design 5.
9. **The weapon exchange's details** (the user, 2026-12-25):
   - **Flags stay on buffs:** a buff changes its actor's state and stats; spreading that into other behaviours would
     blur which behaviour is for which job, and taken further would end in one behaviour holding everything. So the
     exchange's flag is on a buff, which ends when the exchange's income has given its output.
   - **The buff waits for the income** (agreed as recommended): it ends on a new trigger event, one of its entity's
     behaviours ended (`EntityBehaviourEnded`), when its validators find the income gone from the Shack
     (`BehaviourCondition`, `DoesNotExist`, on its owner: a behaviour's trigger validates with its owner as the
     initiator), `removeOnConditionsMet`. It ends however the income goes (paid out, removed, its owner destroyed), and
     the income knows nothing of it. Not chosen: the income removing the buff when it pays out (it misses an income
     removed another way).
   - **One buff for the three exchanges** (the user): each exchange applies its own income and the same buff (not
     stacking), whose three validators (all must pass) each find one of the three incomes absent (a validator's
     conditions: any must pass). Data only; the buff names every exchange's income, data that must agree (the content
     check sees only that the names exist).
   - **Cancelling, losing, silencing** (agreed as proposed): an exchange can be cancelled (and is refunded) only in the
     planning phase it was queued in; after that its input is spent. The Shack destroyed while it waits: nothing
     arrives. Silenced: it still arrives (silencing stops abilities, not what they started).
   - **Who waits when the storage is short** (agreed as proposed): the exchange's output and the producers' weapons by
     the producers' rule (the most valuable kind waits first, then the smallest provider).
   - **A Shack among the Revelators' starting entities** (agreed), with their 4 starting melee weapons to exchange.

## Open questions

1. **Names and descriptions:** proposed in step 5's PR (e.g. "Exchange For Ranged Weapon"), the user's to change.

## Design

### 1. Celestium Discharge (data, a content check)

- Data: the long search heals 5, the short one heals 15 and applies the debuff, whose three changes are `SubtractMax`;
  the ability on the Obelisk.
- **Content check** (`RealContentTests`): a buff's change to a current amount (`AddCurrent`, `SubtractCurrent`,
  `SetCurrent`, `MultiplyCurrent`) names a stat that has one on some actor declaring it, so a change that can do nothing
  doesn't pass silently (rule 6: two pieces of data that must agree, with nothing checking it).
- No core change expected; a gap a structure's planning-phase instant meets is fixed in the core, with its scenario.

### 2. Custom areas turning with their actor; Protective Shield and Caltrops (core, data)

- `ShapeExtensions.GetPositionsForCustom` turns each area with the actor's rotation, about its footprint, for any size
  and any area (non-symmetrical ones included), as `Line` follows it; the data's areas are written for the default
  rotation. Unit tests for each rotation on a 1×1, a 2×1 and a 3×2 actor with a non-symmetrical area. The content's only
  custom areas are the Barricade's two, so nothing else moves.
- An aura judges every entity a move carried (`Unit.Dragging`), as `Collisions` does, and created or dropped units if
  the step finds them missed. Menacing Presence gains it too.
- Data: the shield's and the spikes' areas as decision 2 draws them (their sizes turned to (2,3)), both passives on the
  Barricade.

### 3. Toggle and RemoveBehaviour; Decompose (core, events, bots, engine, data)

- **Core `Toggle`** (its data summary: two modes, switched off first; the cooldown and the cost for switching on only):
  a request switches it the other way; validated like an instant (research, phase, action, the cooldown and the cost
  when switching on, the effects' validators); its focus says which way; executing it runs `OnActivatedEffects` or
  `OnDeactivatedEffects` on its owner (as an instant's effects), flips its mode and starts the cooldown when switched
  on. A pending switch can be cancelled and refunded. Its mode is in the peers' snapshot and follows from the executed
  switches, so saves replay it. Replaced by a modification (`ModifyAbility`), the new ability starts switched off, what
  the old one applied staying (the data has no way to carry a mode over).
- **`RemoveBehaviour`**: removes the named behaviours from its (filtered) targets; by default as a removal (a buff's
  changes given back, `Behaviour.Withdraw`, no final effects), with `TreatAsDeath` as if its duration ran out (its
  final effects and changes). Its `BehaviourOwner` needs `Behaviour.OwnerAllowed`, which the core doesn't read and no
  content uses: neither is implemented, and a content check refuses content setting either, so it can't pass silently
  (a named shortcut, rule 6).
- **Events:** a switch goes through `AbilityExecutionRequestedEvent` with a new focus type (`ToggleFocus`) in
  `GameEventSerializer`'s allowlist: `Save.CurrentGameVersion` is bumped and its commit tagged (rule 4).
- **Player and bots:** `LocalPlayer.UseToggle`; `RandomBot.Use` switches toggles (with a `BotWeights` probability);
  `CommandContracts`: an accepted switch flips the mode on every peer once executed, a refusal says why;
  `BotStatistics`: switches per game.
- **Engine:** `Actor.PopulateAbilities` keeps toggles; `ToggleNode` wired in `Abilities.OnAbilityAdded`: its button
  shows the mode and the description of the next switch, a pending switch as being worked on.
  `docs/abilities.excalidraw` gains the toggle's lifecycle (rule 7).
- Data: Decompose on the Barricade.

### 4. The high ground's collision effects (core)

- A high ground's collision effects run for the units on its high ground as a doodad's run for the units on its tiles
  (`Collisions`), by the search's flags: `AppliedOnEnter` on a unit coming onto its high ground (moved, dragged or
  carried, pushed, teleported, created, placed), `RemovedOnExit` when it leaves (moved or carried off, dropped when the
  high ground goes, destroyed). The chain starts at the high ground's owner. Its tiles are its `HighGroundAreas` on its
  footprint, turned with it, as the pathfinding has them.
- Leaving takes back what the search applied (the behaviours whose chain it started, as a passive's `RemovedOnExit`
  does), unless another high ground the unit stands on applied it too.
- Not run in a dry run (previews don't simulate buffs: gameplay-systems.md, "Damage preview").
- `BotChecks`: after every event, what a high ground's search applied is on exactly the units on that high ground it
  accepts.

### 5. The weapon exchange (core, data)

- **Data**, per exchange: an `Instant` on the Shack (planning phase; its cost the input weapons; one effect applying
  the exchange's two behaviours to the Shack): an `Income` giving the output once, waiting for available storage, and
  the exchanges' shared `Buff` with `PlanningAbilitiesDisabled` lasting until no exchange's income is left (decision
  9).
- **How a turn goes:** queued in the planning phase, the input leaves the stockpile (and its storage) and the Shack's
  action is taken (the exchange is its planned action); cancelled in that phase, both come back. When the planning
  phase ends, the instant executes on every peer: the income is on the Shack, its planning abilities disabled. When
  the action phase ends (at the next planning phase's start, with every income), the ledger gives the output if it fits
  the storage: the income ends and the Shack's planning abilities come back, in time for another exchange in that
  planning phase. If it doesn't fit, it waits for the next planning phase's start, the Shack's abilities disabled until
  then. 3 melee → 1 ranged and 2 ranged → 1 special free room, so they wait only if the storage shrank or the producers
  took it; 1 special → 2 melee needs one space more than it freed.
- **An income given a limited number of times** (`Income`, data and core): how many times it gives before it ends
  (unlimited by default); a time it waits for storage doesn't count. The ledger tells an income it was paid out, and
  the behaviour ends once it has given them all, on every peer (each peer's ledger pays it).
- **A buff ending with the income** (decision 9): a trigger event raised on an entity whenever one of
  its behaviours ends or is removed (`EntityBehaviourEnded`; core `TriggerHandler`, after the behaviour has left its
  owner, so a validator no longer finds it); the exchange's buff ends on it once its validator finds no income. A
  buff with that trigger ending doesn't raise it for itself in a loop (it has left by then).
- **An executed focus is never refunded** (the bug above): cleaning it up when the action phase ends, or disabling its
  ability after it executed (silenced, or the exchange's own buff), refunds nothing; `Instant`, `Target` and `Research`
  refund only what not every peer has paid, as `Build` does. Checked too: disabling it gives no action back.
- **Shown:** the Shack's buttons disabled while it waits (as when silenced); the income on the Shack (what arrives,
  waiting for storage, and the buff); the coming output in the player's income (the resource panel counts incomes).
  No new game event (a trigger event is data, not an `IGameEvent`), so no save version bump.
- **Bots:** they use instants already (`RandomBot.Use`), so they exchange when they have the weapons; `BotChecks`'
  storage invariant ("more stored than the storage holds") covers the output.
- **Done:** as designed; the Shack among the Revelators' starting entities. Scenarios D10 (the gameplay test blueprint's
  Market: two exchanges sharing one buff) cover queuing, cancelling, the input spent once executed, the output given
  once, waiting for storage with the exchanges disabled, and the exchanger destroyed or silenced while it waits. The
  refund fix covers `Instant`, `Target` and `Research`: without
  it, the exchange's own buff refunded the input. The smoke save `weapon-exchange.save`. The exchanges' icons are
  placeholders until step 6.

### What still works when only the data changes (rule 6)

Any heal, buff or debuff from any structure's instant, with the content check for current amounts on any stat; any
custom area on any actor of any size and rotation; any aura noticing whatever a move carries; any toggle on any actor in
either phase, of any effects, cost and cooldown; removing any behaviour from any target, as a removal or as its end; any
high ground's collision effects (the default search and the UEE's own) for any unit, however it gets on or off; any
exchange of any resources at any rate on any actor (the input as the ability's cost, the output as its income), any
income given any number of times, waiting for storage or not; any behaviour ending when any other ends, however it
ends; no cost of any ability type
refunded once paid. Named shortcut: `RemoveBehaviour.BehaviourOwner` and `Behaviour.OwnerAllowed` aren't implemented,
and a content check refuses them.

### Considered and not chosen

- **Decompose without a toggle** (one instant switching it on, another off): the data has a toggle, one button showing
  its mode.
- **The high ground bonus in the attack and vision rules** (+1 when on high ground): it would hard-code the default and
  ignore the collision effects the data gives each high ground (the Watchtower's differ).
- **Four lists of areas, one per rotation:** the same area written four times, free to disagree.
- **The exchange as an income paying its input as its cost** (as the producers pay Celestium): the input would be taken
  at the next planning phase's start, not reserved when queued.
- **The exchange's focus waiting in the Shack's queue** (as a long research holds its structure's action): its output
  would come when a planning phase ends, a turn late, and only the player's peer requeues a focus, so paying out there
  would need a new event.
- **Validators instead of the flag** (an exchange refused while another's income is on the Shack): its buttons wouldn't
  show it, and each exchange would name the others' incomes (data that must agree).
- **Flags on any behaviour** (one income carrying the flag): the user, flags stay on buffs (decision 9).

## Steps (one PR each)

1. **Celestium Discharge** (data, content check, visual data, smoke save). Design 1; decisions 1, 6.
   - Scenarios (H from H28): the units within 5 healed by 5, the adjacent ones (corners included) by 15 with the debuff
     (each stat down 3, back after their third action, reset by a second discharge), of every player; a crippled unit
     not healed; structures untouched; the cooldown until the end of the fourth action phase; the Obelisk's planned
     action on every peer; a continued save.
   - Gameplay test blueprint: a structure whose planning-phase instant heals around it and weakens the adjacent units.
   - Bots: the instant accepted in the report; the Obelisk built in the bot games (its signals).
   - Smoke save `celestium-discharge.save`; the icons; looked at in the game.
   - **Done (#200):** as designed, and the starburst for the ability and its debuff (the user). Found: the debuff
     lasted one action too long (durations count the action going on as "This": 3 actions are `EndOf.Second.Action`,
     now in `EndsAt`'s summary); the content check also caught three UEE buffs changing current amounts of stats
     without one (the Cannon's and Radar's vision, the Vessel's Fortify armour), fixed. Follow-up: the bots rarely
     build an Obelisk (it needs Celestium next to a builder), so the bot report lists the Discharge as never tried.
2. **The Barricade's shield and caltrops** (core, data, visual data, smoke save). Design 2; decisions 2, 6, 7.
   - Core tests: custom areas in each rotation for several sizes. Scenarios (I from I20): a unit around the shield end
     gains +2 ranged armour and loses it when it leaves, also when carried there (a body, a hitched unit); a unit around
     the spikes end hurt by 5 at each action phase's start (an area: a possessed pair hurt once each); the tiles of each
     area as drawn (decision 2) and no other; a turned Barricade's sides turned with it; units on high ground never; a
     continued save.
   - Gameplay test blueprint: a rotatable 2×1 structure with an aura at one end and spikes at the other.
   - `BotChecks`: an aura's buff on exactly the units in its area it accepts, if it stays cheap.
   - Smoke save `barricade.save`; the icons; looked at in the game in each rotation (the areas with the sprites, a
     picture in the PR).
   - **Done:** as designed. Found: the data's two areas had their sizes the other way round (fixed to the user's
     sketch); auras missed carried units (fixed). Decided on the way: the Barricade stays a build (decision 7); the
     round plank shield icon for Protective Shield (drawn after the concept art's wooden shield). Not done: the
     `BotChecks` invariant (left for the review step: the I21 scenarios check the aura on every peer); the bots built
     no Barricade in the step's bot run (it is no starting entity), so the scenarios and the smoke save cover it.
3. **Toggle, RemoveBehaviour and Decompose** (core, events, bots, engine, data, visual data, smoke save). Design 3;
   decisions 3, 6.
   - Scenarios (H): switched on in the planning phase, hurt by 15 at each action phase's start from that turn; switched
     off, no more; refused out of its phase or without its action; a pending switch cancelled and refunded; silenced
     while on, still on; destroyed by its own decay; a save continued with a toggle on. Core tests: `RemoveBehaviour`
     as a removal and as an end; a toggle's cooldown and cost only when switched on; a replaced toggle starting off;
     the content check refusing `BehaviourOwner` and `OwnerAllowed`.
   - The save version bumped and tagged; the bots' case, contract and statistics; the toggle's button looked at in the
     game.
   - Smoke save `decompose.save`.
   - **Done:** as designed, the save version v0.6.7. Found and changed on the way: `Behaviour.OwnerAllowed` is set by
     two UEE behaviours (the Ballista's aim, the Vessel's absorbent field), so only `RemoveBehaviour.BehaviourOwner`
     is refused by the content check and `OwnerAllowed` is a known gap (gameplay-systems.md); a buff renewing itself
     through its final effects (Decompose's) was lost, the new one meeting the ending one (fixed: an ending behaviour
     no longer counts as there, `Behaviour.IsEnding`); the UEE's five `RemoveBehaviour` effects (the machines', the
     Cannon's) now run. The abilities diagram's toggle notes corrected.
4. **The high ground bonus** (core, runner, data, bots). Design 4; decisions 4, 7.
   - Scenarios (F from F30): a unit stepping onto the Citadel's or an Outpost's high ground gains +1 vision and +1
     ranged distance (it attacks a unit 1 farther) and loses them when it steps down; dragged, carried, pushed,
     teleported (the climbing teleport) and created onto it; dropped when the Outpost is destroyed; a larger unit partly
     on it, by its level; an enemy's unit on it too; two high grounds, one buff; a continued save.
   - The Outpost among the Revelators' starting entities (decision 7); `BotChecks`' invariant; looked at in the game
     (the buff, the farther reach).
   - **Done:** as designed, looked at after every applied event (`HighGroundCollisions`), so every way on or off is
     covered without hooking each; the smoke save `high-ground.save`. Scenarios F30 cover climbing and stepping down,
     an enemy's high ground, a destroyed high ground and a continued save; dragged, pushed, teleported and created
     units are covered by the same after-event look rather than a scenario each.
5. **The weapon exchange** (core, data, visual data, smoke save). Design 5; decisions 6, 8, 9.
   - Scenarios (D from D10): queued, the input leaves the stockpile at once and comes back when cancelled in that
     planning phase; the output given at the next planning phase's start, once; the Shack's planning abilities disabled
     from the planning phase's end until it arrives; the storage short: it waits and arrives when there is room, the
     producers' rule deciding who waits; the Shack destroyed while it waits: nothing arrives; silenced: it arrives; a
     cost of consumable resources only not refunded when the turn ends (an instant, a target, a research); a continued
     save. Core tests: an income given a limited number of times; a buff ending when another behaviour ends (paid out,
     removed, its owner destroyed).
   - Gameplay test blueprint: a structure whose planning-phase instants exchange a resource for a stored one, given
     once, waiting for storage, one buff shared by two exchanges disabling its planning abilities while one waits.
   - A Shack among the Revelators' starting entities (decision 9), with their 4 starting melee weapons to exchange;
     the exchanges in the bots' report.
   - Smoke save `weapon-exchange.save`; the icons; looked at in the game (the disabled buttons, the income on the
     Shack, the resource panel).
6. **No placeholder icons left** (visual data, a visual check). Decision 6 for the icons; the user, 2026-12-25.
   - **Where things stand** (on #200's branch): the placeholder (`Icon.Placeholder`) is the Build icon
     (`icon_ability_build.png`), so it can't be told apart from a deliberate Build icon. Every Revelators unit and
     structure has a sprite of its own and every research an icon of its own. Still on the placeholder, of the
     abilities and behaviours their entities reach: 16 abilities (the Citadel's Executive Stash, Ascendable, High
     Ground and Promote Goons; the Outpost's Ascendable and High Ground; the Shack's Accommodation; the Smith's,
     Fletcher's and Alchemy's weapon production; the Depot's Weapon Storage; the Workshop's Research; the Slave's
     Build; the shared Passive, Scraps and Celestium Income) and 17 behaviours (their incomes, the ascendables and
     high grounds, the buildables of the Hut, the Obelisk, a building structure and a unit in production). Steps 2 to
     5 add their own icons (decision 6), so the list is taken again when this step starts.
   - First: which of them a player sees (a behaviour without a panel icon, or an ability without a button, needs
     none), and whether the Build abilities keep the Build icon; the placeholder gets an image of its own (a plain
     marker), so a deliberate Build icon and a missing one differ.
   - The icons from the concept art's icon sheets, shown to the user before committing (several may share one, as
     the Discharge and its debuff do).
   - **Visual check** (`RealVisualsTests`): no ability or behaviour of the Revelators' content that a player sees
     uses the placeholder (their entities' abilities followed through effects and behaviours); the UEE left out until
     its milestone.
   - Looked at in the game: the Citadel's, a production structure's and a building's panels.
   - **Done** (the user, 2026-12-25: resource icons repurposed in black and white; the exchanges as their resources
     with an arrow between them): every Revelators placeholder replaced. The resource sprites made white silhouettes
     (`icon_resource_*`: Scraps as a drawn cog, the sprite's top-down gear unreadable at 32 px) for the incomes, the
     productions and the Depot; pairs of them for the Passive Income (Scraps and Celestium) and the Executive Stash
     (the population masks and the weapons); the exchanges input → output, the sword and bow stood upright; a drawn
     arrow circle for the Exchanging buff; a drawn book (a spine, the faith book's triangle on its cover, a solid line
     under its pages) for the Workshop's Research; drawn stairs for the Citadel's and the Outpost's Ascendable (the
     climb hook stays the Camou's); the high ground icon cleaned up (its dripping columns made straight) for their High
     Ground and the shared High Ground Buff; the Build icon kept on purpose for Promote Goons and the buildables; the
     placeholder a question mark in a dashed frame (the user, 2026-12-25: stairs, no drips, a stylized book). The visual check
     `WhatTheRevelatorsShow_ShouldHaveIconsOfItsOwn_NotThePlaceholder`. Looked at: the Citadel's, Shack's, Workshop's
     and Outpost's panels.
7. **The hard-coded solutions review** (always before the clean-up, `/implementation-plan`): the whole change (steps 1
   to 6) read against rule 6. Above all: custom areas for any actor, size and rotation; the toggle for any effects,
   phase and owner; `RemoveBehaviour`'s fields; the high ground's collision effects for any search and any way on or
   off; the limited income for any resources; a behaviour ending with any other; refunds for every ability type; the
   content checks; nothing naming the Barricade's, the Obelisk's or the Shack's content. Recorded here.
   - **Found and fixed:**
     - **Disabling an ability gave back an action already spent** (the item "disabling it gives no action back" of
       design 5): disabling cancelled every focus, executed ones too, so its owner stopped working on it and was back
       in the action phase's initiative (a Fighter's Rally executed, then hexed). Disabling now cancels only the focuses
       still to execute (and a looping ability's, ending its loop); an executed one stays queued until its phase's
       clean-up (`ActiveAbilityLifecycle.HasExecuted`). Scenario H31 fails on the old code. It reaches every ability
       type; a self-disabling exchange on a unit (only data changed) would have given the unit an action-phase turn.
     - **The high ground's collision effects were searches only, silently** (`HighGroundCollisions.SearchesOf` dropped
       any other effect, though the data's summary allowed "different effects"). Decided (the user, 2026-12-25): refused
       and explicit, the property renamed `HighGround.OnCollisionSearchEffects`, its summary saying why a search (who is
       on it, when what it applies comes and goes; its own effects can be any), and content check
       `EveryHighGroundsCollisionEffect_ShouldBeASearch`.
     - **The custom areas' rotation count** duplicated `CountTo` (as `HighGroundProvider` uses it): replaced.
     - **Data that must agree, checked:** the exchanges' shared buff names every exchange's income. Content check
       `ABehaviourWaitingForTheOnesAppliedWithIt_ShouldNameEachOfThem`: any behaviour ending on `EntityBehaviourEnded`
       when its `DoesNotExist` conditions pass must name every behaviour applied with it (it fails with one income
       left out).
   - **Checked and kept:** custom areas for any size and rotation (unit tests on 1×1, 2×1 and 3×2 in each rotation); an
     aura judging whatever a move carries; the toggle for any effects, phase, cost and cooldown; `RemoveBehaviour`'s
     filters and both ways of removing (`BehaviourOwner` the named shortcut, refused by a content check); an income
     given any number of times for any resources, counted only in a phase's income; a behaviour ending with any other
     (`EntityBehaviourEnded`, validated with its owner as the initiator); refunds alike for every ability type (only
     what not every peer has paid); the content checks (current amounts, both toggle descriptions, removal owners); no
     code naming this plan's content (none found in core, engine, runner or AI); the Repair fix (#199: any ability
     disabled by any flag interrupts its chains).
   - **Considered and left out:** `BotChecks`' aura invariant (step 2): an aura's activations are requested by its
     owner's peer and arrive as later events, so what it tracks lags a fresh search between a move and its activation;
     a check after every event would flag that lag (it needs the bots' sync points). The I21 scenarios check the aura
     on every peer.
   - **For the clean-up:** #207 (from `main`) adds `Target.HasExecuted` for `BotChecks`; with this step's
     `ActiveAbilityLifecycle.HasExecuted` (every ability type) both merged, keep the lifecycle's and let `BotChecks`
     use it.
8. **Clean-up** (always last, `/implementation-plan`): what lasts into gameplay-systems.md (custom areas turning,
   toggles, removing behaviours, the high ground's collision effects, limited incomes, a behaviour ending with another,
   flags only on buffs and why, refunds, the decided rules, adjacency with corners among them), testing.md (the
   blueprint's new concepts), visual-identity.md (the placeholder icon and the visual check) and architecture.md if a
   process changed; delete this plan and its references; trim the context files.

Each step is verified on its own (`/verify` with the bot report read, the smoke test, `/look-at-the-game` for what it
draws) and lists in its PR the manual verification steps and the scenarios covering them.

## Bugs found along the way

- **The Slave's Repair can't be interrupted** (decision 5): fixed in #199, outside the plan's steps.
  `OriginIsInterrupted` is raised when a change of flags disables an ability of the chain's origin (silenced, stunned,
  its phase's abilities disabled), not on damage; the Repair's buff also ends when its Slave is destroyed.
- **A cost made only of consumable resources is refunded after it was paid** ("Where things stand", the weapon
  exchange): fixed in step 5 (design 5), the exchange being the first real content it reaches.
- **A Target whose own effects destroyed its target left its executed focus queued on the gone entity** (step 6's bot
  games: a Roach's Corrosive Spit killing a Horrior; `BotChecks` "References: a queued focus on an entity that is
  gone"): fixed in its own PR from `main` (scenario H30), the focus leaving the queue spent.

## Later (not in this plan)

- The UEE's high grounds' own effects (Watchtower, Bastion) and any toggles of theirs, with the UEE's content (the next
  milestone).
- The Revelators' empty descriptions (the faction, the Citadel, Leader, Pyre, Big Bad Bull, Mummy, Roach, Parasite):
  text for the user to write, if wanted.
- The Trello card "Research should consume caster's action" (no description): the Workshop's research already takes its
  action (`AbilityValidator.ActorHasEnoughAction`); what is wrong is the user's to say.
