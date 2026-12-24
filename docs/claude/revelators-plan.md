# Plan: the rest of the Revelators' structures and abilities

Status: **proposed (2026-12-24), waiting for the user's decisions ("Decisions to take"). Builds on the open Parasite
PRs #192 to #196.**

## Goal

Every Revelators structure and ability in the data does what its description says (the Trello milestone "All content
for Revelators"), on every peer, in saves and replays, played by the bots, covered by runner scenarios. With the open
PRs every Revelators unit has all of its abilities; what is left is on the structures, plus two silent gaps and one
piece of content the data doesn't have yet:

1. **The Obelisk's Celestium Discharge** (commented out): heals the units around the Obelisk, the adjacent ones more,
   but weakened for 3 actions.
2. **The Barricade's Protective Shield and Caltrops** (commented out): +2 ranged armour for the units next to its
   shield, 5 pure damage at each action phase's start for the units next to its spikes; both sides turn with the
   Barricade.
3. **The Barricade's Decompose** (commented out): switched on, the Barricade takes 15 pure damage at each action
   phase's start, until it is switched off.
4. **The high ground bonus** of the Citadel and the Outpost: +1 vision and +1 ranged attack distance for every unit on
   their high ground (today the high ground works for movement; the bonus never applies).
5. **The Slave's Repair "can be interrupted"**: the data's trigger for it is never raised, so a repair is never
   interrupted.
6. **The weapon exchange** (Trello, "Content: exchange one resource to another"): weapons exchanged for others over a
   turn; new content, to design with the user.

Built generic (rule 6): an area of any shape turning with any actor, a toggle of any effects, removing any behaviour,
any high ground's collision effects for any unit, an interrupted origin for any behaviour, the exchange as data.

## Based on the open PRs

- The open PRs are the Parasite plan's steps 1 to 5, stacked: #192 → #193 → #194 → #195 → #196
  (`feature/parasite-review`). With #195 the Parasite's Paralysing Grasp, the last commented-out unit ability, is on.
  The Parasite plan's clean-up (its step 6) is still to come; it can go in parallel with this plan (they share only
  CLAUDE.md's doc table and gameplay-systems.md's "Known gaps").
- This plan's steps branch from `feature/parasite-review` while #196 is open ("Depends on #196"), each from the
  previous step's branch (all regenerate `data.json` and touch the same docs and test files), and from `main` once the
  chain is merged.
- What they bring that this plan uses: the area marks (Caltrops' damage is already marked `AreaOfEffect`, #193);
  `Behaviour.Withdraw`, which gives back a buff's flags and changes when it is removed before it ends (#193; used by
  `RemoveBehaviour`); bodies, whose carried member an aura must notice (#192, design 2); the forced attack's bot case,
  contract and statistics (#194) as the model for a new command; `RealContentTests` asking that a choice in the data is
  acted on (#196), the model for this plan's content checks.
- Scenario numbers continue after theirs (C14, D8, E11, F29, G9, H27, I19, J3, K6): this plan's scenarios start at
  D9, F30, H28 and I20.

## Where things stand (on `feature/parasite-review`)

| Revelators entity | State |
|---|---|
| Citadel | Passive Income, Executive Stash, Ascendable and Promote Goons work. High Ground: the high ground works, its bonus doesn't (below) |
| Hut, Shack, Smith, Fletcher, Alchemy, Depot, Workshop | Work: incomes (with a cost, waiting for storage, updated at once), research |
| Obelisk | Its build and Celestium Income (with its diminishing return) work; Celestium Discharge is commented out |
| Outpost | Ascendable (closing for enemies) works; High Ground as the Citadel's |
| Barricade | Only its build; Protective Shield, Caltrops and Decompose are commented out |
| Units (Slave, Leader, Quickdraw, Gorger, Camou, Shaman, Pyre, Big Bad Bull, Mummy, Roach, Parasite) | Every ability on and working, but the Slave's Repair's interruption (below) |

Found by reading every Revelators ability's data against the core's handlers (each effect, behaviour, trigger event,
condition, filter, search flag and modification it reaches: all handled but the two gaps below), the Trello board (the
milestone card has no description; "Content: exchange one resource to another" is the only Revelators content card left
in To Do) and the design document (nothing on single structures: the data's descriptions are the rule).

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

**The Barricade** (2×1, rotatable, drawn with a front and a back sprite):
- Protective Shield: a passive's periodic search (units of every player, low ground only; applied on entering and at
  each action phase's start, removed on leaving) giving +2 ranged armour. Caltrops: a periodic search at each action
  phase's start dealing 5 pure damage. Their flags are handled (`Passive`), as for the Leader's Menacing Presence.
- **Custom areas don't turn:** `ShapeExtensions.GetPositionsForCustom` ignores the actor's rotation ("TODO implement
  rotation"), so a turned Barricade's shield and spikes would stay where they were.
- **The data's areas don't fit a 2×1 Barricade:** relative to its first tile, the shield is (−1,−1) 3×2 and the spikes
  (1,−1) 3×2: they overlap on two tiles (one of them the Barricade's own), and neither lies along a long side. They
  look written for an older 1×1 Barricade (its sprites are still in `assets`).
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

**The Slave's Repair:** a planned action (the Slave sits out the action phase) looping each turn until the structure is
whole; its buff gives +1 health when the next planning phase starts and is removed without it when its origin is
interrupted (`OriginIsInterrupted`, `removeOnConditionsMet`). **The core never raises that event** (`TriggerHandler`),
so a Slave killed, silenced or pushed away meanwhile still repairs. The UEE's Engineer uses the same event.

**The weapon exchange:** nothing in the data. The card: Revelators need a way to convert weapons to balance their
amounts, and an exchange takes a full turn; its rates "could be something like" 3 melee → 1 ranged, 2 ranged → 1
special, 1 special → 2 melee. A gain isn't held to storage today (`ResourceLedger.RequestGain` adds whatever it is
given), production waits for free storage (`Income.WaitForAvailableStorage`), and the bots check that no player stores
more than its storage holds (`BotChecks`).

## Decisions to take (proposed)

1. **Celestium Discharge's heals are `Heal` effects** (proposed), so a unit that can't be healed isn't, and they show as
   heals; the short search heals 15 and applies the debuff, and the two heal buffs go. The debuff's changes become
   `SubtractMax` (a fix: as written they do nothing). Every unit around is healed, enemies too, as the data says ("all
   nearby units").
2. **The Barricade's sides** (proposed): the shield on one long side, the spikes on the other (which is which as its
   front and back sprites show, looked at in the game before the data is written); "adjacent" is the tiles along that
   side, corners included (four for a 2×1 Barricade); its short ends are in neither. Both written once for the default
   rotation and turned with the Barricade.
3. **Decompose as a toggle** (proposed): it switches when the planning phase ends, as every planning ability executes
   (so the opponent learns of it then): on, its buff starts, the first 15 damage at that turn's action phase start; off,
   the buff is removed, no damage. It is the Barricade's planned action (every active ability's is). No cooldown or cost
   (the data has none). Silenced, a switched-on toggle stays on (what it applied stays, as a passive's on-birth effects
   do), and a pending switch is cancelled and refunded (as for every active ability).
4. **The high ground bonus** (proposed): every unit on a structure's high ground, of any player (as the search says),
   however it got there (moving, dragged or carried, pushed, teleported, created); gone when it leaves, falls (the
   structure destroyed) or dies. A larger unit standing partly on high ground counts by its own level
   (`Unit.IsOnHighGround`), as its vision does. Two high grounds under a unit give one buff (it doesn't stack).
5. **What interrupts a repair**, one of:
   - (a) its origin, the Slave, destroyed: the data can say it with `OriginIsDestroyed` (as Manual Labour does), no new
     rule;
   - (b) destroyed, or the ability that applied the repair stopped (silenced, possessed, cancelled) before the repair
     ends;
   - (c) (b), or the Slave damaged (proposed: "interrupted" reads as more than dying, and while the Slave sits out the
     action phase, a hit is how the opponent interrupts it).
6. **The weapon exchange** (proposed, all open to the user):
   - Where: at the Depot, which stores the weapons. Alternatives: the Citadel, or each weapon structure (Smith,
     Fletcher, Alchemy) making its own weapon out of another.
   - How: one ability per exchange, each a planning-phase `Instant` costing the weapons given, whose effect puts a buff
     on the Depot ending at the next planning phase's start, its final effect gaining the weapons (`ModifyPlayer`): data
     only. One exchange per Depot per turn (its planned action).
   - The card's rates, to confirm.
   - Storage: refused when what it gains wouldn't fit once its cost is paid (only 1 special → 2 melee can need room).
     The data can't say "free storage" yet: a new `ResourceCondition` flag for it, or, the alternative, every gain held
     to storage (a change to `ModifyPlayer`, which today overfills it).
7. **Icons** from the concept art's icon sheets for the new abilities and buffs (Caltrops has one), as in the previous
   plans, shown before committing.
8. **Starting entities for testing** (proposed): a Barricade (step 2) and an Outpost (step 4) join the Revelators'
   starting entities, so the bot games play the shield, the caltrops, Decompose and the high ground from the first
   turn. The Obelisk stays a build (as a starting entity it needs Celestium next to it, or it is left out).
9. **The order** of the steps: proposed as listed below. Steps 1 to 6 don't depend on each other, so any order works,
   the review and the clean-up last.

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
- Data: the shield's and the spikes' areas as decided (decision 2), both passives on the Barricade.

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

### 5. An interrupted origin (core)

- `OriginIsInterrupted` raised for a behaviour whose origin is interrupted, as decided (decision 5): with (b), when the
  focus of the ability that started its chain is cancelled or disabled before the behaviour ends (the chain knows its
  origin and its ability, `EffectChain`), or its origin is destroyed; with (c), also when its origin takes damage. No
  content is named, and the UEE's Engineer gets it too.

### 6. The weapon exchange (data, maybe a condition)

- As decided (decision 6); data only if the storage question is answered without a new condition.

### What still works when only the data changes (rule 6)

Any heal, buff or debuff from any structure's instant, with the content check for current amounts on any stat; any
custom area on any actor of any size and rotation; any aura noticing whatever a move carries; any toggle on any actor in
either phase, of any effects, cost and cooldown; removing any behaviour from any target, as a removal or as its end; any
high ground's collision effects (the default search and the UEE's own) for any unit, however it gets on or off; the
interruption for any behaviour with that trigger; the exchange's rates, resources and structure. Named shortcut:
`RemoveBehaviour.BehaviourOwner` and `Behaviour.OwnerAllowed` aren't implemented, and a content check refuses them.

### Considered and not chosen

- **Decompose without a toggle** (one instant switching it on, another off): the data has a toggle, one button showing
  its mode.
- **The high ground bonus in the attack and vision rules** (+1 when on high ground): it would hard-code the default and
  ignore the collision effects the data gives each high ground (the Watchtower's differ).
- **Four lists of areas, one per rotation:** the same area written four times, free to disagree.
- **A selection ability for the exchange** (one button and a list, like research): a new ability type and its panel,
  where three instants are data.

## Steps (one PR each)

1. **Celestium Discharge** (data, content check, visual data, smoke save). Design 1; decisions 1, 7.
   - Scenarios (H from H28): the units within 5 healed by 5, the adjacent ones by 15 with the debuff (each stat down 3,
     back after their third action, reset by a second discharge), of every player; a crippled unit not healed;
     structures untouched; the cooldown until the end of the fourth action phase; the Obelisk's planned action on
     every peer; a continued save.
   - Gameplay test blueprint: a structure whose planning-phase instant heals around it and weakens the adjacent units.
   - Bots: the instant accepted in the report; the Obelisk built in the bot games (its signals).
   - Smoke save `celestium-discharge.save`; the icons; looked at in the game.
2. **The Barricade's shield and caltrops** (core, data, visual data, smoke save). Design 2; decisions 2, 7, 8.
   - Core tests: custom areas in each rotation for several sizes. Scenarios (I from I20): a unit next to the shield
     gains +2 ranged armour and loses it when it leaves, also when carried there (a body, a hitched unit); a unit next
     to the spikes hurt by 5 at each action phase's start (an area: a possessed pair hurt once each); a turned
     Barricade's sides turned with it; units on high ground never; a continued save.
   - Gameplay test blueprint: a rotatable 2×1 structure with an aura along one side and spikes along the other.
   - The Barricade among the Revelators' starting entities (decision 8). `BotChecks`: an aura's buff on exactly the
     units in its area it accepts, if it stays cheap.
   - Smoke save `barricade.save`; the icons; the sides looked at in the game in each rotation before the data is
     written.
3. **Toggle, RemoveBehaviour and Decompose** (core, events, bots, engine, data, visual data, smoke save). Design 3;
   decisions 3, 7.
   - Scenarios (H): switched on in the planning phase, hurt by 15 at each action phase's start from that turn; switched
     off, no more; refused out of its phase or without its action; a pending switch cancelled and refunded; silenced
     while on, still on; destroyed by its own decay; a save continued with a toggle on. Core tests: `RemoveBehaviour`
     as a removal and as an end; a toggle's cooldown and cost only when switched on; a replaced toggle starting off;
     the content check refusing `BehaviourOwner` and `OwnerAllowed`.
   - The save version bumped and tagged; the bots' case, contract and statistics; the toggle's button looked at in the
     game.
   - Smoke save `decompose.save`.
4. **The high ground bonus** (core, runner, data, bots). Design 4; decisions 4, 8.
   - Scenarios (F from F30): a unit stepping onto the Citadel's or an Outpost's high ground gains +1 vision and +1
     ranged distance (it attacks a unit 1 farther) and loses them when it steps down; dragged, carried, pushed,
     teleported (the climbing teleport) and created onto it; dropped when the Outpost is destroyed; a larger unit partly
     on it, by its level; an enemy's unit on it too; two high grounds, one buff; a continued save.
   - The Outpost among the Revelators' starting entities (decision 8); `BotChecks`' invariant; looked at in the game
     (the buff, the farther reach).
5. **An interrupted repair** (core, runner). Design 5; decision 5.
   - Scenarios (I): a repair interrupted as decided, giving no health; an uninterrupted one still repairing; two Slaves
     repairing, one interrupted.
6. **The weapon exchange** (data, maybe a condition, visual data, smoke save). Design 6; decisions 6, 7.
   - Scenarios (D from D9): each exchange paid when the planning phase ends and its weapons gained at the next planning
     phase's start; refused when storage is short (or as decided); one per Depot per turn.
7. **The hard-coded solutions review** (always before the clean-up, `/implementation-plan`): the whole change (steps 1
   to 6) read against rule 6. Above all: custom areas for any actor, size and rotation; the toggle for any effects,
   phase and owner; `RemoveBehaviour`'s fields; the high ground's collision effects for any search and any way on or
   off; the interruption with no content named; the content checks; nothing naming the Barricade's, the Obelisk's, the
   Slave's or the Depot's content. Recorded here.
8. **Clean-up** (always last, `/implementation-plan`): what lasts into gameplay-systems.md (custom areas turning,
   toggles, removing behaviours, the high ground's collision effects, interruptions, the decided rules), testing.md (the
   blueprint's new concepts) and architecture.md if a process changed; delete this plan and its references; trim the
   context files.

Each step is verified on its own (`/verify` with the bot report read, the smoke test, `/look-at-the-game` for what it
draws) and lists in its PR the manual verification steps and the scenarios covering them.

## Later (not in this plan)

- The UEE's high grounds' own effects (Watchtower, Bastion) and any toggles of theirs, with the UEE's content (the next
  milestone).
- The Revelators' empty descriptions (the faction, the Citadel, Leader, Pyre, Big Bad Bull, Mummy, Roach, Parasite):
  text for the user to write, if wanted.
- The Trello card "Research should consume caster's action" (no description): the Workshop's research already takes its
  action (`AbilityValidator.ActorHasEnoughAction`); what is wrong is the user's to say.
