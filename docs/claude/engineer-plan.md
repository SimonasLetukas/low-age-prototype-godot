# Plan: the UEE's Engineer, its machines and fortifications

Status: **agreed with the user (2026-12-26), but for three designs to confirm: how an Engineer leaves the game
(decision 6), an attack overridden by an ability (decision 8) and how an aim is lost (decision 9).** Builds on the
clean-ups of the Marksman and Mortar plan (#230) and the Hawk plan (#235), both open: see "Dependencies on open work".

## Goal

Every ability of the UEE's Engineer, of the machines it assembles and operates, and of the fortifications the Ballista
is built onto does what its description says (towards the Trello milestone "All content for UEE"), on every peer, in
saves and replays, played by the bots, covered by runner scenarios:

1. **Fortifications** (built by the Battery Core):
   - **Wall**: high ground (1×1).
   - **Stairs**: a path (2×1) from the low ground up onto the high ground next to it.
   - **Gate**: high ground (1×4) whose middle is a path through and up, letting own and allied units through and
     blocking enemies until an enemy holds it.
   - **Watchtower** (Vantage Point): +2 vision, +1 Distance and +1 Range Damage to the units on top.
   - **Bastion** (Battlement): +1 Range Armour, +1 vision and +1 Distance to all units on top.
2. **The Engineer**:
   - **Assemble Machine** (planning, its action): a Cannon, a Ballista (only onto a Watchtower or a Bastion) or a Radar
     on an adjacent tile; Engineers help, up to the number operating the machine, each adding its player's production.
   - **Operate** (action): an adjacent built machine that isn't fully operated gains the Engineer as an operator.
   - **Repair** (planning, its action): at the next planning phase's start an adjacent structure or machine gains 2
     Health, a mounting Horrior mounts a turn sooner; repairs stack; interrupted, nothing happens.
3. **The machines**, functional only once fully operated (the Cannon and the Vessel by 3 Engineers, the Ballista and the
   Radar by 1):
   - **Cannon** (Heat Up): instead of a ranged attack, a tile in Distance is revealed to the Cannon's side and marked
     dangerous; instead of the Cannon's next action, the tile takes massive Range Damage.
   - **Ballista** (Add On, Aim): built only onto a tower; attacking a new target takes an action of aiming (a dotted
     line to it), then that target can be attacked each action while it stays in Attack Distance.
   - **Radar** (Resonating Sweep, Radio Location): a tile within 15 and its neighbours revealed until the next planning
     phase; with the research Celestium Coated Materials, the enemy units within 15 shown as red dots in the fog,
     refreshed each planning phase.
   - **Vessel**: its Machine only (its abilities come later).

Built generic (rule 6), each type contributing its part for any content: entity conditions; counters and the effect
modifying them; duration modifications; an attack overridden by an ability; a condition on an attack's distance;
behaviours kept apart by their owner; an entity leaving the game without dying; entities giving their chain's player
vision, seen only by allies or only in the fog; a closing path's lock, opened by enemies standing on its structure alone
and closed again by its side alone.

Not in it: power (every UEE structure's and the Radar's Power Dependency, the Battery Core's grid, the Power Pole:
`MaskProvider`, `MaskCondition`, the `EntityMaskChanged` trigger; a plan of its own); dragging a line of walls (the
user: shift-clicking to place several is good enough for now); the Vessel's Absorbent Field and Fortify (later: an
interception's sharing, doodads' periodic effects, one interception per Vessel); the UEE's training and research
structures (the Factory's Train for Engineers and Vessels, the Armoury's Research: "Later", so these units come from
starting entities and the research-gated abilities are played with research off); the empty descriptions (the user's to
write); `Produce`.

## Dependencies on open work

- **#230** (the Marksman and Mortar plan's clean-up) and **#235** (the Hawk plan's clean-up) are open. This plan's
  branch is #230's with `main` (the Hawk plan's steps 1 to 4) and #235 merged into it, so the plan reads the docs as
  both leave them: the user's decisions in class summaries and `// Decided:` comments, indexed in gameplay-systems.md,
  both finished plans deleted. The merges resolve CLAUDE.md's plan rows, gameplay-systems.md (the trigger list; Health
  Kit's two decisions placed as #230 places decisions: its content's comment and the `Heal` summary), testing.md's smoke
  saves (#230's generalized list) and visual-identity.md's icon procedure (one text, with the frame the icons use).
  #230 and #235 merge first, or with this plan's PR.
- **The Hawk plan** (steps 1 to 4 merged, its clean-up in #235): nothing waits for it in code. This plan uses what
  Leadership brought: the refusal of an aim none of a targeted ability's effects finds
  (`AbilityValidator.EffectsFindTargets`: Repair's three effects, Operate's filters), and the `GameEventApplied`
  trigger with a trigger's search centred on the behaviour's owner (the Ballista's aim). "Adjacent" is its decided
  shape: tiles touching, corners included, on both levels, as the Engineer's circles of radius 1. In play: Health Kit
  heals Engineers and machines next to the Hawk (a `Heal`: unlike a repair, not a crippled machine); a led Ballista or
  Cannon reaches a tile farther, their overriding abilities too (decision 8); a Marksman or a Mortar gets a
  Watchtower's bonus. In files (conflicts only when worked on side by side): the UEE's starting entities
  (`Factions.cs`), the gameplay test blueprint, the icon lists, gameplay-systems.md, testing.md, `data.json`,
  `visual.json`.
- **Order** (decision 14): this plan's steps start once both clean-ups are merged.
- **Scenario numbers:** the next free ones in each section when a step starts; on this branch D12, E12, F32, G12, H36
  and I27.

## Where things stand (on this branch, 2026-12-26)

| | State |
|---|---|
| Engineer | Among nobody's starting entities (trained at the Factory, whose Train is commented out); its three abilities commented out. 8 health, 4 shields, 1 melee and 1 ranged armour, 8 movement, initiative 11, vision 5, a melee crowbar (1, +5 against Mechanical); light, biological. Drawn |
| Machines | Units, all mechanical and drawn, their abilities commented out (the Vessel keeps the shared unit in production). Cannon: 2×2, movement 1, a ranged 20 (distance 1–10, +20 against Structure). Ballista: 1×1, movement 0, a ranged 9 (1–9, +6 against Giant); its sprite (18×10) is named 2x2. Radar: 1×1, movement 0, no attack. Vessel: 2×2, movement 6, a melee 2 (+8 against Mechanical), giant |
| Fortifications | Built by the Battery Core on low ground its player sees (the power condition always passes); the Bastion needs the Celestium Core Upgrade with research played. The Wall's high ground, the Stairs' path, Vantage Point and Battlement are commented out; the Gate's three abilities are on. Drawn, with heights per level (the Gate's sprite is the first of nine frames, open to closed) |
| Icons | Placeholders for every ability and behaviour here |

Found by reading every ability's data against the core's handlers (each effect, behaviour, trigger, condition, flag and
modification it reaches); the descriptions are taken as the rule.

**Fortifications.** Their types are implemented (`HighGround`, `Ascendable` with its closing, a high ground's collision
searches, areas turning with their structure: the Citadel's and the Outpost's), and the pathfinding has the user's
scenarios for long stairs, gates and an enclosed base; so the Wall's high ground, the Stairs and both towers work as
data. But:
- **Battlement** adds 1 to the ranged attack's damage (`MaxAmount`), not to its distance as described; its search
  replaces the default high ground search, so a unit on a Bastion gets no distance bonus at all.
- **Vantage Point's** search takes every unit on top (decided so, decision 4): a melee unit gets the +2 vision, the
  rest being ranged attack modifications.
- Neither tower has a path up of its own: units come up from stairs, a gate or walls next to it.
- **The Gate** works as the Outpost's closing path: only its owner's allies enter it from the low ground, anyone comes
  down onto it from the high ground. It never opens (`Ascendable.Opened` is a TODO), and its Entrance (`MovementBlock`)
  does nothing (not implemented).
- Dragging walls (`Buildable.CanBeDragged`) isn't read anywhere (not in this plan).

**The Engineer.**
- **Assemble Machine** works as data for the Cannon and the Radar (a build, its help, progress and planned action are
  implemented: the Slave's builds). But **the Ballista can be placed nowhere**: its placement condition
  (`EntityCondition`: on a Watchtower or a Bastion) isn't evaluated, so it always fails. A unit candidate on a
  structure's high ground is otherwise handled (placement on the highest tiles, the unit's standing check).
- **Operate** applies an instant buff to the machine that adds 1 to its counter (`ModifyCounter`), then destroys the
  Engineer. But **`Counter` and `ModifyCounter` aren't implemented**: nothing counts, the machine's disabling buff never
  goes, and the Engineer is destroyed for nothing. The Ballista's and the Radar's counters trigger at 3, their
  descriptions say 1. "Does not have the maximum number of operating Engineers already" isn't in the data (a fully
  operated machine takes more Engineers, destroying them), and "is built" is three validators naming each machine's
  assembling buildable (none for the Vessel). The destruction counts as a kill for the machine's player and is logged
  as one ("Engineer destroyed by Cannon").
- **Repair** (three effects, one per kind of target) adds 1 Health, not 2; only an interruption stops it, not the
  Engineer's death (the Slave's Repair names both); **the Horrior's part does nothing**: a `DurationModification` isn't
  applied (a known gap). Its "Currently repairing" wait on the Engineer only counts down.

**The machines.**
- **Machine** (on birth: the counter, and a buff fully disabling the machine until death, removed by the counter's
  effect): see Operate. Fully disabled, a machine's passives wait too (the Radar's Radio Location).
- **An attack overridden by an ability** (`Target.OverridesAttacks`, `FallbackToAttack`) isn't implemented: Heat Up and
  Aim, the only abilities using it (both overriding the ranged attack, without a fallback, their target areas their
  attack's maximum distance), are plain targeted abilities with a button, beside the ranged attack.
- **Heat Up** creates a danger zone on the tile, its stats copied from the Cannon (`StatsCopiedFromSource`) and its
  vision 1 given to the Cannon's player (`ProvidesVisionToOriginPlayer`): neither is implemented (known gaps). At the
  end of the Cannon's next action the zone hurts the units on its tile with the Cannon's ranged damage
  (`OverrideRanged`, an area hit): units only, so with its ranged attack overridden the Cannon's bonus against
  structures is never used. Nothing keeps the Cannon from acting in that action (its wait only times it; a `Wait`
  carries no flags). Interrupted or destroyed, the zone goes, and its conditional effects remove a machine buff from the
  zone itself (`MachineRemoveBehaviour` on `Self`: nothing), a slip for removing the Cannon's wait
  (`HeatUpRemoveBehaviour`).
- **Aim** hurts a target (`OverrideRanged`) only when this Ballista aimed at it already (a buff with the Ballista as its
  owner), then aims again: the first use aims, each later one hits. The aim is lost when the target ends its own move
  more than 9 tiles from the Ballista (`EntityFinishedMoving`: not handled, so never) or when the Ballista is destroyed.
  Two Ballistas' aims on one unit aren't kept apart (`OwnerAllowed`, a known gap). Nothing draws the dotted line. Add On
  is text only (the placement condition is its rule).
- **Resonating Sweep** creates a 3×3 doodad giving its vision to the Radar's player until the next planning phase
  (not implemented, as for Heat Up). **Radio Location's** periodic search effect is an `ApplyBehaviour`, not a search
  (the data's own TODO), and the red dots' flags (`OnlyVisibleToAllies`, `OnlyVisibleInFogOfWar`) aren't implemented.
- Found for the Vessel's abilities (not in this plan): Absorbent Field needs an interception's sharing
  (`InterceptDamage.ShareWith`, `AmountShared`, `ReduceByTheSharedAmount`) and one interception per Vessel; Fortify
  needs doodads' periodic effects, and its buff ends at its unit's own next action, not at the Vessel's.

## Design

### 1. Walls, stairs and towers (data, visual data)

- **Data:** the Wall's High Ground, the Stairs' Ascendable, Vantage Point and Battlement on; Battlement's buff adds 1
  Distance (`MaxDistance`) instead of 1 Range Damage (decision 2); Vantage Point as it is (decision 4).
- **How it goes:** stairs next to a wall or a tower lead up onto it, in any rotation; walls side by side make a walkway
  (diagonally where the pathfinding's corner rule allows); a unit on a wall or the Gate gets the high ground buff, on a
  Watchtower the Vantage Point buff instead (every unit +2 vision, a ranged one also +1 Distance and +1 Range Damage),
  on a Bastion the Battlement buff (+1 Range Armour, +1 vision, +1 Distance); leaving takes it back; a destroyed wall or
  tower drops who stands on it, with fall damage.
- **Code:** none expected. A pathfinding test (in a class other than `PathfindingPipelineTests`, its scenario drawn)
  only for a shape the user's scenarios lack, e.g. turned stairs against a 1×1 wall.
- **Visuals:** icons (decision 12); units on walls and towers looked at (heights, sorting behind the tall Watchtower,
  the flattened view).
- **Bots:** no new type; the Battery Core builds these already.

### 2. The Gate's lock (pathfinding, core, data, visual data)

Decided (decision 3):
- **The lock:** a closing path is locked or open. Locked (as it starts), it lets only its owner's allies (its owner
  included) enter it from the low ground; open, every team. It opens when units of its owner's enemies stand on its
  structure and no unit of its owner's side does, and stays open after they leave, until units of its side stand on it
  with no enemy: then it locks again. A mix of both, or nobody, changes nothing. "On its structure" is the structure's
  whole footprint at every level (its high ground and its path, the low ground under the Gate being the Gate itself),
  what stands for a unit counting as that unit; the core knows the units on each of those tiles, so the full footprint
  costs nothing more than the path alone.
- **The pathfinding first** (rule 8): a closing path's connections for the teams it locks out follow its state when it
  changes (rarely, as a pass rule change does); tests in a class of their own (`GateTests`), each scenario drawn:
  locked, opened, still open once its enemies left, locked again.
- **The core:** the state is rules state on the path's `Ascendable` (`Opened`), looked at once every applied event is
  over (as the high ground's collisions are: `Game.Apply`), the same on every peer, never in a dry run, in the snapshot;
  the map is told when it changes. The Outpost's path follows the same rule (being 1×1, a mix can't happen there).
- **The Entrance:** its movement block leaves the data (the passive stays as the rule's text, as the Ballista's Add On;
  `MovementBlock` stays unimplemented, refused by a content check); the Gate's descriptions say the lock (proposed in
  the step's PR).
- **Visuals** (decision 12): the Gate drawn locked or open from its nine frames (frame 8 locked, frame 0 open), the
  frames between played as the change if the visual data can play a sequence once (today a sprite's frames loop),
  otherwise the two end frames; icons.

### 3. The Engineer; Assemble Machine (core, data, visual data)

- **`EntityCondition`** (core, generic): `Exists` / `DoesNotExist` counts the entities of its blueprint among its
  targets against `AmountOfEntitiesRequired`: for a tile, those occupying it at its level and, for a high-ground tile,
  the one providing it; for an entity, itself. So the Ballista's tiles must be a Watchtower's or a Bastion's high
  ground.
- **Data:** Assemble Machine on the Engineer, the Assembling passives on the Cannon, the Ballista and the Radar; three
  Engineers and a Watchtower among the UEE's starting entities (decision 13).
- **How it goes:** in the planning phase an Engineer places a machine on adjacent tiles (the Cannon and the Radar on
  unoccupied low ground without mountains, the Ballista onto a Watchtower's or a Bastion's high ground next to it) and
  builds it as its planned action (sitting out the action phase) each turn until complete: its Scraps at once, its
  Celestium from its player's production each turn. Other Engineers next to it help, each adding that production, up
  to the machine's limit (the Cannon 3, the Ballista and the Radar 1). The Ballista stands on its tower with the tower's
  bonus, and falls with it. An Engineer on the ground next to a Watchtower assembles, operates and repairs the Ballista
  on it (its placement area and its targets are the tiles around it, whatever their level), so a Watchtower alone
  serves the Ballista; stairs, a gate or walls next to a tower are only for other units to climb it.
- Until step 4 a built machine acts as a plain unit (its Machine passive comes with Operate); its own abilities come in
  their steps.

### 4. Machines and Operate (core, data)

- **`Counter`** (core behaviour, generic): a count from 0 up to its maximum (`Behaviour.Count`: in its box and the
  snapshot); reaching its trigger amount (and its multiples, with `TriggerAtMultiples`) runs its effects from its owner,
  continuing the chain that applied it; with `SelfRemoveAfterAmountReached` it goes once at its maximum; its duration
  as any behaviour's. `SeparateDurations` (each count its own duration) is refused by a content check until content
  needs it.
- **`ModifyCounter`** (core effect, generic): adds to, subtracts from or sets the named counters on its targets, within
  0 and their maximum (reaching the trigger amount runs the counter's effects); other changes refused by a content
  check.
- **Leaving the game** (core, data; decision 6, to confirm): `Destroy` gains a field of its own (proposed
  `LeavesTheGame`, false by default): its entity leaves the game rather than dying. Its on-death behaviours don't run
  (as with `BlocksBehaviours`), nobody is credited with a kill (`Metrics`), and the event log writes that it left, with
  the ability of its chain ("Engineer left the game (Operate)"), not "destroyed by Cannon". The core: `Entity.Destroy`
  is told it is a leave, the registry's destroyed notification carries it (as it carries whether on-death behaviours
  run), the metrics and the event log read it. For any content making an entity leave without dying (boarding,
  sacrificing itself into a structure).
- **Data:** the Machine passives on (the Cannon, the Ballista, the Radar, the Vessel; a Vessel among the UEE's starting
  entities, decision 13); counters triggering at, and counting up to, the operators their descriptions name (decision
  2); Operate on, aimed only at a machine that still has its disabling buff (it is born with it and the counter's effect
  removes it, so: built and not fully operated), in place of the three validators naming the assembling buildables; the
  Engineer's destroy leaving the game.
- **How it goes:** a built machine is fully disabled, its box counting its operators (1 of 3); in its action an Engineer
  next to it operates it: the count goes up and the Engineer leaves the game; at the machine's number the machine
  works, from the next action phase (the initiative order was rolled without it). A fully operated machine, or one
  being assembled, is refused with the reason, the Engineer keeping its action. Operators stay with their machine (the
  data has no way out) and go with it.

### 5. Repair (core, data)

- **`DurationModification`** (core, generic): changes the remaining duration of the named behaviour on the modified
  entity (subtract, add or set, in its duration's own counts: phases or actions), ending it at once when nothing is
  left, as if its duration ran out (a wait then applies its next behaviour); a behaviour lasting until death, or an
  instant one, is unchanged.
- **Data** (decisions 2, 7): a repair adds 2 Health and ends with the Engineer's death too; a stat change, as the
  Slave's, not a heal.
- **How it goes:** in the planning phase an Engineer aims Repair at an adjacent own or allied structure or machine that
  isn't at full health, or an own or allied mounting Horrior (anything else refused, with the reason), as its planned
  action; at the next planning phase's start the structure or machine gains 2 Health up to its maximum, and the Horrior
  mounts a turn sooner; each Engineer's repair adds its own; silenced, stunned or killed before then, nothing. A
  scenario pins the order at that planning phase's start, where the wait counts down and the repair ends at once.

### 6. The Ballista: an attack overridden by an ability; Aim (core, client, data, visual data)

- **An attack overridden by an ability** (core, generic; decision 8, to confirm):
  - **The list of attack types:** the ability stands in for each attack type it lists. An attack of such a type (the
    client's attack, `LocalPlayer.RequestAttack`, `LegalAttacks`, so also `MustExecuteAttack`) uses the ability
    instead, as the attack action, with the ability's validators, cooldown and research; each use stands in for one
    attack, the one the attack command names (as for plain attacks), so with two types listed, an attack of either.
  - **Its reach** is the attack it stands in for: that attack's minimum and maximum distance with all their
    modifications (the high ground, a tower, Leadership), checked as that attack is (a ranged one ignoring paths, a
    melee one needing a path). An actor without an attack of a listed type can't use it for that type (a content check
    warns when the actors carrying it lack one).
  - **`TargetArea`:** an overriding ability's own area would be a second reach disagreeing with the first, so the data
    makes it optional: required for a plain targeted ability, refused for an overriding one (the data's constructor
    says so). Heat Up's and Aim's areas leave the data: their reach becomes their ranged attack's (1–10 and 1–9) and
    its bonuses. Kept as a limit instead, a tower's or Leadership's bonus wouldn't count, against "in Distance".
  - **Aimed at tiles** (Heat Up: its first effect targets a tile): the attack is aimed at a tile within the reach, a
    command of its own (`LocalPlayer`; its bot case, weight and contract); `LegalAttacks` lists entities only, so a
    tile-aimed override gives a `MustExecuteAttack` actor no legal attack.
  - **`FallbackToAttack`:** where the ability can't be used (its validators, cooldown, research), the plain attack is
    made instead; neither of the plan's abilities uses it, a test-content scenario covers it.
  - No button: the panel describes it as a passive's; the attack overlay is the attack's.
  - Today only Heat Up and Aim list attack types, so nothing else changes.
- **A condition on an attack's distance** (core, data, generic; decision 9): a condition of its own (proposed
  `AttackDistanceCondition`: an attack type and whose attack, e.g. `Location.Origin`) passes while its targets are
  within that attack's distance (`Exists`) or out of it (`DoesNotExist`), measured as that attack's reach is
  (`Actor.GetAttackTargetTiles`: its maximum and minimum distance with their modifications).
- **Behaviours kept apart by their owner** (core, generic: `OwnerAllowed`, `HasSameInstanceForAllOwners`,
  `ApplyBehaviour.BehaviourOwner`): one instance per owner on an entity, each with its own stacking and duration; a
  condition naming an owner finds that owner's instance; `RemoveBehaviour.BehaviourOwner` implemented (its content check
  lifted).
- **Aim** (data; decision 9, to confirm): the aim buff's triggers are `GameEventApplied` with the attack distance
  condition (out of the origin's ranged attack distance) and the Ballista's destruction. Why after every event rather
  than after the target's own move: the two come apart in more ways than that move. The target is pushed (Unleash the
  Rage), teleported, or carried by what drags it; and the Ballista's own distance shrinks: its tower destroyed (it falls
  and loses the tower's +1), a Leadership bonus ending, the Ballista pushed. Looked at only after the target's own
  moves, an aim would survive all of these: back in reach the Ballista would hit without aiming again, and meanwhile the
  target's box and the dotted line would show an aim on a target out of reach. `GameEventApplied` (Leadership's,
  already there) is looked at once every applied event is over and catches every one of them, at the cost of one
  distance check per aim after each event (a game has a few aims).
- **How it goes:** a functional Ballista's ranged attack is Aim: on a new target its action only aims (a dotted line
  from the Ballista to the target, seen by both players while they see either end), each later action on that target
  hits it (9, +6 against giants; on a Watchtower 1 more, and from a tile farther), until the target is out of its Attack
  Distance or the Ballista dies; two Ballistas aim at one unit each on its own.
- **Visuals:** the dotted line, a behaviour's visual drawing a line from the behaviour's owner to its entity (decision
  12); icons.
- **Bots:** an attack that is an ability goes through the attack command; a tile-aimed one (step 7) is a command with
  its own case, weight and contract.

### 7. The Cannon: Heat Up (core, data, visual data)

- **An entity giving its chain's player vision** (core, generic: `ProvidesVisionToOriginPlayer`): while it has the
  flag, an entity's vision counts for its chain origin's player too; a doodad gets its stats from its source when
  `StatsCopiedFromSource` (then its buff sets its vision to 1).
- **Data** (decisions 2, 10): the Cannon's wait becomes a buff disabling its abilities, attacks and moves until the end
  of its next action; the zone's search takes structures too; its conditional effects remove the Cannon's wait (the
  slip); its target area leaves the data (design 6).
- **How it goes:** a functional Cannon's ranged attack is Heat Up: aimed at a tile in its Attack Distance (10, more
  with a bonus), the tile and its neighbours are seen by the Cannon's player until the blast, and enemies see the zone
  where they see its tile; the Cannon's next action is spent heating up (nothing else possible), and at its end
  everything on the tile (units and structures of any player, on both levels) takes the Cannon's ranged damage (20, +20
  against structures) less its armour; the Cannon silenced or destroyed meanwhile, no blast, and the zone goes.
- **Visuals:** the zone's look (decision 12), icons.
- **Bots:** the tile-aimed attack's command (design 6).

### 8. The Radar (core, data, visual data)

- **Seen only by allies, or only in the fog** (core, generic: `OnlyVisibleToAllies`, `OnlyVisibleInFogOfWar`): an
  entity with such a flag is seen only by its player and their allies, or only where its tiles are in the fog for the
  one looking (drawn above the fog there).
- **Data** (decisions 2, 11): Radio Location's periodic search a `Search` (the enemy units within 15, both levels) at
  each planning phase's start (`AppliedOnPlanningPhaseStart`, as Health Kit's), putting a red dot on each, the earlier
  dots gone; its description says the dots are refreshed each planning phase.
- **How it goes:** Resonating Sweep: a tile within 15 and its neighbours seen by the Radar's player until the next
  planning phase (the sweep's doodad gives vision, design 7). Radio Location (with its research): at each planning
  phase's start a red dot on every enemy unit within 15, seen by the Radar's player and allies only where that unit is
  in the fog, for that planning phase.
- **Visuals:** the sweep's and the dots' looks, icons.

### What still works when only the data changes (rule 6)

- an entity condition for any blueprint, amount and target (tiles of either level, entities);
- a counter of any maximum, trigger, multiples, self-removal and duration, modified by any effect, running any effects;
- a duration modification of any behaviour by any amount, its duration counted in phases or in actions;
- an attack of any listed type overridden by any targeted ability (at entities or tiles), with or without a fallback,
  its reach the overridden attack's with all its modifications; an attack distance condition for any attack type and
  attacker;
- behaviours kept apart by owner, for any behaviour and owner; any entity leaving the game through a destroy saying so;
- vision given to its chain's player by any entity with the flag, of any size and vision; the visibility flags for any
  entity;
- the lock for any closing path, owner and structure size (the Outpost's too).

Shortcuts: none planned. A counter's separate durations and changes of its maximum are refused by content checks until
content needs them (registered as known gaps in gameplay-systems.md).

### Considered and not chosen

- **A movement block for the Gate's Entrance:** enemies blocked from the passage on both levels; the lock already does
  the Gate's job, and the block would need team-only filters in the pathfinding (it builds graphs per team) for a second
  rule over the same tiles.
- **The lock judged on the path alone:** the user's rule takes the structure's whole footprint; the core knows the units
  on every tile of it, so the path alone would save nothing.
- **The aim lost only after the target's own move** (the data's `EntityFinishedMoving`): pushes, teleports, carrying
  and a shrinking Ballista distance would keep it (design 6).
- **The aim's distance as the data's 9 tiles:** a Ballista on a Watchtower reaches 10, and the description says "Attack
  Distance".
- **An overriding ability aimed within its own area, or within both:** the descriptions say "in Distance", and a
  tower's or Leadership's bonus wouldn't count.
- **The Cannon acting in its heating action** (the data as written): "instead of the next Cannon's action" says it
  doesn't.
- **Operators kept as units inside their machine:** the data has no way out, and a machine's death would have to place
  them.
- **A plan per machine:** they share the Engineer's operating and the override; one plan reviews them together.

## Decisions (agreed with the user, 2026-12-26)

1. **The Vessel:** only its Machine in this plan (step 4); its Absorbent Field and Fortify later.
2. **Data slips fixed to their descriptions:** Battlement +1 Distance (not +1 Range Damage); the Ballista and the Radar
   operated by 1 (their counters trigger at 3); Repair +2 Health (not +1) and ended by the Engineer's death too (as
   the Slave's); Heat Up's interruption removing the Cannon's wait (not a machine buff on the zone); Radio Location's
   periodic search a `Search` (its TODO).
3. **The Gate's lock:** opened while only enemies stand on the Gate, staying open for everyone until only its side
   stands on it; a mix changes nothing; the structure's whole footprint counts (design 2). The Entrance's movement block
   dropped.
4. **Vantage Point** for every unit on top: a melee unit, without a ranged attack, gets the vision only.
5. **Dragging walls:** not in this plan (shift-clicking is good enough for now).
6. **An operating Engineer** leaves the game without dying. Proposed data (to confirm): `Destroy.LeavesTheGame`
   (design 4).
7. **Repair** as a stat change, as the Slave's: a crippled machine is repaired, nothing in the event log.
8. **An overriding ability** aimed within the overridden attack's reach. Proposed (to confirm): each use stands in for
   the attack the command names, its reach that attack's; `TargetArea` refused for an overriding ability (design 6).
9. **The aim** kept while the target is in the Ballista's Attack Distance (its ranged attack's, with its modifications).
   Proposed (to confirm): looked at after every event (`GameEventApplied`), with the reasons in design 6.
10. **Heat Up:** the Cannon's next action spent heating up; the blast hitting structures too; the zone seen by enemies
    only where they see its tile.
11. **The Radar's dots:** refreshed each planning phase, its description saying so; shown for that planning phase, as
    the data has them.
12. **Visuals:** icons from the concept art's icon sheets and `assets/icons/`, shown before committing; the dotted line
    (seen by both players while they see the Ballista or its target), the danger zone, the sweep and the red dots drawn
    as each step proposes; the Gate's look by its lock, if possible.
13. **Starting entities for testing:** three Engineers and a Watchtower (step 3), a Vessel (step 4). A Watchtower alone
    serves the Ballista (design 3). Proposed: a Gate too (step 2), a path up of its own, so the bots climb from the
    first turn; stairs next to walls and towers come from scenarios and smoke saves (starting entities are placed
    apart, and a layout of adjacent ones would be a feature of its own).
14. **Order:** after both clean-ups.
15. **Names and messages:** proposed in each step's PR (refusals, boxes, the Gate's and Radio Location's
    descriptions), the user's to change.

## Steps (one PR each)

1. **Walls, stairs and towers** (data, visual data, smoke save). Design 1; decisions 2, 4, 12.
   - Scenarios (F): a unit climbs stairs onto a wall (both rotations) and walks along walls, seeing and shooting a tile
     farther; on a Watchtower a ranged unit sees 2 farther and shoots a tile farther for 1 more, a melee unit sees 2
     farther; on a Bastion +1 ranged armour, vision and distance; each taken back on leaving; one high ground buff
     between a wall and a Gate; a destroyed wall or tower drops its units with fall damage; a continued save.
   - Gameplay test blueprint: the rampart (1×1 high ground without a path of its own), the steps (a 2×1 path up, not
     closing), the lookout (1×1 high ground whose collision search gives its own buff: vision, ranged distance and
     damage), the keep (2×2, its own buff: ranged armour, vision, distance).
   - Icons; smoke save `fortifications.save`; looked at in the game.
2. **The Gate's lock** (pathfinding, core, data, visual data, smoke save). Design 2; decisions 3, 12, 13.
   - Pathfinding tests (`GateTests`): locked to enemies from the low ground; open for every team; a larger mover.
   - Core tests: the lock's state from who stands on the footprint (enemies alone, its side alone, a mix, nobody, what
     stands for a unit), the same after a continued save.
   - Scenarios (F): own and allied units pass through and go up while enemies can't; an enemy coming down from the walls
     onto the Gate opens it, its allies passing after it has left; an own unit alone on it locks it again; a mix changes
     nothing; the Outpost alike; a continued save.
   - Gameplay test blueprint: the gatehouse's lock (the existing closing high ground).
   - Docs: architecture.md's "Movement and occupation" (the lock), the Ascendable summaries.
   - Icons and the Gate's look by its lock; a Gate among the UEE's starting entities (if agreed); smoke save
     `gate.save`; looked at in the game.
3. **The Engineer; Assemble Machine** (core, data, visual data, smoke save). Design 3; decisions 12, 13.
   - Core tests: `EntityCondition` (a tile's occupants, a high ground's provider, amounts, `DoesNotExist`, entities).
   - Scenarios (E): a Cannon built over turns by an Engineer helped by two more (a fourth refused), each sitting out the
     action phases; a Radar by one; a Ballista only onto a Watchtower or a Bastion next to it (refused on the ground),
     by an Engineer on the ground, standing there with the tower's bonus, falling with it; a continued save.
   - Gameplay test blueprint: the mechanic (assembles machines on adjacent tiles, helped up to each machine's limit),
     the turret (built only onto a tower).
   - Bots: the report read with the Engineers in play (what it exposes is a real bug).
   - Icons; smoke save `assemble-machine.save`; looked at in the game (the Ballista on the Watchtower, its placement).
4. **Machines and Operate** (core, data, smoke save). Design 4; decisions 1, 2, 6, 13.
   - Core tests: `Counter` (trigger, multiples, maximum, self-removal, duration), `ModifyCounter` (add, subtract, set,
     limits), a destroy leaving the game (no on-death behaviours, no kill, its log entry), the content checks.
   - Scenarios (I, L): a built machine sits out the action phases until its operators came, then acts from the next one,
     each operator gone from the game and logged as leaving; a fully operated machine and one being assembled refused,
     the Engineer keeping its action; the Vessel operated by three; the box's count on every peer; a continued save.
   - Gameplay test blueprint: the machine (fully disabled until its number of operators), the mechanic operates.
   - Bots: a weight aiming targeted abilities at entities in their area (as `TargetTileInReach` for tiles) if the report
     shows Operate never accepted; `BotChecks`: a counter's count within 0 and its maximum.
   - Docs: gameplay-systems.md's tables (`Counter`, `ModifyCounter`) and known gaps.
   - Icons; smoke save `operate.save`; looked at in the game (the count, the machine waking).
5. **Repair** (core, data, smoke save). Design 5; decisions 2, 7.
   - Core tests: `DurationModification` (a wait shortened, ending at once at nothing left, counted in actions, lasting
     until death unchanged).
   - Scenarios (H, I): a structure and a machine gain 2 at the next planning phase's start, 4 with two Engineers, not
     over their maximum; the Engineers sit out the action phase; silenced or killed meanwhile, nothing; a mounting
     Horrior mounts a turn sooner; a full-health or enemy target refused with the reason; a continued save.
   - Gameplay test blueprint: the mechanic repairs (and shortens a waiting transformation).
   - Docs: the known gap of duration modifications gone.
   - Icons; smoke save `repair.save`.
6. **The Ballista: an attack overridden by an ability; Aim** (core, client, data, visual data, smoke save). Design 6;
   decisions 8, 9, 12.
   - Core tests: the override's reach (each listed type, modifications, the fallback), the attack distance condition,
     behaviours kept apart by owner (instances, conditions, removal).
   - Scenarios (H, G): with test content, a unit whose ranged attack is an ability (at an entity within the attack's
     reach with a bonus, its cooldown, a fallback, `MustExecuteAttack`); the Ballista's first action on a target aims,
     the next ones hit, another target aims again; the aim lost by a move, a push or a teleport out of reach, by the
     tower's destruction and by the Ballista's death; two Ballistas on one unit; from a Watchtower 10 tiles; a continued
     save.
   - Gameplay test blueprint: the turret's aim.
   - Bots: the attack command through the ability, its contract; `BotChecks`: no two instances of one owner on an
     entity.
   - Docs: gameplay-systems.md (the override in Abilities, owners in Behaviours, the condition in Logic, known gaps),
     data-pipeline.md (the line), the abilities diagram.
   - Icons; smoke save `aim.save`; looked at in the game (the overlay of an attack that is an ability, the dotted line).
7. **The Cannon: Heat Up** (core, client, data, visual data, smoke save). Design 7; decisions 2, 10, 12.
   - Core tests: vision given to the chain's player (a doodad, a unit; ended with the flag), stats copied from the
     source; the tile-aimed attack command.
   - Scenarios (H, F): the Cannon heats a tile 10 away, its player sees around it, its next action spent, then the
     units and structures on the tile (both levels) hurt; silenced or destroyed meanwhile, nothing; a led Cannon a tile
     farther; a continued save.
   - Gameplay test blueprint: the bombard (its ranged attack marks a tile and blasts it at the end of its next action).
   - Bots: the tile-aimed attack's case, weight and contract.
   - Icons and the zone's look; smoke save `heat-up.save`; looked at in the game.
8. **The Radar** (core, data, visual data, smoke save). Design 8; decisions 2, 11, 12.
   - Core tests: the visibility flags (allies only, fog only), on every peer.
   - Scenarios (F, D): the sweep's tiles seen until the next planning phase; dots on the enemy units within 15 in the
     fog only, for the Radar's player and allies, refreshed at each planning phase's start; with research played, none
     before the research; a continued save.
   - Gameplay test blueprint: the sounder (sweeps a tile, dots the enemies in the fog).
   - Icons and looks; smoke save `radar.save`; looked at in the game (the dots above the fog).
9. **The hard-coded solutions review** (always before the clean-up, `/implementation-plan`): the whole change read
   against rule 6. Above all: no code naming this plan's content; entity conditions, counters, duration modifications,
   the override, the attack distance condition, owner-kept behaviours and the lock for any data (the lists above); two
   numbers the descriptions tie with nothing checking them (a machine's helper limit and its operators).
10. **The clean-up** (always last, `/implementation-plan`): what lasts moves into the permanent docs (with the findings
    for the Vessel's abilities as known gaps), the plan is deleted, the context files are trimmed.
