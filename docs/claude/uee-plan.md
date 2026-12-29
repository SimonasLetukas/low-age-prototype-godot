# Plan: the rest of the UEE (Power, every structure, the Vessel, the Omen)

Status: **proposed 2026-12-29, to agree with the user** ("Decisions to agree", each with the answer this plan is written
for). Nothing is implemented yet. Builds on the Engineer plan's review (#249).

## Goal

The 23 UEE abilities still switched off do what their descriptions say, on every peer, in saves and replays, played by
the bots, covered by runner scenarios. With them the UEE's content is complete but for its empty descriptions.

1. **Power:** the cores provide it around them, Power Poles pass it on; most structures are built on it, and they and
   the Radar need it: without it they lose their abilities and 5 Health a turn. The Collector and the Extractor give
   more with it. The UEE loses when its core is destroyed.
2. **The Power Pole and the Temple:** shields regenerated around a pole, its improved grid; the Temple's Movement for
   the units around it and its Faith (Initiative for every unit).
3. **The cores:** Battery Core to Fusion Core to Celestium Core, Defence Protocol, Heightened Conductivity.
4. **Training and research:** the Military Base, the Factory, the Laboratory, the Armoury.
5. **The Vessel:** Absorbent Field (takes half the damage of the units around it) and Fortify (armour around it).
6. **The Omen:** Rendition (a ghostly copy of an enemy unit, whose hurt is the unit's too).

Not in it: dragging a line of walls (decided earlier), the empty descriptions (the user's to write), `Produce`, balance
(costs and numbers stay as the data has them).

## Dependencies on open work

- **#249** (the Engineer plan's review) is open; this plan's branch is built on it. Merge it first, or with this one.
- **The Engineer plan** has its icons (step 11) and its clean-up (step 12) left. Proposed (decision 14): its icons move
  into this plan's step 10, so its clean-up can be done now and this plan's steps start on clean docs.
- **Scenario numbers:** the next free ones when a step starts; today C17, D13, E14, F42, G13, H40, I28, J5, L11.

## Where things stand (2026-12-29)

| | State |
|---|---|
| Power | `MaskProvider` and the `EntityMaskChanged` trigger aren't implemented; `MaskCondition` always passes, so structures are built anywhere in vision |
| Cores | Each has its income and the shared Build; upgrades, Defence Protocol and Heightened Conductivity off. The upgraded cores can't be reached in a game |
| Military Base, Factory, Laboratory, Armoury | Built and drawn, with nothing to do: Train and Research off, so the UEE's units and research come only from its starting entities |
| Collector, Extractor, Power Pole, Temple | Built; only the Collector's and the Extractor's incomes work |
| Vessel | Operated by 3 Engineers, moves and attacks; both abilities off |
| Omen | Two plain attacks; in nobody's starting entities |
| Icons | 44 abilities with a button, 56 behaviours and 8 researches show the placeholder (17 and 26 of them the Engineer plan's); the fortification and the rendition have no look |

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
- A doodad's periodic effect isn't implemented (Fortify), nor is a doodad that can be attacked (the rendition).
- **On `main` today:** a starting structure is judged before it is turned, so the UEE's Gate stands on its Battery Core
  whenever the UEE starts in the top left of the standard map (*run*).

**Slips in the data against the descriptions:**
- The Temple's +2 Movement is never taken back (a Horrior went from 4 to 14 in four turns, *run*) and can't be used in
  the action phase it comes in, as it raises the maximum only.
- The improved pole keeps its old grid's behaviour beside the new one; Heightened Conductivity can be bought again and
  again; Power Generator speaks of the Battery Core on all three cores.
- Absorbent Field covers its own Vessel too, and reaches units only when somebody moves, so not one trained or standing
  there (*run*).
- Fortify's area is 7×7, which reaches 2 tiles on one side of the 2×2 Vessel and 3 on the other; it stays forever once
  its Vessel is destroyed (*run*); its armour ends at each unit's own next action, not at the Vessel's.
- The Omen: the slow has another behaviour's id, the effect applying it doesn't exist, and it lasts one action too long;
  the blast also hits the unit it comes from.

**Tried out** in a throwaway copy of the rules: the Power network of design 1 (a chain of poles cut and rebuilt, 48 bot
games with Power on, half with shuffled delivery: no diverging peers, no broken check, and the bots still built their
bases), and the rendition as a unit (design 8), its share and its blast included.

## Decisions to agree

1. **Power runs in chains.** A Power Pole passes Power on only while it stands on Power that comes, through any chain of
   poles, from a core. Cut off, it goes dark at once with everything behind it, and dies in the second action phase (6
   Health, 5 lost each time).
2. **One tile on Power is enough**, to build a structure and to keep it powered. Allies share Power, enemies don't.
3. **A Temple without Power gives no Faith** (its ability is disabled; as the data has it, only its Movement would
   stop).
4. **An upgraded core is a new one:** full Health and Shields whatever the old one had lost (as decided for the mounting
   Horrior), so an upgrade also repairs it. But it goes on with what the old core was building.
5. **Training:** a unit in training is lost with its producer. A producer without Power stops; its player takes the unit
   up again (right-click, as an abandoned build) once Power is back.
6. **An interrupted research keeps its progress** and isn't paid twice, whoever interrupts it, for every faction. (Today
   it is lost. Until now nothing disabled a researching structure; losing Power will.)
7. **Two Vessels over one unit** each take half of what reaches them in turn: a half, then a quarter. Damage a Vessel
   takes over isn't passed on to another Vessel, and a Vessel doesn't cover itself. An odd point goes to the Vessel.
8. **Fortify** covers what is within 3 Distance of the Vessel, the Vessel included, until the start of its next action
   or its destruction. Two fortifications don't add up.
9. **The rendition is a unit**, not a doodad that can be attacked: of the target's player, so that the Omen's side can
   attack it, with the target's size, Health and armours, without Shields, attributes, vision or an action. A doodad
   would need its own copy of the whole damage pipeline (attacks, armour, health bars, previews, log).
10. **"50% of all damage done"** is half of the hit as it comes in, before the rendition's armour (one rule with
    Absorbent Field, as the data type says), so hitting the rendition gets around its target's armour.
11. **The rendition's blast** hits the units of the target's side next to the target, corners included, not the target.
12. **Rendition is one ability aimed twice** (the enemy unit, then a tile near it) instead of an ability executing
    another: every choice is made before anything executes. `RenditionPlacement` and the `ExecuteAbility` type go.
13. **The data slips above** are fixed to their descriptions, and the Collector's and the Extractor's bonuses follow
    Power at once instead of at the next action phase's start.
14. **Icons** all in step 10, the Engineer plan's step 11 included (see "Dependencies on open work").
15. **Starting entities:** a Military Base (step 5) and the Omen (step 8) join the UEE's, so that both are played from
    the first turn. Which testing entities stay for real play is the user's to say at the clean-up.
16. **Names** of new data fields and types, and message texts: as proposed in each step's PR, the user's to change.

## Design

### 1. Power: masks (core, client, data, visual data)

- **Data:** `MaskProvider.Relays` (false by default, true for the pole's two grids): its owner passes the mask on
  instead of creating it, only while one of its tiles has the mask from another provider, through any chain starting at
  one that doesn't relay. The grids and Power Generator go on; `Mask.MaskBehaviours`, which nothing uses, is refused by
  a content check until content needs it.
- **Masks** (a core rule beside `HighGroundCollisions` and `Locks`, in `Game.Apply` once every applied event is over):
  the covered positions of each mask and team, from the providers in play: first those that create it, then every relay
  standing on it, until none is added. The result doesn't depend on any order. What is judged within an event uses the
  masks as of the event before, so a pole dying at a phase's start can't make peers part by the order they look in.
- **`MaskCondition`:** `Exists` when one of the targets' tiles has the mask for the side judged (the player placing, a
  trigger's owner), `DoesNotExist` when none has. A trigger on a phase's start looks at its validators, as every other.
- **Seen on the map:** a mask's look (`MaskVisual`, by `MaskId`) over its tiles while its player places something that
  needs it, and while something that provides or needs it is selected: the whole grid of the player's side, of another
  side only the selected provider's own area. While a provider is being placed, the area it would add. The look is a
  recoloured `available.png`.
- **Starting structures** are turned before their place is judged (`Placement`).
- **Bots:** nothing new to decide. `BotChecks`: the masks are what the providers in play give; the snapshot holds which
  relays provide.

### 2. Power Dependency (core, data, visual data)

- **How it goes:** a structure (or the Radar) that lost Power still works in the next planning phase; at the start of
  the action phase it loses 5 Health (past its Shields) and its abilities, and again each turn; Power back, its
  abilities are back at once. What is still being built needs nothing. High ground, paths and locks stay.
- **Data:** on the 11 structures and the Radar. The two buffs waiting for `EntityMaskChanged` use `GameEventApplied`
  with the mask condition instead (looked at once every event is over), so that event leaves the data types. The
  Collector's +2 Scraps and the Extractor's +3 Melee Armour switch the same way (decision 13).
- **Visuals:** a structure without Power is drawn darker (a behaviour's tint).

### 3. The Power Pole and the Temple (data)

- **Power Pole:** Excess Distribution as it is (each pole in reach adds its own 1 Shield); the improved grid takes the
  old one's behaviour off as it comes.
- **Temple:** the Movement buff raises what is left as well as the maximum, and is given back at the end of the action
  phase; several Temples don't add up. Faith is given only on Power (decision 3), by a pair of behaviours like the
  Collector's; several Temples add up, 1 Initiative each.

### 4. The cores (core, client, data)

- **Costs over several turns** are paid once by instants and targeted abilities, as by toggles: the consumable part with
  the activation, on every peer alike.
- **`ModifyResearch`** (core effect): gives the initiator's player research; taking it away is refused by a content
  check. With `ExecuteAbility` gone (design 8) every effect type is implemented, and an unknown one fails with its name
  instead of a crash.
- **A structure replacing another** (`CreateEntity.Replaces`, today for units): it stands where the replaced one stood,
  turned the same way; the replaced one's tiles are free for it, any other tile must be free low ground without
  mountains. The replaced one leaves without its on-death behaviours, so the game isn't lost; selection and log as for
  units. Creating a structure from nothing stays refused until content needs it.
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

### 6. The Vessel's Absorbent Field (core, data)

- **An interception's sharing** (core, generic): the share is taken from the hit as it comes in and dealt by the
  attacker to the entity the data names (the chain's source or origin), in its own or the shared damage type, through
  that entity's armour and interceptions but never shared on. With `ReduceByTheSharedAmount` the one hit takes that much
  less. All is decided before anyone is hurt; the one hit first. An area's hit shares as any other, also when it hit the
  Vessel itself.
- **Previews:** the attack preview and an ability's dry run show whoever takes a share.
- **Auras kept apart by owner:** what an aura applied for its owner goes when the entity leaves that owner's area,
  whoever else's covers it (`Passive.UpdateTrackedEntities`).
- **Data:** the field's search spares its own Vessel and runs at each phase's start too, as Menacing Presence.

### 7. The Vessel's Fortify (core, client, data, visual data)

- **A doodad's periodic effect** (core): a search around it acting as a high ground's collision searches do (who comes
  into its area gets what it applies, who leaves loses it, looked at once every event is over; all taken back when the
  doodad goes). The rule behind high ground takes both. Trigger flags other than entering and leaving are refused by a
  content check.
- **Size of its creator** (`CreateEntity.SizeOfInitiator`): the created entity is as large as the one creating it, so
  the fortification lies under the Vessel and its search of radius 3 reaches exactly what 3 Distance means, for a Vessel
  of any size. No number in the data has to match another.
- **Visuals:** a patch drawn over the tiles its search covers instead of its own (a new option of the visual data).

### 8. The Omen's Rendition (core, client, data, visual data)

- **A second aim** (`Target.PointArea`): an ability aimed at an entity, then at a tile within that area around it. Both
  are chosen before it is activated and travel in the focus, which holds both already. The client shows the first area,
  then the second with the rendition's place; a left click goes back a step. An effect of a behaviour aimed at a point,
  with no tile of its own, lands on the tile its chain was aimed at.
- **Data:** the unit `OmenRendition` (Movement 0, nothing else of its own), its Health and armours copied from its
  target (`StatCopyModification`), fully disabled, sharing half of each hit with its target as Pure Damage, gone after
  the second action phase or with its target, its blast only when destroyed. `Doodad.CanBeAttacked` goes: nothing reads
  it (Pyre's cargo is attacked through its tether).
- **How it goes:** the Omen picks an enemy unit within 7 and a free tile within 3 of it; as its action ends the
  rendition stands there. It blocks the Omen's side like any enemy unit, its own side passes. A hit of 8 on it is 4 Pure
  Damage to its target. Destroyed, the units next to the target take 10 Melee Damage and are slowed by half until the
  end of their next action.
- **Visuals:** drawn as its target, see-through (a new kind of look: the likeness of the entity it was created from),
  with a line to it (a behaviour's `Link`).
- **Bots:** an ability with a second aim: an enemy unit in reach, then a tile around it; its weight and contract.

### What still works when only the data changes (rule 6)

- any mask, shape and number of providers, also moving ones, any chain of relays, any condition or trigger on them;
- an instant or a targeted ability of any cost over any number of turns;
- a structure of any size replacing another, taking over the work of any ability both have;
- any structure training into any walkable area;
- an interception sharing any amount in any type with anyone of its chain, any number of them on one entity;
- any aura kept apart by owner; a doodad's aura of any shape, on a creator of any size;
- a second aim for any targeted ability, its effects landing on either choice;
- a rendition of a unit of any size.

Shortcuts: none planned. Refused by content checks until content needs them: a mask's own behaviours, taking research
away, a structure created from nothing, a doodad's search with other trigger flags.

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
- **Fortify's area as an 8×8 doodad:** right for today's Vessel only, and square where Distance is round.
- **Fortify as a buff given once** to who stands there: the data describes an area, which units enter and leave.
- **An ability executing another** (the data as written): the game would stop in the middle of an execution to wait for
  one player's choice.
- **A copy of the target's own unit type as its rendition:** it would count as that unit everywhere (formations, the
  Leader's lose condition).

## Steps (one PR each)

Steps 6 and 7 need nothing from 1 to 5, so the Vessel can come first if wanted; 8 needs both.

1. **Power** (core, client, data, visual data). Design 1; decisions 1, 2.
   - Core tests: masks (chains, a cut, two sources, a ring of poles without a source, allies, the edge of the map), the
     condition both ways, phase-start triggers with validators, a starting structure turned.
   - Scenarios (E, F, J): built only on Power, a pole reaching farther, a cut line dark behind the cut, an ally's Power,
     the core's destruction losing the game; a continued save.
   - Blueprint: the dynamo (provides), the mast (relays). Smoke save `power.save`; looked at in the game (the grid while
     placing and selected).
2. **Power Dependency** (core, data, visual data). Design 2.
   - Scenarios (I): a structure loses Power in an action phase, plans once more, then loses 5 Health and its abilities
     each turn, past its Shields; Power back, at once; a mast cut off dies; a unit depending on it hurt once a turn; the
     two switching bonuses; a continued save.
   - Blueprint: the kiln (depends on Power). Smoke save `power-dependency.save`; looked at (a dark structure).
   - Bots: the report read for bases starving themselves.
3. **The Power Pole and the Temple** (data). Design 3; decision 3.
   - Scenarios (D, I): shields back, not over the maximum; the improved grid by research, on poles built before and
     after; the Movement usable at once and gone after; Faith's Initiative, none without Power.
   - Smoke save `temple.save`.
4. **The cores** (core, client, data). Design 4; decision 4.
   - Core tests: a structure replacing another (turned, larger, blocked), work taken over, research given.
   - Scenarios (D, E, H): an upgrade paid once over turns with equal stockpiles; the new core at the same place, the
     game not lost, builds in progress going on, what its research unlocks; Defence Protocol's hits; Heightened
     Conductivity refused the second time; a continued save.
   - Bots: a contract for costs over turns. Smoke save `core-upgrade.save`; looked at (the core changing, its
     selection).
5. **Training and research** (core, client, data). Design 5; decisions 5, 6, 15.
   - Scenarios (D, E): trained over turns and acting; its producer destroyed; Power lost and the unit taken up again; a
     blocked exit; a research interrupted and resumed, also at another Armoury, its Scraps paid once.
   - A Military Base among the UEE's starting entities. Smoke save `training.save`; looked at (the paused research).
   - Docs: the known gap of the UEE's units and research gone.
6. **The Vessel's Absorbent Field** (core, data). Design 6; decision 7.
   - Core tests: sharing (types, reducing or not, odd points, armour on both sides, never shared on, a dead receiver),
     auras by owner.
   - Scenarios (G, I): a hit halved, the rest on the Vessel; two Vessels; leaving one field; a unit trained into it; an
     area hitting both; the preview equal to the hit; a Vessel not operated covers nobody.
   - Blueprint: the warden. Bots: the attack contract counts shares. Smoke save `absorbent-field.save`.
7. **The Vessel's Fortify** (core, client, data, visual data). Design 7; decision 8.
   - Scenarios (F, I): armour on entering, gone on leaving, at the start of the Vessel's next action and with its
     destruction; two fortifications; the area around a unit of size 1 and 2.
   - Smoke save `fortify.save`; looked at (the area).
8. **The Omen's Rendition** (core, client, data, visual data). Design 8; decisions 9 to 12, 15.
   - Core tests: the second aim's validation, the tile a chain was aimed at, the size taken over.
   - Scenarios (H, G): placed only within both areas, on a free tile; its stats and size (1×1, 2×2, 3×3 targets); the
     share; the blast and its slow; gone by its time and with its target, without a blast; two renditions; a continued
     save.
   - Blueprint: the conjurer. Bots as designed. The Omen among the UEE's starting entities. Smoke save `rendition.save`;
     looked at (both aims, the ghost, its line).
   - Docs: the abilities diagram (a second aim).
9. **The hard-coded solutions review** (`/implementation-plan`): the whole change against rule 6; above all that masks,
   sharing, auras, replacing and the second aim name no content and fit the lists above.
10. **Icons** (visual data; the user: once the concept art folder is at hand): every icon still on the placeholder, the
    Engineer plan's included (decision 14), cut from the concept art's icon sheets or taken from `assets/icons/`, the
    candidates shown to the user before committing (visual-identity.md, "Icons"). `RealVisualsTests` then checks every
    UEE entity instead of a list of done ones. Looked at in the game (buttons, behaviour boxes, the research panel).
11. **The clean-up** (always last, `/implementation-plan`): what lasts moves into the permanent docs, this plan is
    deleted, the context files are trimmed.
