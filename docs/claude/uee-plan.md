# Plan: the rest of the UEE (Power, every structure, the Vessel, the Omen)

Status: **agreed with the user 2026-12-29**, the texts in "Descriptions" as they edited them. Steps 1
to 10 are done, step 11 (the clean-up) is next.

## Goal

The 23 UEE abilities still switched off do what their descriptions say, on every peer, in saves and replays, played by
the bots, covered by runner scenarios; and everything a player can read has a text, the Revelators' included. With them
the UEE's content is complete.

1. **Power:** the cores provide it around them, Power Poles pass it on; most structures are built on it, and they and
   the Radar need it: without it they lose their abilities and 5 Health a turn. The Collector and the Extractor give
   more with it. The UEE loses when its core is destroyed.
2. **The Power Pole and the Temple:** shields regenerated around a pole, its improved grid; the Temple's Movement for
   the units around it and its Faith (Initiative for every unit).
3. **The cores:** Battery Core to Fusion Core to Celestium Core, Defence Protocol, Heightened Conductivity.
4. **Training and research:** the Military Base, the Factory, the Laboratory, the Armoury.
5. **The Vessel:** Absorbent Field (takes half the damage of the units around it) and Fortify (armour around it).
6. **The Omen:** Rendition (a ghostly copy of an enemy unit, whose hurt is the unit's too).
7. **Descriptions:** what each unit and structure is for, blank today in most menus it is picked from.

Not in it: dragging a line of walls (decided earlier), `Produce`, balance (costs and numbers stay as the data has them).

## Dependencies on open work

- **Scenario numbers:** the next free ones when a step starts; today C17, D20, E20, F46, G15, H43, I35, J6, L13.

## Where things stand (2026-12-29)

| | State |
|---|---|
| Power | *Done in steps 1 and 2.* Before: structures were built anywhere in vision, and the UEE lost nothing with its core |
| Cores | *Done in step 4.* Before: the upgraded cores couldn't be reached in a game |
| Military Base, Factory, Laboratory, Armoury | *Done in step 5.* Before: built and drawn, with nothing to do |
| Collector, Extractor, Power Pole, Temple | *Done in steps 2 and 3.* Before: only the Collector's and the Extractor's incomes worked |
| Vessel | Operated by 3 Engineers, moves and attacks; both abilities *done in steps 6 and 7* |
| Omen | *Done in step 8.* Before: two plain attacks; in nobody's starting entities |
| Descriptions | *Done in step 1.* Before: blank on 28 of the 43 units and structures picked from a menu ("Descriptions") |
| Icons | *Done in step 10.* Before: 44 abilities, 56 behaviours and 8 researches on the placeholder, all of them the UEE's |

Every ability's data was read against the core's handlers; those the rules can run were then switched on in memory and
played headlessly on the real content (what was seen there is marked *run*). The descriptions are taken as the rule.

**Works as data already** (*run*): all three Trains (over several turns, a 2×2 Vessel in the Factory's 2×2 exit), the
Armoury's Research, Defence Protocol (three hits, each reduced by armour, its preview the same), Excess Distribution,
the pole's abilities turning into the improved ones, Faith's Initiative.

**Missing or wrong in the rules:**
- A mask condition passes both ways (`Exists` and `DoesNotExist`), and a trigger on a phase's start never looks at its
  validators. With Power Dependency on, an Armoury beside its core lost 5 Health and its abilities every turn (*run*).
- As the data has it, a Power Pole would stand on its own Power and never lack it, so its Power Dependency would never
  act.
- **An instant whose cost takes several turns pays its Scraps again every turn, and the two players' games part**
  (*run*, the core upgrade); a targeted ability has the same code. Only builds, researches and toggles pay once.
- An effect of a type that isn't implemented crashes the game: the core upgrade as it completes (`ModifyResearch`), the
  Omen's Rendition as it is used (`ExecuteAbility`) (*run*). Effects can't create structures either.
- A unit in training stays on the map forever, unfinished, when its producer is destroyed (*run*).
- A research cancelled by its Armoury losing its abilities loses its progress and its Scraps (*run*: 28 of 70
  Celestium).
- An interception's sharing (`ShareWith`, `AmountShared`, `ReduceByTheSharedAmount`) isn't implemented: Absorbent Field
  does nothing.
- With two Vessels, a unit leaving one field keeps that Vessel's interception while the other still covers it (*run*).
- A doodad's periodic effect isn't implemented (Fortify), nor is a doodad that can be attacked (the rendition): only
  actors can be hurt.
- **On `main` today:** a starting structure is judged before it is turned, so the UEE's Gate stands on its Battery Core
  whenever the UEE starts in the top left of the standard map (*run*).

**Slips in the data against the descriptions:**
- The Temple's +2 Movement is never taken back (a Horrior went from 4 to 14 in four turns, *run*) and can't be used in
  the action phase it comes in, as it raises the maximum only. Its search misses a unit below another.
- The improved pole keeps its old grid's behaviour beside the new one; Heightened Conductivity can be bought again and
  again; Power Generator speaks of the Battery Core on all three cores.
- Absorbent Field covers its own Vessel too, and reaches units only when somebody moves, so not one trained or standing
  there (*run*).
- Fortify's area is 7×7, which reaches 2 tiles on one side of the 2×2 Vessel and 3 on the other; it stays forever once
  its Vessel is destroyed (*run*); its armour ends at each unit's own next action, not at the Vessel's.
- The Omen: the slow has another behaviour's id, the effect applying it doesn't exist, and it lasts one action too long;
  the rendition's interception has another behaviour's name; the blast also hits the unit it comes from, and misses a
  unit below another (the Gorger's, the Mortar's and the Cannon's look on both levels).

**Tried out** in throwaway copies of the rules:
- the Power network of design 1: a chain of poles cut and rebuilt, 48 bot games with Power on, half with shuffled
  delivery: no diverging peers, no broken check, and the bots still built their bases;
- the core upgraded as the UEE's only entity left: the game goes on, and is lost once the new core is destroyed;
- the whole damage pipeline moved out of `Actor` into one class (design 6): all 1,200 core tests pass as they are but
  for type names;
- a hit of 9 on a unit under two Vessels that cover each other too: 4 on it, 5 on each Vessel, the preview the same;
- the rendition as a doodad with a second aim (design 8), of 1×1, 2×2 and 3×3 units: attacked, hit by an area, pushed
  and destroyed; then 50 bot games with 70 of them, which were hit, marked, stood in goo and on high ground, were leapt
  onto by a Parasite and covered by the enemy's own Vessels: no new problem.

## Decisions (agreed with the user 2026-12-29, 12 open)

1. **Power runs in chains.** A Power Pole passes Power on only while it stands on Power that comes, through any chain of
   poles, from a core. Cut off, it goes dark at once with everything behind it, and dies in the second action phase (6
   Health, 5 lost each time).
2. **One tile on Power is enough**, to build a structure and to keep it powered. Allies share Power, enemies don't.
3. **A Temple without Power gives no Faith** (its ability is disabled; as the data has it, only its Movement would
   stop).
4. **An upgraded core is a new one:** full Health and Shields whatever the old one had lost (as decided for the mounting
   Horrior), so an upgrade also repairs it. But it goes on with what the old core was building. **The UEE never loses
   the game by it** (the user): neither because its old core is gone nor because nothing else of it is on the map.
5. **Training:** a unit in training is lost with its producer. A producer without Power stops; its player takes the unit
   up again (right-click, as an abandoned build) once Power is back.
6. **An interrupted research keeps its progress** and isn't paid twice, whoever interrupts it, for every faction. (Today
   it is lost. Until now nothing disabled a researching structure; losing Power will.)
7. **A hit is reduced once, however many Vessels cover the unit, and each of them takes the reduced amount** (the user's
   rule): 9 Melee Damage on a unit under two Vessels is 4 on the unit and 5 on each Vessel. So nobody has to work out
   which Vessel comes first, and stacking Vessels costs their side. An odd point goes to the Vessels. A Vessel covers
   other Vessels, never itself; what a Vessel takes over isn't shared on (in the example both take the full 5, although
   they may cover each other).
8. **Fortify** covers what is within 3 Distance of the Vessel, the Vessel included, until the start of its next action
   or its destruction. Two fortifications don't add up.
9. **The rendition stays a doodad that stands in as a unit** (the user), an enemy one: of the target's player, with all
   the target's stats, Shields and vision included, so that player sees with it. It can't act. The damage pipeline
   isn't copied for it but moved to one class that actors and such doodads share. Its unit's attributes come along too
   (read into "all stats", the user's to correct), so bonus damage works on it as on its unit.
10. **"50% of all damage done"** is half of the hit as it comes in, before the rendition's armour (one rule with
    Absorbent Field, as the data type says), so hitting the rendition gets around its target's armour.
11. **The rendition's blast** hits the units of the target's side next to the target, not the target. "Adjacent" always
    has the corners in it (decided before: gameplay-systems.md, "Shapes").
12. **Rendition is one ability aimed twice** (the enemy unit, then a tile near it) instead of an ability executing
    another; `RenditionPlacement` and the `ExecuteAbility` type go. The data writes the second aim as a field,
    `Target.PointAreaAfterTarget`, not as a sequence of areas (the user, after comparing them): "The Rendition's second
    aim".
13. **The data slips above** are fixed to their descriptions, which are the source of truth (the user), and the
    Collector's and the Extractor's bonuses follow Power at once instead of at the next action phase's start.
14. **Icons:** step 10 draws every placeholder left, of both factions (the user), so no list of them is kept: what still
    says `Icon.Placeholder` in the visual data is the list.
15. **Starting entities:** a Military Base (step 5) and the Omen (step 8) join the UEE's, so that both are played from
    the first turn. Which testing entities stay for real play is the user's to say at the clean-up.
16. **Names** of new data fields and types, and message texts: as proposed in each step's PR, the user's to change.

## Descriptions

**What a player reads, and what is blank** (looked up in the client's code, the log by a run):

| Text | Shown | Blank today |
|---|---|---|
| Of a unit or structure | Only on hovering it in the menu it is built, trained or promoted from | The UEE's 24 (all of them) and the Revelators' Pyre, Big Bad Bull, Mummy and Parasite |
| The same, of what is in no menu | Nowhere | The three cores, the Leader, the Roach, the Citadel |
| Of an ability | On its button, and in the log when it is used | None with a button. 14 passives without one, shown nowhere |
| Of a behaviour | On its box, and in the log when it comes | Five that end at once: no box, but a line in the log ("Mortar got Reload Buff") with nothing more on hovering it. The two of the core upgrades go (design 4) |
| Of a faction, a tile | Nowhere | All |

**The drafts** follow the Revelators' texts: a unit has a few words on what it is, then what it does and what it is good
against, last what research adds; a structure has one sentence starting with its name. No numbers, which the panel and
the abilities give. Attributes and machines are written small (the user). Armour and Damage are named as their types
are, in every text of the game: Melee and **Ranged**, never "Range" (the user; `StatType.RangedArmour`).

*UEE units:*
- **Horrior:** A sturdy front line fighter. Horriors are slow but hit hard, especially armoured enemies, and withstand
  ranged attacks better when fighting side by side. They can be upgraded to mount hoverboards and turn into Surfers.
- **Surfer:** A fast hoverboard raider. Surfers are fragile but cover long distances and excel at hunting down light
  enemies. When killed, they carry on fighting on foot as Horriors.
- **Marksman:** A long range shooter. Marksmen excel at taking out other ranged units and mark everyone they hit, so
  that the next attack from a different kind of friendly unit deals additional damage.
- **Mortar:** A mobile artillery unit. Mortars blast everyone around their target, friend or foe, and are most effective
  against armoured enemies, but have to reload after every two shots. Their shells can be upgraded to pierce the
  target's armour.
- **Hawk:** A forward scout and support unit. Hawks see farther than other units and extend the attack range of a ranged
  unit next to them. They can be upgraded to heal nearby friendly units.
- **Engineer:** The technical backbone of the UEE. Engineers assemble and operate machines, working together to finish
  them faster and to control them. They can also repair structures and machines, and speed up the mounting of Horriors.
- **Cannon:** A devastating siege machine. Cannons aim at a tile far away, warning everyone before the blast lands, and
  are most effective against structures. They barely move and need three Engineers to operate.
- **Ballista:** A defensive machine built on top of a Watchtower or Bastion. Ballistas cannot move and take time to aim
  at a new target, but then hit it over and over from a long range. They are most effective against giant enemies and
  need one Engineer to operate.
- **Radar:** A stationary reconnaissance machine. Radars reveal distant areas of the map and need one Engineer to
  operate. They can be upgraded to locate enemy units hidden in the fog of war.
- **Vessel:** A massive protective machine. Vessels absorb half of the damage done to friendly units around them and
  need three Engineers to operate. They can be upgraded to fortify nearby units with additional armour.
- **Omen:** An experimental celestial being. Omens create ghostly renditions of enemy units and hurt the originals
  through them, which is most punishing when enemies stay close together. Their own attacks are most effective against
  all biological targets.

*UEE structures:*
- **Collector:** Collector brings Scraps income, which increases when connected to Power, and should be built on top of
  Scraps resources.
- **Extractor:** Extractor provides Celestium income, becomes sturdier when connected to Power, and should be built on
  top of Celestium resources.
- **Power Pole:** Power Pole carries Power farther away from the core and restores Shields of nearby units and
  structures.
- **Temple:** Temple provides Faith, which increases initiative, and helps nearby units to move farther.
- **Military Base:** Military Base trains infantry units.
- **Factory:** Factory trains Engineers and produces Vessels.
- **Laboratory:** Laboratory works on the creation of Omens.
- **Armoury:** Armoury can be used to research various upgrades.
- **Wall:** Wall acts as an obstacle and provides high ground to units on top, reached from Stairs or Gate.
- **Stairs:** Stairs can be climbed to reach Walls and other high ground.
- **Gate:** Gate lets friendly units pass through and climb to high ground, and keeps enemies out until they capture it.
- **Watchtower:** Watchtower provides high ground with far vision and stronger ranged attacks to a unit on top, or holds
  a Ballista.
- **Bastion:** Bastion is the strongest fortification, which protects units on top from ranged attacks and can hold
  Ballistas.

*Revelators units:*
- **Pyre:** A reckless arsonist. Pyres drag a burning cargo, which leaves a path of flames hurting anyone who crosses
  it, and excel at shooting down armoured enemies. They can be upgraded to move through enemy units.
- **Big Bad Bull:** An enormous brawler. Big Bad Bulls strike everyone next to one of their sides, friend or foe,
  pushing them away and hurting those with nowhere to go even more. They are most effective against other giant enemies.
- **Mummy:** A slow breeder of Roaches. Mummies keep spawning short-lived Roaches next to themselves and are best kept
  behind the front line. Their reach can be upgraded to spawn Roaches farther away.
- **Parasite:** A clinging saboteur. Parasites leap onto their target, decide where it goes and force it to attack
  whoever is in range, friend or foe. They can only let go when the target is killed, and all damage done to one is done
  to both.

*Shown nowhere today*, for the day they are:
- **Leader:** The heart of the Revelators, who lose when their Leader dies. Leader weakens the attacks of all units
  nearby, friend or foe, and can sap Obelisks to heal every friendly unit.
- **Roach:** A short-lived attacker spawned by Mummies. Roaches wither away a little more with every action and are most
  effective against mechanical enemies. They can be upgraded to spit acid from a distance.
- **Citadel:** Citadel promotes new units, provides the first Population and storage for Weapons, and can be climbed and
  used as high ground.
- **Battery Core:** Battery Core provides Power, a small income and the construction of other structures. UEE loses when
  it is destroyed.
- **Fusion Core:** Fusion Core provides Power farther away, attacks nearby enemies and unlocks new units and structures.
- **Celestium Core:** Celestium Core provides Power the farthest, attacks nearby enemies harder and unlocks the most
  advanced units and structures.
- **Revelators** (the faction): Mutant war chiefs who thrive on skirmishes and quick counterattacks. Each new unit takes
  up Population and is armed with Weapons from the storage. Revelators lose when their Leader dies.
- **UEE** (the faction): Disciplined engineers who win by supply lines and superior technology. Most of their structures
  depend on Power from the core, whose upgrades unlock better units and research. UEE loses when its core is destroyed.

*Read in the log:*
- **Excess Distribution Buff:** Regenerated +1 Shields from a nearby Power Pole.
- **Reload Buff:** This unit has reloaded to full ammo.
- **Operate Buff:** An Engineer has started operating this machine.

**Slips in texts that are there:** the Extractor's Celestium Income counts "each subsequently constructed Obelisk" (it
becomes "each subsequent construction", as its behaviour says); Power Generator on all cores ("UEE faction loses if this
structure is destroyed."); full stops missing on the Obelisk, Accommodation and Fortify Buff; "defenses" on the Camou.
"Light" on the Quickdraw, small as the others; "Range Armour" (11 times) and "Range Damage" (9) in abilities, behaviours
and the fortification become Ranged. "Md Practice" would read better as "MD Practice".

**Texts that change with the decisions**, each in its step:
- **Power Grid** of the pole (step 3): Passes Power on in 4 Distance while connected to Power itself. (Improved: 6.)
- **Fusion Core Upgrade** (step 4): Upgrade this Battery Core to Fusion Core, which starts with full Health and Shields.
  (The Celestium Core's alike.)
- **Absorbent Field** (step 6): Reduces Melee and Ranged Damage done to other friendly units in 3 Distance by 50% and
  takes the reduced amount instead. Several Vessels covering a unit reduce the damage only once, but each of them takes
  the reduced amount.
- **Fortify** (step 7): Provide +3 Melee Armour and +3 Ranged Armour to all friendly units in 3 Distance, Vessel
  included, until the start of Vessel's next action. Does not stack.
- **Rendition** (step 8): Place a ghostly rendition of a selected enemy unit in 7 Distance to an unoccupied space in 3
  Distance from it. The rendition has the size and all current stats of the selected unit, provides vision to its owner,
  cannot act, can be attacked and stays for 2 action phases or until the selected unit is dead. 50% of all damage done
  to the rendition is done as Pure Damage to the selected unit. If the rendition is destroyed before disappearing, the
  selected unit emits a blast which deals 10 Melee Damage to all adjacent enemies and slows them by 50% until the end of
  their next action.

**Kept so:** a content check that nothing a player can read is blank: what is in a menu, doodads, abilities with a
button, behaviours (the log names every one), researches, resources.

## Design

### 1. Power: masks (core, client, data, visual data)

- **Data:** `MaskProvider.Relays` (false by default, true for the pole's two grids): its owner passes the mask on
  instead of creating it, only while one of its tiles has the mask from another provider, through any chain starting at
  one that doesn't relay. The grids and Power Generator go on; `Mask.MaskBehaviours`, which nothing uses, is refused by
  a content check until content needs it.
- **Masks** (a core rule beside `LastingAreas` and `Locks`, in `Game.Apply` once every applied event is over):
  the covered positions of each mask and team, from the providers in play: first those that create it, then every relay
  standing on it, until none is added. The result doesn't depend on any order. What is judged within an event uses the
  masks as of the event before, so a pole dying at a phase's start can't make peers part by the order they look in.
- **`MaskCondition`:** `Exists` when one of the targets' tiles has the mask for the side judged (the player placing, a
  trigger's owner), `DoesNotExist` when none has. A trigger on a phase's start looks at its validators, as every other.
- **Seen on the map:** a mask's look (`MaskVisual`, by `MaskId`) over its tiles while its player places something that
  needs it, and while something that provides or needs it is selected: the whole grid of the player's side, of another
  side only the selected provider's own area. While a provider is being placed, the area it would add. The look is a
  white image with a tint in the visual data (the user), an electric cyan for Power.
- **Starting structures** are turned before their place is judged (`Placement`).
- **Bots:** nothing new to decide. `BotChecks`: the masks are what the providers in play give; the snapshot holds which
  relays provide.

### 2. Power Dependency (core, data, visual data)

- **How it goes:** a structure (or the Radar) that lost Power still works in the next planning phase; at the start of
  the action phase it loses 5 Health (past its Shields) and its abilities, and again each turn; Power back, its
  abilities are back at once. What is still being built needs nothing. High ground, paths and locks stay.
- **Data:** on the 11 structures and the Radar. The two buffs waiting for `EntityMaskChanged` use `GameEventApplied`
  with the mask condition instead (looked at once every event is over), so that event leaves the data types. The
  Collector's +3 Scraps and the Extractor's +3 Melee Armour switch the same way (decision 13).
- **Visuals:** a structure without Power is drawn darker (a behaviour's tint).

### 3. The Power Pole and the Temple (data)

- **Power Pole:** Excess Distribution as it is (each pole in reach adds its own 1 Shield); the improved grid takes the
  old one's behaviour off as it comes. The log gets a line for every unit and structure a pole reaches, each turn:
  looked at in the game, and gathered into one line a pole if they drown the rest.
- **Temple:** the Movement buff raises what is left as well as the maximum, and is given back at the end of the action
  phase; several Temples don't add up; its search looks on both levels. Faith is given only on Power (decision 3), by a
  pair of behaviours like the Collector's; several Temples add up, 1 Initiative each.

### 4. The cores (core, client, data)

- **Costs over several turns** are paid once by instants and targeted abilities, as by toggles: the consumable part with
  the activation, on every peer alike.
- **`ModifyResearch`** (core effect): gives the initiator's player research; taking it away is refused by a content
  check. Every effect type is then implemented (`ExecuteAbility` is gone with design 8), and an unknown one fails with
  its name instead of a crash.
- **A structure replacing another** (`CreateEntity.Replaces`, today for units): it stands where the replaced one stood,
  turned the same way; the replaced one's tiles are free for it, any other tile must be free low ground without
  mountains. Selection and log as for units. Creating a structure from nothing stays refused until content needs it.
- **The game isn't lost by it** (decision 4), for two reasons, each tested on its own. The old core leaves without its
  on-death behaviours, so its Power Generator doesn't end the game; the new one has its own from birth. And one leaves
  as the other comes within one event, while a player with nothing left on the map is looked for only once an event is
  over (`Defeat.CheckEntitiesLeft`). For the same reason nothing goes dark in between: the masks are looked at then too.
- **Its work goes on** (`CreateEntity.TakesOverWork`, off for the Horrior): what the replaced actor was working on with
  an ability the new one has too moves to it: its builds with their progress, and an execution already on its way.
- **Data:** each upgrade is the replacing creation and its research; its instant buff and its `Destroy` go. Heightened
  Conductivity is refused once known. Defence Protocol on. An upgrade takes the core's planning action, as Defence
  Protocol does, so a Fusion Core does one or the other; building takes none.

### 5. Training and research (core, client, data)

- **Data:** the three Trains and the Armoury's Research on.
- **In training:** an unfinished entity standing on a structure's walkable tiles goes with that structure (core rule,
  `Destruction`): it is inside it, and was never born, so nothing happens as on a death.
- **A research's progress** is its player's (`ResearchState`), kept when its focus is cancelled after a first payment
  and taken up by the next activation of the same research, at any of the player's structures. The research panel shows
  it paused, with the turns it still needs. No event changes shape: a focus carries what is paid already.

### 6. The Vessel's Absorbent Field (core, client, data)

- **First, one damage pipeline for whatever can be hurt** (behaviour-preserving, its own commit): attack damage, damage
  types, interceptions, armour, Shields and Health, healing, falls and previews move from `Actor` into a class of its
  own, `Vitals`, which an entity has when it can be hurt (`Entity.Vitals`: today every actor). Hits, areas, dry runs,
  the log and the statistics name whoever has one instead of an actor. No copy is needed for the rendition (design 8),
  and sharing is written once for both.
- **An interception's sharing** (generic): the share is taken from the hit as it comes in, an odd point to whoever takes
  the share, and dealt by the attacker to the entity the data names (the chain's source or origin), in its own or the
  shared damage type, through that entity's armour and other interceptions but never shared on. With
  `ReduceByTheSharedAmount` the one hit takes that much less. All is decided before anyone is hurt; the one hit first.
  Taking a share isn't being hit: an area's hit shares as any other, and an area that reaches the Vessel (or the
  rendition's unit) too hurts it on its own, the share on top.
- **Reduced once for all owners** (`InterceptDamage.ReduceOnceForAllOwners`, decision 7; off by default): the instances
  of the behaviour kept apart by their owners all look at the same hit, reduce it once and each share their amount of
  it. Off, each looks at what the one before left. So the rule stands in the data, next to `ReduceByTheSharedAmount`,
  and other content can choose the other one. (`HasSameInstanceForAllOwners` doesn't say it: it keeps the last owner's
  instance only, so a single Vessel would take a share.)
- **Previews:** the attack preview and an ability's dry run show whoever takes a share.
- **Auras kept apart by owner:** what an aura applied for its owner goes when the entity leaves that owner's area,
  whoever else's covers it (`Passive.UpdateTrackedEntities`).
- **Data:** the interception reduced once for all owners; the field's search spares its own Vessel (not other ones) and
  runs at each phase's start too, as Menacing Presence.

### 7. The Vessel's Fortify (core, client, data, visual data)

- **A doodad's periodic effect** (core): a search around it acting as a high ground's collision searches do (who comes
  into its area gets what it applies, who leaves loses it, looked at once every event is over; all taken back when the
  doodad goes). The rule behind high ground takes both. Trigger flags other than entering and leaving are refused by a
  content check.
- **The size of its source** (`Doodad.SizeCopiedFromSource`, beside `StatsCopiedFromSource`): the doodad is as large as
  who created it. The fortification lies under the Vessel, and its search of radius 3 reaches exactly what 3 Distance
  means, for a Vessel of any size. No number in the data has to match another.
- **Visuals:** a patch drawn over the tiles its search covers instead of its own (a new option of the visual data).

### 8. The Omen's Rendition (core, client, data, visual data)

- **A doodad that stands in as a unit** (decision 9): `Doodad.CanBeAttacked` does what its summary says. With the stats
  it copied from its source (`StatsCopiedFromSource`, there since the Cannon's danger zone) it has `Vitals` and stands
  in as what the source is, a unit or a structure:
  - *its stats* are the target's at that moment, current Health and Shields and every buff included, so a wounded unit's
    rendition is as wounded; its attributes too, so bonus damage works on it;
  - *as a unit*, it is found wherever a unit is looked for (areas, auras, abilities, forced attacks, pushes), and an
    enemy Vessel covers it as well; a Parasite can leap onto it, and hangs there until it goes. But it isn't *that*
    unit: it counts for no Horrior formation, costs no Population, and a Leader's rendition destroyed loses no game;
  - *of the enemy*: it belongs to the target's player, as the chain creating it has it (the target is its initiator), so
    that player sees with it and passes through it, and the Omen's side attacks it and is blocked by it;
  - *it doesn't act*: it is no actor, so it has no action, no turn in the initiative order and no abilities.
- **Shown** like a unit: its health bar, its stats on hovering and selecting it, damage previews, the cursor on it while
  attacking, its creation, hits and destruction in the log (other doodads stay out of it), and why it wasn't created if
  its place was taken meanwhile. What `ActorNode` does for that moves where both views use it.
- **How it goes:** the Omen picks an enemy unit within 7 and a place within 3 of it (next section); as its action ends
  the rendition stands there. A hit of 8 on it is 4 Pure Damage to its target. Destroyed, the units next to the target
  take 10 Melee Damage and are slowed by half until the end of their next action. It goes after the second action phase
  or with its target, both without a blast.
- **Data:** `OmenRendition` takes its source's size too; the blast spares its source and looks on both levels; the slow
  gets its own id, its effect and one action; the interception its own name.
- **Visuals:** drawn as its target, see-through (a new kind of look: the likeness of the entity it was created from),
  with a line to it (a behaviour's `Link`).
- **Bots:** an enemy in reach, then a tile around it; its weight, and their contracts that doodads can't be targeted
  leave such a doodad out.

### The Rendition's second aim (decision 12)

**What the data has to say:** which unit; which place, within 3 *of that unit*; that the rendition takes the unit's size
there, 1×1, 2×2 or 3×3; and that it is the unit's (its player's, its stats, its hurt), not the Omen's.

**As written:** `Rendition` puts a buff on the unit; the buff executes a second ability, `RenditionPlacement`, for the
Omen's player (`ExecuteAbility`); that one is aimed at a tile and creates the rendition. The buff in between is what
makes the rendition the unit's, and stays. The second ability is where it gets stuck:
- An ability executes when its action ends, on every peer at once. A second one starting there has to stop the game for
  everybody until one player has clicked, also in saves, for bots and when that player leaves; and cancelling it has to
  take back an ability that already executed (`CancelSynchronised`).
- Its range is measured around its owner like any ability's, so around the Omen, unless a hidden rule says otherwise
  when an effect executes it. It has a button, a phase and a cooldown nobody ever uses.
- Nothing in it says the size: the doodad is 1×1 in the data, and its stats are copied but not its size.

**Agreed:** one ability with two aims. `RenditionPlacement`, `RenditionPlacementExecuteAbility` and the `ExecuteAbility`
type go. Written with a field:

```csharp
new Target(                                                          // Abilities.cs
    id: AbilityId.Omen.Rendition,
    targetArea: new Circle(radius: 7, ignoreRadius: 0),              // first the unit, around the Omen (as today)
    pointAreaAfterTarget: new Circle(radius: 3, ignoreRadius: 0),    // NEW: then a tile, around that unit
    effects: [EffectId.Omen.RenditionPlacementApplyBehaviour], ...),

new Buff(                                                            // Behaviours.cs: on the unit, as today
    id: BehaviourId.Omen.RenditionPlacementBuff,
    initialEffects: [EffectId.Omen.RenditionPlacementCreateEntity], ...),     // was: execute the second ability

new CreateEntity(                                                    // Effects.cs: unchanged
    id: EffectId.Omen.RenditionPlacementCreateEntity,
    entityToCreate: DoodadId.OmenRendition,
    target: Location.Point, ...),                                    // the tile of the second aim

new Doodad(                                                          // Doodads.cs
    id: DoodadId.OmenRendition,
    canBeAttacked: true, occupiesSpace: true, statsCopiedFromSource: true,    // as today
    sizeCopiedFromSource: true, ...),                                // NEW: as large as the unit; the fortification too
```

**What each piece means**, for any content:
- `Target.PointAreaAfterTarget` (`IShape?`, null by default). Null: the ability is aimed once, as every other one. Set:
  once the target is selected, and only then, a tile is selected within this area around it. The chain then has both:
  `Location.Entity` is the unit, `Location.Point` the tile, for each of its effects, at any depth (an effect with no
  tile of its own takes the one its chain was aimed at, as a push's `From` does today).
- `Doodad.SizeCopiedFromSource` (false by default): it is as large as who created it, on a tile starting at that tile as
  a unit would.

**How the place follows the size:** the unit is known before the second aim, so nothing has to guess. For the hovered
tile the client asks the core what the ability would create with these two aims (a dry run of its effects, as damage
previews are made); the answer is the doodad and the tiles it would cover, or why it can't be there, and is drawn as the
rendition itself, green or red as a building being placed. The same check refuses a wrong click, and the same code
creates it. Neither client nor core knows about renditions or sizes: take `sizeCopiedFromSource` out of the data and
the preview is 1×1.

**For the player:** the ability's button shows the 7 around the Omen; a right-click on a unit shows the 3 around that
unit, with the rendition under the cursor; a right-click on a free place is the use of the ability; a left-click goes
back a step. Everything is chosen before anything is sent, so nobody waits for it, and until the Omen's action ends it
can be cancelled as any ability.

**Tried** (scratch copy, real content, every peer, shuffled delivery): for a Slave, a Leader and a Big Bad Bull the
rendition fits on 35 of 36, 39 of 48 and 37 of 60 tiles of the second area, stands exactly on the previewed ones and is
refused on another unit or too far away; its preview of a Mortar's blast on it and on the Leader beside it equals the
result, and the Bull pushes it; the 1,200 core tests still pass. The activation's event has room for both aims
already, so saves keep their version.

**An area sequence instead of the field** (the user's idea, tried as well):

```csharp
    targetArea: new AreaSequence(
    [
        new AreaStep(selects: Location.Entity, area: new Circle(radius: 7, ignoreRadius: 0)),
        new AreaStep(selects: Location.Point, area: new Circle(radius: 3, ignoreRadius: 0))
    ]),
```

In the core both are the same: the ability has a list of aims, in order, each with what it selects and within which
area, the first around its owner, each next one around what the one before selected; everything that asks for the target
area asks that list. Both gave the same renditions on the same tiles. So the choice is only about the data.

For it:
- The order is the list's and each step says what it selects. No name has to explain it, and no field stays null on the
  17 other targeted abilities.
- It is one way of writing for longer sequences and other orders: a tile first and a unit then worked without another
  line of code, where the field would need another field beside it.
- `AttackReach` is an area type of that kind already: one that only some fields take.

Against it:
- An area says *where*; a sequence says *what* and *in which order* too. Five fields take an area (a target area, a
  leash area, a building's placement area, a search's shape, a mask's shape), and it means something in one. The other
  four have to refuse it by a content check, as `AttackReach`; nothing else would, and a search given one crashes the
  game as it runs (tried).
- It promises more than it can do. An activation holds one entity and one tile, and an effect can only say "the entity"
  and "the tile". Two units or two tiles need names for the second one in the effects and a list in the event (a new
  save version), however the areas are written. Until then a check limits it to one of each, and all it has over the
  field is the tile first.
- Two new types and four checks (the other fields, one of each, no sequence in a sequence, an attack's reach only first)
  against one field and two checks (not for an ability aimed at tiles, not an attack's reach).

Who would use it: one of the 18 targeted abilities, and none of the 19 ability ideas on the Trello board as they are
written there. Two may once they are designed: quick travel between hubs (a unit, then a hub: two entities) and
Overwatch if its area is drawn freely (two corners: two tiles). Both need the second of a kind, which neither way has.

**Decided:** the field. It says what the one ability needs and can't be written in a wrong place. It is no dead end:
the ability that needs a second unit or tile makes the event and the effects grow anyway, and the steps can become a
list then, on the ability itself rather than as an area (`followUps: [new FollowUp(selects: Location.Point, area:
...)]`: it reads like the sequence and can't end up in a search). The core has the list from the start, so only the
Rendition's one definition would change.

**Also considered:** keeping the two abilities, with the client looking ahead for the second one before sending
anything, plays the same, but the code then has to search the first ability's chain (ability, behaviour, effect,
ability) for another aim. Two abilities used one after the other (the second enabled by the first) need no new type, but
an actor has one ability an action, so a rendition would take two turns, half done in between.

### What still works when only the data changes (rule 6)

- any mask, shape and number of providers, also moving ones, any chain of relays, any condition or trigger on them;
- an instant or a targeted ability of any cost over any number of turns;
- a structure of any size replacing another, taking over the work of any ability both have;
- any structure training into any walkable area;
- an interception sharing any amount in any type with anyone of its chain, any number of them on one entity, reducing
  the hit once or each in turn;
- any aura kept apart by owner; a doodad's aura of any shape, on a creator of any size;
- a doodad standing in for a unit or a structure of any size, with or without any of its parts (attackable, in the way,
  stats, size);
- a second aim for any ability aimed at an entity, its effects landing on either choice, creating anything there.

Shortcuts: none planned. Refused by content checks until content needs them: a mask's own behaviours, taking research
away, a structure created from nothing, a doodad's search with other trigger flags, a second aim for an ability aimed at
tiles, a doodad that can be attacked with neither copied stats nor a tether sharing its damage (as Pyre's cargo has).

### Considered and not chosen

- **A pole powering itself** (the data as written): its Power Dependency would never act and cutting a line would do
  nothing.
- **Every tile on Power to build:** the description says "on a tile with Power", as vision and placement areas ask for
  one tile; a large structure at the edge would be refused for no visible reason.
- **`EntityMaskChanged` as an event of its own:** `GameEventApplied` with the mask condition does the same.
- **The same entity turned into another core:** everything knows an entity by its blueprint (views, stats, abilities),
  so it would be a second way of replacing beside the Horrior's.
- **A producer going on by itself** once Power is back: planned work comes back only by its player's hand everywhere
  else.
- **Two Vessels each taking half in turn** (proposed first): the player would have to know which comes first and who
  takes a half and who a quarter (the user).
- **Fortify's area as an 8×8 doodad:** right for today's Vessel only, and square where Distance is round.
- **Fortify as a buff given once** to who stands there: the data describes an area, which units enter and leave.
- **The rendition as a unit** (proposed first, to have the damage pipeline for free): the user wants it to stay a doodad
  that only stands in as one, and the pipeline can be shared without a copy.
- **A copy of the target's own unit type as its rendition:** it would count as that unit everywhere (formations, the
  Leader's lose condition).

## Steps (one PR each)

Steps 6 and 7 need nothing from 1 to 5, so the Vessel can come first if wanted; 8 needs both.

1. **Power** (core, client, data, visual data), **and the descriptions** (data): *done.* Design 1; decisions 1, 2;
   "Descriptions": every agreed text, the slips (Ranged everywhere), and the content check that nothing a player reads
   is blank.
   - As built: on are the cores' Power Generator and Power Grid and the pole's Power Grid (its text is step 3's, as it
     relays already). What an entity being placed would add comes from a dry run of its birth (`Actor.PreviewBirth`),
     which notes the behaviours applied; **step 3** has it follow `ModifyAbility` too, or a pole placed with the
     research shows its old grid. The masks are looked at a second time after the game event triggers, as one may take
     a provider with it. The core upgrades' two buffs got a text until step 4 removes them.
   - No scenario in J: the blueprint's core losing the game is in `BlueprintSmokeScenarios`; `RealContentTests` checks
     that each core of the UEE does.
   - Core tests: masks (chains, a cut, two sources, a ring of poles without a source, allies, the edge of the map), the
     condition both ways, phase-start triggers with validators, a starting structure turned.
   - Scenarios (E, F, J): built only on Power, a pole reaching farther, a cut line dark behind the cut, an ally's Power,
     the core's destruction losing the game; a continued save.
   - Blueprint: the dynamo (provides), the mast (relays). Smoke save `power.save`; looked at in the game (the grid while
     placing and selected; a menu entry's text).
2. **Power Dependency** (core, data, visual data): *done.* Design 2.
   - As built: two buffs instead of three, and only an action phase's start is looked at. As the data had it, the start
     of the owner's action counted too, and a planned ability is its owner's action: a structure researching in the
     planning phase it still had was hurt early and lost the research, and its abilities were back for the action phase.
     Its descriptions say so.
   - Fixed from step 1: the UEE started without its Gate and Watchtower, which needed Power before any core gave it.
     Starting entities are judged by what those placed before them will provide.
   - The log says that an entity hurting itself "took" the damage. `power-dependency.save` replaces `power.save`.
   - Scenarios (I): a structure loses Power in an action phase, plans once more, then loses 5 Health and its abilities
     each turn, past its Shields; Power back, at once; a mast cut off dies; a unit depending on it hurt once a turn; the
     two switching bonuses; a continued save.
   - Blueprint: the kiln (depends on Power). Smoke save `power-dependency.save`; looked at (a dark structure).
   - Bots: the report read for bases starving themselves.
3. **The Power Pole and the Temple** (core, data): *done.* Design 3; decision 3.
   - As built: the improved pole gets its new grid before the old one goes, so nothing goes dark in between; what a pole
     being placed would add follows its player's research. Faith follows Power at once, and the Temple's text says that
     it needs Power and that the Movement lasts until the end of the action phase. The log gathers what one source gives
     several entities at once into one line (16 lines a turn for two poles and 8 entities before).
   - Passives (core): on-birth effects due while disabled come once enabled, or a pole without Power as its research
     finishes would never improve. Enabled again, only a search acting on entering runs at once: one at a phase's start
     waits for it, or Power coming back would give a Shield more (Health Kit, Caltrops and Radio Location too).
   - Movement given for a time (core): a move spent only the lasting movement, so the Temple's 2 were never used up and
     a unit near it could move on and on. Found by the bot games.
   - Until step 4 the research is in no reach (the Celestium Core gives it), so with research played no pole improves.
   - Scenarios (D, I): shields back, not over the maximum; the improved grid by research, on poles built before and
     after; the Movement usable at once and gone after; Faith's Initiative, none without Power.
   - Smoke save `temple.save`; looked at (the log with several poles).
4. **The cores** (core, client, data): *done.* Design 4; decision 4.
   - As built: what an entity is born with comes some events after it (its player's peer asks for it), so the new core
     gets its Power Grid with the creation too; otherwise its Power was gone in between. The work is kept back before the
     old core goes, then moved, and an execution still on its way to the old core finds the new one: without that the
     peers parted.
   - Bug found on the way, older than the plan: a cost still being paid when the game was saved wasn't queued again as the
     save loaded, so the other peer paid its consumable part a second time and the peers parted (any building with a
     Scraps cost, saved in the turn it was started). Fixed (scenarios D15, E17).
   - `ExecuteAbility` stays until step 8; an effect of a type not implemented no longer crashes but refuses, naming itself.
   - Core tests: a structure replacing another (turned, larger, blocked), work taken over, research given.
   - Scenarios (D, E, H): an upgrade paid once over turns with equal stockpiles; the new core at the same place, builds
     in progress going on, what its research unlocks; **the game not lost, with other entities left and with the core as
     the only one, and lost once the new core is destroyed**; nothing on its Power dark in between; Defence Protocol's
     hits; Heightened Conductivity refused the second time; a continued save.
   - Bots: a contract for costs over turns. Smoke save `core-upgrade.save`; looked at (the core changing, its
     selection).
5. **Training and research** (core, client, data): *done.* Design 5; decisions 5, 6, 15.
   - As built: a research is worked on at one structure at a time (two at once would pay its Scraps twice for nothing);
     its player's own cancelling keeps what was paid too. In the research panel a paused one shows its turns in brackets.
   - A structure replaced by one that goes on with its work leaves it the unit in training.
   - Scenarios (D, E): trained over turns and acting; its producer destroyed; Power lost and the unit taken up again; a
     blocked exit; a research interrupted and resumed, also at another Armoury, its Scraps paid once.
   - A Military Base among the UEE's starting entities. Smoke save `training.save`; looked at (the paused research).
   - Docs: the known gap of the UEE's units and research gone.
6. **The Vessel's Absorbent Field** (core, client, data): *done.* Design 6; decision 7. The damage pipeline moves first,
   as a commit of its own that changes no behaviour (every test, the bot games and the smoke test as before).
   - Core tests: sharing (types, reducing or not, odd points, a hit of 1, armour on both sides, never shared on, a dead
     receiver), once for all owners and each in turn, auras by owner.
   - Scenarios (G, I): **9 on a unit under two Vessels: 4, 5 and 5**, also with the Vessels covering each other; a
     Vessel hit under another; leaving one field; a unit trained into it; an area hitting the unit and the Vessel; the
     preview equal to the hit; a Vessel not operated covers nobody.
   - Blueprint: the warden. Bots: the attack contract counts shares. Smoke save `absorbent-field.save`.
   - As built: `Entity.Vitals` as designed, the hurt side named as the `Entity`; a fall still counts as done by the actor
     that fell, so step 8 says who a falling rendition's damage counts for. A share goes through armour and shields even
     where the hit ignored them. With who applied it gone, a hit is whole. A flat share is at most the hit it reduces.
7. **The Vessel's Fortify** (core, client, data, visual data): *done.* Design 7; decision 8.
   - As built: `HighGroundCollisions` became `LastingAreas`, for both. The fortification stays where the Vessel fortified:
     a Vessel pushed off keeps its armour only while it is still in the area. Its look is the placeholder patch, on the
     tiles its search covers (`Patch.Search`).
   - Scenarios (F, I): armour on entering, gone on leaving, at the start of the Vessel's next action and with its
     destruction; two fortifications; the area around a unit of size 1 and 2.
   - Smoke save `fortify.save`; looked at (the area).
8. **The Omen's Rendition** (core, client, data, visual data): *done.* Design 8 and the second aim; decisions 9 to 12, 15.
   - As built: the damage of a rendition's fall is done by the unit it is of, as a unit's own is. The preview of what
     the ability creates is the dry run of damage previews, creations planned in it; its check refuses a wrong place as
     the ability is used. Its place taken meanwhile, the Omen's player is told so, though the chain runs as the unit's.
   - A rendition is an enemy unit, so an Omen can make a rendition of a rendition (nothing in the texts forbids it).
   - `ExecuteAbility` is gone, and with it the last effect type not implemented.
   - Core tests: a doodad standing in (attackable or not, its stats, size, attributes, filters), the second aim's
     validation, the tile a chain was aimed at.
   - Scenarios (H, G, F): placed only within both areas, on a free place; sizes 1×1, 2×2 and 3×3; attacked by one side
     only, in the way of one side only, seen with by its player; a wounded unit's; the share, and an area on both;
     pushed; the blast and its slow; gone by its time and with its target, without a blast; two renditions; a continued
     save.
   - Blueprint: the conjurer. Bots as designed. The Omen among the UEE's starting entities. Smoke save `rendition.save`;
     looked at (both aims at all three sizes, the ghost, its health and line, attacking it).
   - Docs: the abilities diagram (a second aim).
9. **The hard-coded solutions review** (`/implementation-plan`): the whole change against rule 6; above all that masks,
   sharing, auras, replacing, standing in and the second aim name no content and fit the lists above. *Done:* the whole
   change since step 1 read (core, client, runner, AI, data, visual data).
   - No content ids or numbers were added to code, nor code looking for one chain of definitions (older ones: the
     statistics' resource columns, the starting entities' buildable).
   - Fixed, *standing in*: rules still asking for the class. A larger rendition pushed half onto stairs, or with half of
     the high ground under it gone, covered other tiles on the grid than in the pathfinding; previews on high ground
     were anchored below it; the general placement rule and faction filters missed it (a pole now gives shields to a
     rendition of a UEE unit too). One of a structure (no content yet) is remembered once seen and moved by no tether.
     The bots' checks look at stand-ins too, two of them on one tile included.
   - Fixed, *sharing*: a share applied by what shares its damage with an actor (a cargo) goes to that actor; an
     interception after one that deals the attack's damage uses the stats the damage is dealt with.
   - Fixed, *replacing*: a structure may take the place of one that stands on mountains, as the data may allow.
   - Fixed, *what starts with what*: following what applied behaviours would run was written twice, naming buffs; it is
     one method (`DryRun.FollowApplied`), each type saying what it runs as it starts (`Behaviour.EffectsOnStart`).
   - Fixed, *client*: every creation of a second aim gets its ghost, not only the first, at its own height; a patch on a
     search is drawn anew when the tiles change within the same bounds.
   - Crashes the data could cause, found on the way: a tether bringing a structure within its leash (refused now), and a
     behaviour applying itself as it starts, also through others (a content check).
   - New content checks: that one, and an interception changing the damage's type without an amount (it did nothing);
     `RealVisualsTests`: a likeness only as a doodad's own look, a patch's search the one its doodad runs.
   - Checked and kept: a mask shown for an entity goes by its behaviours' conditions, not its abilities' effects (no
     content needs it); custom areas around a stand-in of a turned structure aren't turned; a stand-in doesn't climb
     (buffs aren't copied) and counts in no statistic of units; several creations of one second aim are each judged
     alone.
10. **Icons** (done): none of either faction's abilities, behaviours and researches is on the placeholder any more
    (`RealVisualsTests` checks all of them). The user picked each from candidates shown on a page.
    - What belongs together shares an icon: both core upgrades (the core with an arrow up), everything of the Rendition
      (its time left, its blast and its slow too: the user), a Machine or a structure that can't act ("no" sign).
    - Cut from the icon sheets, but four drawn for it, as no sheet has them (the user's ideas): Power Grid (the improved
      one with a single bolt), the core upgrades, Assemble Machine (a cog put together), Radio Location (a radar screen
      with one point found).
    - On the user's word also: a look for the Vessel's fortification on the ground (`fortification.png`, a
      see-through lattice), and an icon of
      its own for the Citadel's Promote Goons (it showed the Build icon).
11. **The clean-up** (always last, `/implementation-plan`): what lasts moves into the permanent docs, this plan is
    deleted, the context files are trimmed, and the temporary files and folders of this plan's steps are deleted: step
    10's picking pages (`icon-picks.html`, `-2` and `-3`, with the scripts and candidates in the `icons` folder
    around them) and the saves, photos, look user data, logs and scripts, all in the session's scratch folder
    (`/private/tmp/claude-502/s/300814372599/scratchpad`), and any look worktree left. To ask the
    user: three images nothing uses (`icon_arrow_back`, `icon_arrow_up_small`, `icon_arrow_up_smallest`).
