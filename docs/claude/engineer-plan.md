# Plan: the UEE's Engineer, its machines and fortifications

Status: **agreed with the user (2026-12-26; decisions 8, 13 and 16 on 2026-12-27); steps 1 to 10 done.** Builds on the clean-ups of the
Marksman and Mortar plan (#230) and the Hawk plan (#235), both merged: see "Dependencies on open work".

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
2. **The Engineer**, working on what its melee attack reaches:
   - **Assemble Machine** (planning, its action): a Cannon, a Ballista (only onto a Watchtower or a Bastion) or a Radar;
     Engineers help, up to the number operating the machine, each adding its player's production.
   - **Operate** (action): a built machine that isn't fully operated gains the Engineer as an operator.
   - **Repair** (planning, its action): at the next planning phase's start a structure or machine gains 2 Health, a
     mounting Horrior mounts a turn sooner; repairs stack; interrupted, nothing happens.
3. **The machines**, functional only once fully operated (the Cannon and the Vessel by 3 Engineers, the Ballista and the
   Radar by 1):
   - **Cannon** (Heat Up): instead of a ranged attack, a tile in Distance is revealed to the Cannon's side and marked
     dangerous; instead of the Cannon's next action, the tile takes massive Range Damage.
   - **Ballista** (Add On, Aim): built only onto a tower; attacking a new target takes an action of aiming (a dotted
     line to it), then that target can be attacked each action while it stays in Attack Distance.
   - **Radar** (Resonating Sweep, Radio Location): a tile within 15 and its neighbours revealed until the next planning
     phase; with the research Celestium Coated Materials, the enemy units within 15 shown as red dots in the fog, in
     both phases, updated at each planning phase's start.
   - **Vessel**: its Machine only (its abilities come later).

Built generic (rule 6), each type contributing its part for any content: an entity's level by its footprint; entity
conditions; an ability's area as its owner's attack reach (an option of the data's areas); counters and the effect
modifying them; duration modifications; a destroy that isn't a death; an ability type standing in for one of its
actor's attacks; a condition on an attack's distance; behaviours kept apart by their owner; entities giving their
chain's player vision, seen only by allies or only in the fog; a closing path's lock.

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
  trigger with a trigger's search centred on the behaviour's owner (the Ballista's aim). In play: Health Kit heals
  Engineers and machines next to the Hawk (a `Heal`: unlike a repair, not a crippled machine); a led Ballista or Cannon
  reaches a tile farther, their attack overrides too (design 7); a Marksman or a Mortar gets a Watchtower's bonus. In
  files (conflicts only when worked on side by side): the UEE's starting entities (`Factions.cs`), the gameplay test
  blueprint, the icon lists, gameplay-systems.md, testing.md, `data.json`, `visual.json`.
- **Order** (decision 14): this plan's steps start once both clean-ups are merged.
- **Scenario numbers:** the next free ones in each section when a step starts; on this branch D12, E12, F32, G12, H36
  and I27.

## Where things stand (on this branch, 2026-12-26)

| | State |
|---|---|
| Engineer | Among nobody's starting entities (trained at the Factory, whose Train is commented out); its three abilities commented out. 8 health, 4 shields, 1 melee and 1 ranged armour, 8 movement, initiative 11, vision 5, a melee crowbar (distance 1, 1 damage, +5 against Mechanical); light, biological. Drawn |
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
  down onto it from the high ground. It never opens (`Ascendable.Opened` is a TODO meant for "the ascendable
  positions"; the data's `ClosingEnabled` summary speaks of its path's areas), and its Entrance (`MovementBlock`) does
  nothing (not implemented).
- Dragging walls (`Buildable.CanBeDragged`) isn't read anywhere (not in this plan).

**The Engineer.**
- **Assemble Machine** works as data for the Cannon and the Radar (a build, its help, progress and planned action are
  implemented: the Slave's builds). Its placement area is a circle of radius 1: positions, not levels, so from the
  ground next to a tower it would reach the tower's top. And **the Ballista can be placed nowhere**: its placement
  condition (`EntityCondition`: on a Watchtower or a Bastion) isn't evaluated, so it always fails. A unit candidate on a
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
  (the data's own TODO), its dots last only the planning phase, and their flags (`OnlyVisibleToAllies`,
  `OnlyVisibleInFogOfWar`) aren't implemented.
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
- **Visuals:** units on walls and towers looked at (heights, sorting behind the tall Watchtower,
  the flattened view).
- **Bots:** no new type; the Battery Core builds these already.

### 2. A larger entity's level (core, client; the pathfinding where its point is concerned)

Decided (decision 16, the user's rule), designed so:
- **The rule:** an entity is on high ground when at least one tile of its footprint is a high-ground tile, and its
  height is the highest tile's in its footprint. Nothing changes for a 1×1 entity; a structure stands on the ground and
  a doodad covers the tiles of its one level, as now.
- **Two things in one flag today:** `Entity.IsOnHighGround` is both where the entity stands (its primary point's level:
  its point in the pathfinding, the tile of its primary position, its occupied tiles: that tile and the highest one at
  each other position) and the rules' "on high ground". The first stays as it is, under a name of its own (proposed in
  the PR); the second becomes the footprint's, read from its occupied tiles: the "low ground only" and "high ground
  only" validators, vision from high ground (`Actor.GetVision`), the entities right below a ranged attacker
  (`Unit.GetAttackTargetTiles`), the fall, the drawn height (the highest tile's offset, step by step while it moves),
  `BotChecks`. Which high grounds' buffs a unit gets stays their searches' (by the tiles they find: on two high grounds,
  both; a non-stacking buff once).
- **The fall** (`Destruction`): when a high ground's provider goes, an entity on it falls (dropped, with fall damage)
  only when none of its footprint's tiles is high ground without it. With another high-ground tile left, it stays up,
  unhurt: it occupies the low ground's tiles where the provider was (its primary point too, when it stood there: where
  it stands, not a fall), its height the highest tile left. So a larger unit standing partly on a step from the low
  ground, being on high ground, now falls when its last high-ground tile goes (today it only occupies the low tile).
- **The pathfinding first** (rule 8): a unit left with part of its footprint on the low ground where a high ground was
  (its point on either level) must still move on from there: tests in its test project (a 2×2 left on three walls and
  the hole of the fourth, its point in the hole or on a wall; a 2×2 left half on a step), fixed there if it can't.
- **Visuals:** the drawn height from the highest tile; no new assets.

### 3. The Gate's lock (data, pathfinding, core, visual data)

Decided (decision 3), designed so:
- **Data:** no new field; the rule is `Data.Ascendable.ClosingEnabled`'s, its summary rewritten to say it: "If true,
  the path has a lock. Locked (as it starts), only the owner's allies (the owner included) come onto the path from the
  low ground; open, everyone does. Who stands on the owner's whole footprint decides it (any of its tiles, at any
  level: the path and the owner's high ground): only units of the owner's enemies open it, only units of the owner's
  side lock it again, both or nobody change nothing." So the area is the owner's footprint (the Gate's 1×4) for any
  structure with a closing path, written in the data's summary rather than left implicit. The Gate's descriptions say
  the lock to players; the Entrance's movement block leaves the data (its passive stays as the rule's text, as the
  Ballista's Add On; `MovementBlock` stays unimplemented, refused by a content check).
- **The core:** the lock is rules state on the core `Ascendable` (`Opened`, false at first). A game rule (as
  `HighGroundCollisions` and `GameEventTriggers`, in `Game.Apply` once every applied event is over) looks at each
  closing path on the map, by its owners' instance ids, on every peer, never in a dry run, also while a save loads: it
  takes the units standing on the owner's footprint (each position's high-ground tile: the low ground there is the
  structure itself; an occupying doodad standing for a unit counts as that unit), splits them by team against the
  owner's (its allies, its own included, and its enemies), and sets `Opened` to true when there are only enemies, to
  false when there are only its side, leaving it otherwise. A change tells the map (the pathfinding, the views: the
  Gate's look); the snapshot has the state, so peers parting on it are caught at the sync points.
- **The pathfinding first** (rule 8): it asks an entity whether a connection is allowed
  (`AllowsConnectionBetweenPoints`, the core `Ascendable` answering by `Opened`) when it builds the connections, so a
  changed answer needs the entity's connections built again for every team, as the core asks it when the lock changes
  (rarely: as a pass rule change). Tests in a class of their own (`GateTests`), each scenario drawn: locked, enemies
  can't come in from the low ground; opened, they can; locked again, they can't; its side always can; a larger mover.
- **How it goes:** own and allied units pass through the Gate's middle and go up from it; enemies can't come in from the
  low ground; an enemy unit that came onto the Gate from the walls, alone, opens it, and it stays open for everyone
  after that unit has gone, until own or allied units stand on it alone; while both sides stand on it, it stays as it
  was.
  The Outpost's path follows the same rule (being 1×1, both sides can't stand on it at once).
- **Visuals** (decision 12): the Gate drawn locked or open from its nine frames (frame 8 locked, frame 0 open), the
  frames between played as the change if the visual data can play a sequence once (today a sprite's frames loop),
  otherwise the two end frames.

### 4. The Engineer; Assemble Machine (core, client, data, visual data)

- **An area that is an attack's reach** (core, client, data, generic; decision 13): one more shape an ability's area
  can be in the data, `AttackReach`, naming an attack type: the tiles its owner's attack of that type reaches, as that
  attack would, by level (a melee one along the paths its team can pass, so nothing on high ground from below without a
  path up, both levels from a path's step; a ranged one within its distances), with the attack's modifications.
  - **An option each ability takes or not:** a build's placement area (`Build.PlacementArea`) and a targeted ability's
    target area (`Target.TargetArea`) may be one: the Engineer's three abilities take `AttackReach(Melee)`, the
    Ballista's and the Cannon's attack overrides `AttackReach(Ranged)` (design 7). Every other ability keeps its shape:
    the Battery Core's builds, the other targeted abilities.
  - **Refused by a content check** where there is no owner's attack to follow (a search's shape, a leash area, a mask's
    shape, a build into its own walkable tiles) and on an owner without that attack type.
  - **The core** checks it tile by tile (`Actor.GetAttackTargetTiles`): a target's tiles at their level, placements
    already being tile by tile; **the client** shows those tiles, at their level, as where the ability can be aimed.
- **`EntityCondition`** (core, generic): `Exists` / `DoesNotExist` counts the entities of its blueprint among its
  targets against `AmountOfEntitiesRequired`: for a tile, those occupying it at its level and, for a high-ground tile,
  the one providing it; for an entity, itself. So the Ballista's tiles must be a Watchtower's or a Bastion's high
  ground.
- **Data:** Assemble Machine on the Engineer, its placement area its melee reach (`AttackReach(Melee)`: the user's
  decision 13); the Assembling passives on the Cannon, the Ballista and the Radar; three Engineers and a Watchtower
  among the UEE's starting entities (decision 13; the Gate joins them in step 3).
- **How it goes:** in the planning phase an Engineer places a machine on tiles its crowbar reaches (the Cannon and the
  Radar on unoccupied low ground without mountains; the Ballista onto a Watchtower's or a Bastion's high ground, so
  the Engineer stands up there next to it: on a wall or a gate next to the tower, or on the top step of stairs leading
  to it) and builds it as its planned action (sitting out the action phase) each turn until complete: its Scraps at
  once, its Celestium from its player's production each turn. Other Engineers reaching it help, each adding that
  production, up to the machine's limit (the Cannon 3, the Ballista and the Radar 1). The Ballista stands on its tower
  with the tower's bonus, and falls with it.
- **Bots:** a Ballista needs a way up next to a tower, and starting entities are placed apart, so the bot games will
  rarely see one (the Battery Core builds stairs and walls at random); scenarios and the smoke save cover it.
- Until step 4 a built machine acts as a plain unit (its Machine passive comes with Operate); its own abilities come in
  their steps.

### 5. Machines and Operate (core, data)

- **`Counter`** (core behaviour, generic): a count from 0 up to its maximum (`Behaviour.Count`: in its box and the
  snapshot); reaching its trigger amount (and its multiples, with `TriggerAtMultiples`) runs its effects from its owner,
  continuing the chain that applied it; with `SelfRemoveAfterAmountReached` it goes once at its maximum; its duration
  as any behaviour's. `SeparateDurations` (each count its own duration) is refused by a content check until content
  needs it.
- **`ModifyCounter`** (core effect, generic): adds to, subtracts from or sets the named counters on its targets, within
  0 and their maximum (reaching the trigger amount runs the counter's effects); other changes refused by a content
  check.
- **A destroy that isn't a death** (core, data, generic; decision 6): `Destroy.IgnoreOnDeath` (false by default): its
  entity leaves the game without dying, so nothing that reacts to a death happens. Its on-death behaviours don't run (as
  with `BlocksBehaviours`), nobody is credited with a kill (`Metrics`), and the event log writes that it left, with the
  ability of its chain ("Engineer left the game (Operate)"), not "destroyed by Cannon". `Entity.Destroy` is told so, and
  the registry's destroyed notification carries it (as it carries whether on-death behaviours run).
- **Data:** the Machine passives on (the Cannon, the Ballista, the Radar, the Vessel; a Vessel among the UEE's starting
  entities, decision 13); counters triggering at, and counting up to, the operators their descriptions name (decision
  2); Operate on, its target area the Engineer's melee reach (`AttackReach(Melee)`, decision 13), aimed only at a
  machine that still has its disabling buff (it is born with it and the counter's effect removes it, so: built and not
  fully operated), in place of the three validators naming the assembling buildables; the Engineer's destroy
  `IgnoreOnDeath`.
- **How it goes:** a built machine is fully disabled, its box counting its operators (1 of 3); in its action an Engineer
  reaching it operates it: the count goes up and the Engineer leaves the game; at the machine's number the machine
  works, from the next action phase (the initiative order was rolled without it). A fully operated machine, or one
  being assembled, is refused with the reason, the Engineer keeping its action. A Ballista on its tower is operated
  from up next to it, not from the ground below. Operators stay with their machine (the data has no way out) and go
  with it.

### 6. Repair (core, data)

- **`DurationModification`** (core, generic): changes the remaining duration of the named behaviour on the modified
  entity (subtract, add or set, in its duration's own counts: phases or actions), ending it at once when nothing is
  left, as if its duration ran out (a wait then applies its next behaviour); a behaviour lasting until death, or an
  instant one, is unchanged.
- **Data** (decisions 2, 7): a repair adds 2 Health and ends with the Engineer's death too; a stat change, as the
  Slave's, not a heal; its target area the Engineer's melee reach (`AttackReach(Melee)`, decision 13).
- **How it goes:** in the planning phase an Engineer aims Repair at an own or allied structure or machine it reaches
  that isn't at full health, or an own or allied mounting Horrior (anything else refused, with the reason), as its
  planned action; at the next planning phase's start the structure or machine gains 2 Health up to its maximum, and the
  Horrior mounts a turn sooner; each Engineer's repair adds its own; silenced, stunned or killed before then, nothing.
  A tower is repaired from the ground next to it, a Ballista on it from up next to it. A scenario pins the order at
  that planning phase's start, where the wait counts down and the repair ends at once.

### 7. The Ballista: an attack override; Aim (core, client, data, visual data)

- **An attack override** (core, data, client, generic; decision 8, the user's idea): an ability type of its own,
  `AttackOverride`, standing in for **one** attack type of its actor (an entity overriding both of its attacks has
  two; a content check refuses two for one type), in place of `Target.OverridesAttacks`. It **derives from `Target`**,
  in the data and the core: the rest is a targeted ability's, and the type enforces what an override must be (the
  user, over a property of `Target`).
  - **Data:** `Data.AttackOverride : Data.Target`: the attack type it replaces, its target area, its effects,
    `FallbackToAttack`, research, cooldown and cost. Its target area is the data's, as any targeted ability's
    (decision 8: the Engineer's option, design 4): Heat Up and Aim take `AttackReach(Ranged)`, the reach of the attack
    they replace. **Enforced by the type** (its constructor takes none of it): the action phase (attacks are the
    action phase's), a button (`HasButton`), no loop, no leash area of its own. `OverridesAttacks` and
    `FallbackToAttack` leave `Data.Target`.
  - **Its button** is there for the player to read about it (nothing else says what the attack does now) and works as
    a passive's (the user): selecting it opens its description, never an aim. The client gives it a view of its own
    (`AttackOverrideNode`, from `TargetNode`) whose button does what `PassiveNode`'s does.
  - **Using it** is attacking: the player attacks as with any unit (the attack overlay, here the override's area; the
    cursor; the client already takes melee where both attacks reach a tile), and an attack of the replaced type
    activates the override on a target in its area instead: an entity or, when its effects aim at a tile
    (`Target.TargetsTiles`), a tile, which the attack command then takes. The core's command (`LocalPlayer`) decides
    which, so every peer agrees. `LegalAttacks` (so `MustExecuteAttack`) lists the targets in its area.
  - **Checked and executed as a targeted ability** (the core `AttackOverride : Target`): research, cooldown, cost, its
    effects' validators, one of them finding the target (`EffectsFindTargets`), its area (the content's: the ranged
    attack's reach with all its modifications: the high ground, a tower, Leadership); executed as its action ends. Its
    own part is the action: the replaced attack's, there as that attack is (not while attacks are disabled or out of
    ammunition) and spent as that attack (`ActionEconomy.Attacked`), not the ability action. Not an attack for what
    reacts to attacks (on-hit passives, being-attacked triggers), as every ability (decision 8). With
    `FallbackToAttack`, the plain attack where it can't be used (e.g. a target the attack reaches outside its area).
  - **Data conversion:** Heat Up and Aim become attack overrides of the ranged attack (their effects; their target
    areas, circles of the attack's maximum distance, become `AttackReach(Ranged)`).
  - **Saves:** its focus is a target's (`TargetFocus`) and its execution the targeted abilities' event, its ability
    naming the attack type it replaces, so no event should change shape; if one does, `Save.CurrentGameVersion` bumps,
    with its tag.
  - **Bots:** a new ability type: the bots' attacks go through it (`LegalAttacks`), the tile-aimed attack is a command
    with its case, weight and contract; what activates any `Target` (the bots' `Use`, the panel) leaves attack
    overrides to the attacks.
  - **Diagram:** the abilities diagram gets the type (rule 7).
- **A condition on an attack's distance** (core, data, generic; decision 9): a condition of its own (proposed
  `AttackDistanceCondition`: an attack type and whose attack, e.g. `Location.Origin`) passes while its targets are
  within that attack's distance (`Exists`) or out of it (`DoesNotExist`), measured as that attack's reach is.
- **Behaviours kept apart by their owner** (core, generic: `OwnerAllowed`, `HasSameInstanceForAllOwners`,
  `ApplyBehaviour.BehaviourOwner`): one instance per owner on an entity, each with its own stacking and duration; a
  condition naming an owner finds that owner's instance; `RemoveBehaviour.BehaviourOwner` implemented (its content check
  lifted).
- **Aim** (data, decision 9): the aim buff's triggers are `GameEventApplied` with the attack distance condition (out
  of the origin's ranged Attack Distance) and the Ballista's destruction: looked at once every applied event is over,
  because the two come apart in more ways than the target's own move (pushed, teleported, carried; the Ballista's
  distance shrinking: its tower destroyed, a Leadership bonus ending, the Ballista pushed), at the cost of one distance
  check per aim after each event.
- **How it goes:** a functional Ballista's ranged attack is Aim: on a new target its action only aims (a dotted line
  from the Ballista to the target, seen by both players while they see either end), each later action on that target
  hits it (9, +6 against giants; on a Watchtower 1 more, and from a tile farther), until the target is out of its Attack
  Distance or the Ballista dies; two Ballistas aim at one unit each on its own.
- **Visuals:** the dotted line, a behaviour's visual drawing a line from the behaviour's owner to its entity (decision
  12).

### 8. The Cannon: Heat Up (core, client, data, visual data)

- **An entity giving its chain's player vision** (core, generic: `ProvidesVisionToOriginPlayer`): while it has the
  flag, an entity's vision counts for its chain origin's player too; a doodad gets its stats from its source when
  `StatsCopiedFromSource` (then its buff sets its vision to 1).
- **Data** (decisions 2, 10): the Cannon's wait becomes a buff disabling its abilities, attacks and moves until the end
  of its next action; the zone's search takes structures too; its conditional effects remove the Cannon's wait (the
  slip).
- **How it goes:** a functional Cannon's ranged attack is Heat Up, aimed at a tile (the attack override's tile-aimed
  attack): a tile in its Attack Distance (10, more with a bonus); the tile and its neighbours are seen by the Cannon's
  player until the blast, and enemies see the zone where they see its tile; the Cannon's next action is spent heating
  up (nothing else possible), and at its end everything on the tile (units and structures of any player, on both
  levels) takes the Cannon's ranged damage (20, +20 against structures) less its armour; the Cannon silenced or
  destroyed meanwhile, no blast, and the zone goes.
- **Visuals:** the zone's look (decision 12).

### 9. The Radar (core, data, visual data)

- **Seen only by allies, or only in the fog** (core, generic: `OnlyVisibleToAllies`, `OnlyVisibleInFogOfWar`): an
  entity with such a flag is seen only by its player and their allies, or only where its tiles are in the fog for the
  one looking (drawn above the fog there).
- **Data** (decisions 2, 11): Radio Location's periodic search a `Search` (the enemy units within 15, both levels) at
  each planning phase's start (`AppliedOnPlanningPhaseStart`, as Health Kit's), putting a red dot on each, the earlier
  dots gone; the dots last until the next refresh (through the action phase); its description says they are updated at
  the start of each planning phase (proposed: "Enemy units in 15 Distance are shown as red dots in the fog of war,
  updated at the start of each planning phase.").
- **How it goes:** Resonating Sweep: a tile within 15 and its neighbours seen by the Radar's player until the next
  planning phase (the sweep's doodad gives vision, design 8). Radio Location (with its research): at each planning
  phase's start a red dot on every enemy unit within 15, seen by the Radar's player and allies only where it is in the
  fog, where that unit stood then, through both phases until the next update.
- **Visuals:** the sweep's and the dots' looks.

### What still works when only the data changes (rule 6)

- an entity's level for any size and footprint, under any number of high grounds (each going on its own);
- an entity condition for any blueprint, amount and target (tiles of either level, entities);
- an area that is any attack's reach, taken by any build or targeted ability whose data says so, for any owner with
  that attack, with the attack's modifications;
- a counter of any maximum, trigger, multiples, self-removal and duration, modified by any effect, running any effects;
- a duration modification of any behaviour by any amount, its duration counted in phases or in actions;
- any entity leaving the game through a destroy that ignores death;
- an attack override of any attack type (one per type on an entity), its effects aimed at entities or tiles, with or
  without a fallback, its area any a targeted ability can have (the content's: the replaced attack's reach, with all
  its modifications); an attack distance condition for any attack type and attacker;
- behaviours kept apart by owner, for any behaviour and owner;
- vision given to its chain's player by any entity with the flag, of any size and vision; the visibility flags for any
  entity;
- the lock for any closing path, owner and structure size (the Outpost's too).

Shortcuts: none planned. A counter's separate durations and changes of its maximum are refused by content checks until
content needs them (registered as known gaps in gameplay-systems.md).

### Considered and not chosen

- **The attack override as a property of `Target`** (the data's `OverridesAttacks`, narrowed to one attack type, its
  area the data's): smaller (no new data type, core class or view), but only content checks would keep an override in
  the action phase, with its button, without a loop or a leash area; the type enforces them (the user). As the data
  has it, a list, its one list of effects would also serve every listed attack type.
- **An attack override whose area is always its attack's reach** (set by its type): the user chose the area as data,
  as for the Engineer's abilities, so an override may reach otherwise than the attack it replaces.
- **An attack override listing several attack types, each with its effects:** one type per override (the user), an
  entity overriding both of its attacks having two; no content overrides both.
- **An attack override apart from `Target`** (its own request, focus and execution): the targeted ability's
  validation, focus and execution written again, and a new focus type in the saves.
- **The attack reach as a flag beside an ability's shape** (e.g. `UsesAttackReach` on a build or a targeted ability):
  two fields that must agree (the shape's radius and the attack's distance), a distance bonus clipped by the shape; as
  the shape itself, the reach has one source and every other area stays as it is.
- **An entity on high ground when at least half its tiles are** (its primary tile breaking a tie; proposed): the user
  chose any one tile, its height the highest.
- **A movement block for the Gate's Entrance:** enemies blocked from the passage on both levels; the lock already does
  the Gate's job, and the block would need team-only filters in the pathfinding (it builds graphs per team) for a second
  rule over the same tiles.
- **The lock judged on the path alone, or a data field choosing its area:** the user's rule takes the owner's whole
  footprint for any closing path, so the data's summary says it; the core knows the units on every tile of it.
- **The aim lost only after the target's own move** (the data's `EntityFinishedMoving`): pushes, teleports, carrying
  and a shrinking Ballista distance would keep it.
- **The aim's distance as the data's 9 tiles:** a Ballista on a Watchtower reaches 10, and the description says "Attack
  Distance".
- **The Engineer's areas as circles of radius 1:** positions without levels, so it would build onto a tower's top from
  the ground below (the user: it walks up first).
- **The Cannon acting in its heating action** (the data as written): "instead of the next Cannon's action" says it
  doesn't.
- **Operators kept as units inside their machine:** the data has no way out, and a machine's death would have to place
  them.
- **A starting layout placing entities next to each other** (a Watchtower with stairs, for the bots' Ballistas): a
  feature of its own, not needed while scenarios and the smoke save cover the Ballista.

## Decisions (agreed with the user, 2026-12-26; 8, 13 and 16 on 2026-12-27)

1. **The Vessel:** only its Machine in this plan (step 4); its Absorbent Field and Fortify later.
2. **Data slips fixed to their descriptions:** Battlement +1 Distance (not +1 Range Damage); the Ballista and the Radar
   operated by 1 (their counters trigger at 3); Repair +2 Health (not +1) and ended by the Engineer's death too (as
   the Slave's); Heat Up's interruption removing the Cannon's wait (not a machine buff on the zone); Radio Location's
   periodic search a `Search` (its TODO).
3. **The Gate's lock:** opened while only enemies stand on the Gate, staying open for everyone until only its side
   stands on it; a mix changes nothing; the owner's whole footprint counts, as the data's `ClosingEnabled` summary will
   say (design 3). The Entrance's movement block dropped.
4. **Vantage Point** for every unit on top: a melee unit, without a ranged attack, gets the vision only.
5. **Dragging walls:** not in this plan (shift-clicking is good enough for now).
6. **An operating Engineer** leaves the game without dying: `Destroy.IgnoreOnDeath` (the user's name).
7. **Repair** as a stat change, as the Slave's: a crippled machine is repaired, nothing in the event log.
8. **Attacks replaced by an ability** (the user's idea): an ability type of its own, `AttackOverride`, replacing one
   attack type with its effects (an entity overriding both of its attacks has two). Derived from `Target`, in the data
   and the core, and a type rather than a property of `Target` because the type enforces what an override must be:
   the action phase, a button, no loop, no leash area (the user). Its button is there for the player to read about
   it, working as a passive's: never activated (the user). Its target area is the data's, the same option as the
   Engineer's reach (decision 13): Heat Up and Aim take the ranged attack's reach, `AttackReach(Ranged)` (the user). A
   use isn't an attack for what reacts to attacks, as any ability (as proposed). Design 7.
9. **The aim** kept while the target is in the Ballista's Attack Distance (its ranged attack's, with its
   modifications), looked at after every event.
10. **Heat Up:** the Cannon's next action spent heating up; the blast hitting structures too; the zone seen by enemies
    only where they see its tile.
11. **The Radar's dots:** shown in both phases, updated only at each planning phase's start, its description saying
    so.
12. **Visuals:** icons from the concept art's icon sheets and `assets/icons/`, shown before committing, all of them in
    one step before the clean-up, once the concept art folder is at hand (the user, 2026-12-27: step 11); the dotted line
    (seen by both players while they see the Ballista or its target), the danger zone, the sweep and the red dots drawn
    as each step proposes; the Gate's look by its lock, if possible.
13. **The Engineer's reach and starting entities:** Assemble Machine, Operate and Repair work on the tiles its melee
    attack reaches (the user), so it walks up next to a tower to build, operate or repair a Ballista on it. Generic and
    data-driven (the user): the reach is an option of an ability's area in the data (`AttackReach(Melee)`, design 4),
    taken by these three only; the Battery Core's builds and the other targeted abilities keep their shapes. A Gate
    (step 3), three Engineers and a Watchtower (step 4) and a Vessel (step 5) join the UEE's starting entities; a
    starting layout is not proposed (design 4, "Bots").
14. **Order:** after both clean-ups.
15. **Names and messages:** proposed in each step's PR (refusals, boxes, the Gate's and Radio Location's
    descriptions), the user's to change.
16. **A larger entity's level** (the user): an entity is on high ground when at least one tile of its footprint is
    high ground, and its height is always the highest tile's in its footprint; so it drops, with fall damage, only when
    its last high-ground tile goes. Two high-ground tiles in its footprint and one destroyed: it doesn't drop or take
    fall damage (a test). Settled in this plan for every size above 1 (the 2×2 Cannon and Vessel meet it on stairs and
    gates), as step 2; where it stands in the pathfinding (its point's level) stays as it is (design 2).

## Steps (one PR each)

1. **Walls, stairs and towers** (data, visual data, smoke save). Design 1; decisions 2, 4, 12.
   - Scenarios (F): a unit climbs stairs onto a wall (both rotations) and walks along walls, seeing and shooting a tile
     farther; on a Watchtower a ranged unit sees 2 farther and shoots a tile farther for 1 more, a melee unit sees 2
     farther; on a Bastion +1 ranged armour, vision and distance; each taken back on leaving; one high ground buff
     between a wall and a Gate; a destroyed wall or tower drops its units with fall damage; a continued save.
   - Gameplay test blueprint: the rampart (1×1 high ground without a path of its own), the steps (a 2×1 path up, not
     closing), the lookout (1×1 high ground whose collision search gives its own buff: vision, ranged distance and
     damage), the keep (2×2, its own buff: ranged armour, vision, distance).
   - Smoke save `fortifications.save`; looked at in the game.
   - **Done** (2026-12-27): the data as designed; the blueprint's rampart, steps, belfry and keep, raised by a yard
     (anywhere on the low ground, without an action, like the Battery Core); scenarios F32 to F35; smoke save
     `fortifications.save` (the UEE as player 0). Found and fixed: a larger unit with its point on a step didn't keep
     others off the low ground of its other tiles in the pathfinding (the bots' two units on one tile, with the 2×2
     Mummy and Big Bad Bull on stairs; `FootprintTests`); a unit on high ground could be drawn under the structure it
     stands on (it took that structure's z-index before the structure got its new one); the bots' damage preview
     contract counted a heal (One for All, accepted for the first time) as damage. Icons: the Wall's High Ground and
     the Stairs' Ascendable take the Citadel's; Vantage Point, Battlement and their buffs wait for step 11. Steps lead
     up only from
     their top step (the path's first area), so a Stairs is turned to face the high ground.
2. **A larger entity's level** (pathfinding where its point is concerned, core, client). Design 2; decision 16.
   - Pathfinding tests: a 2×2 left with part of its footprint where a high ground went (on three walls and the hole of
     the fourth, its point in the hole or on a wall; half on a step) moves on from there.
   - Core tests: on high ground by any one tile of its footprint (a 2×2 and a 3×3 partly on a step, from the low
     ground and from the high ground), the validators, vision and the tiles below it by that; **two high-ground tiles of
     different providers in its footprint, one provider destroyed: no drop, no fall damage, still on high ground; the
     other destroyed too: it falls, with fall damage once** (the user's test); its point's level after either.
   - Scenarios (F): a 2×2 on the ends of two stairs side by side, one stairs destroyed: it stays up, unhurt, with its
     high ground buff; the other destroyed: it falls; a 2×2 partly on a step gets the high ground buff and is drawn at
     the step's height; a continued save.
   - Docs: architecture.md's open question settled (the rule, the point's level apart from it).
   - Looked at in the game (the drawn height on a step and after a partial fall).
   - **Done** (2026-12-27): the point's level is `Entity.IsPointOnHighGround` (the old `IsOnHighGround`, renamed);
     `Entity.IsOnHighGround` is the rule, set by `TileGrid` from the tiles an entity takes (vision, the validators, the
     tiles below a ranged attacker, the fall; a `BotChecks` invariant keeps it equal to its tiles); `UnitNode` draws a
     unit at its footprint's highest tile, also when it stays up after a partial fall. The pathfinding needed no change
     (`FootprintTests`: a unit left partly over a hole moves on; one whose next step can only cover the hole again stays
     until it leaves another way). Core tests `EntityLevelTests`; scenarios F36 (a 2×2 on four ramparts, two smitten:
     up, unhurt, buff kept, a continued save; the last two: falls once) and F37 (a 2×2 with a corner on a step: on high
     ground, falls with it), F38 (a 2×2 on four ramparts, the corner beside the steps smitten: no step fits, it is
     stuck; as the Mummy on four walls was in the real content). A 2×2 can't straddle both steps of a 1-wide Stairs from the side (their levels differ);
     two Stairs side by side take it up. Looked at with the real content: the Mummy at the step's height (6) with a
     corner on a Stairs, and at the walls' height (16) on three walls after the fourth was destroyed. Found and fixed
     (the bots): an ability execution (a passive firing after the loss) or an attack arriving after the game was over
     still changed the game; peers now ignore them, acknowledging the execution all the same (`Defeat`).
3. **The Gate's lock** (data, pathfinding, core, visual data, smoke save). Design 3; decisions 3, 12, 13.
   - Pathfinding tests (`GateTests`): locked to enemies from the low ground; opened for every team; locked again; its
     side always; a larger mover.
   - Core tests: the lock's state from who stands on the footprint (enemies alone, its side alone, a mix, nobody, what
     stands for a unit), the same in a dry run (nothing changes) and after a continued save.
   - Scenarios (F): own and allied units pass through and go up while enemies can't; an enemy coming down from the walls
     onto the Gate opens it, its allies passing after it has left; an own unit alone on it locks it again; a mix changes
     nothing; the Outpost alike; a continued save.
   - Gameplay test blueprint: the gatehouse's lock (the existing closing high ground).
   - Docs: the `ClosingEnabled` and `Ascendable` summaries, architecture.md's "Movement and occupation" (the lock).
   - The Gate's look by its lock; a Gate among the UEE's starting entities; smoke save `gate.save`; looked at
     in the game.
   - **Done** (2026-12-27): the lock is `Ascendable.Opened`, set by the core rule `Locks` after every applied event
     (by who stands on the owner's tiles at the high level; an occupying doodad counts as the unit it stands for); a
     change raises the owner's `PassRuleChanged`, so the map builds its connections again (the pathfinding needed no
     change: `GateTests`); the snapshot holds it. `Data.Ascendable.ClosingEnabled`'s summary says the rule; the
     Gate's Ascendable and Entrance descriptions say it to players (proposed); the Entrance's movement block left the
     data, and a content check refuses a behaviour of a type that isn't implemented (power's `MaskProvider` and
     `Counter` named as used ahead of their implementation). Visual data: `BehaviourVisual.EntityLookWhileOpen`; the
     Gate is drawn locked (frame 8) or open (frame 0), the frames between not played (a sprite's frames loop). The
     blueprint's gatehouse (1×3, a locked path in the middle) for scenario F39; the Tower stands for the Outpost (core
     `LockTests` on an outpost-like structure). A Gate among the UEE's starting entities (it starts on its start area's
     map edge, so its path faces the edge on one side). Found and fixed: a passive executing an effect the content no
     longer has (an older save's Entrance) crashed the replay; it is skipped, as an unknown ability is.
4. **The Engineer; Assemble Machine** (core, client, data, visual data, smoke save). Design 4; decisions 12, 13.
   - Core tests: `EntityCondition` (a tile's occupants, a high ground's provider, amounts, `DoesNotExist`, entities);
     the attack reach area (melee by level and path, ranged by distance, modifications) as a build's placement area and
     as a targeted ability's target area; its content checks (a search's shape, a leash area, a mask's shape, an owner
     without that attack).
   - Scenarios (E): a Cannon built over turns by an Engineer helped by two more (a fourth refused), each sitting out the
     action phases; a Radar by one; a Ballista only onto a Watchtower or a Bastion, by an Engineer standing up next to
     it (refused from the ground below, refused on the ground), standing there with the tower's bonus, falling with it;
     a continued save.
   - Gameplay test blueprint: the mechanic (assembles machines on what its melee reaches, helped up to each machine's
     limit), the turret (built only onto a tower).
   - Bots: the report read with the Engineers in play (what it exposes is a real bug).
   - Smoke save `assemble-machine.save`; looked at in the game (the Ballista on the Watchtower, its placement).
   - **Done** (2026-12-29): `Data.AttackReach` (a shape option; core `Ability.ReachedTiles` from the actor's attack target
     tiles, abilities given the map through `AbilityServices.Map`; `Build`/`Target.GetTargetTiles`, the area checked
     tile by tile, `AbilityValidator.TargetWithinTiles`; the client draws those tiles at their levels); `EntityCondition`
     (`TileGrid.EntitiesOn`, through placement validation); `ContentChecks.AttackReachProblems` (run on the real and
     the test content); a content check refusing behaviours of types not implemented already names `Counter`. Found and
     fixed: a unit placed onto high ground (a candidate, then confirmed on every peer) was put on the low tile under it;
     it now stands on the highest tile at its position, where its placement is judged (`Placement`). Data: Assemble
     Machine on the Engineer (`AttackReach(Melee)`, decided), the machines' Assembling, three Engineers and a
     Watchtower among the UEE's starting entities. Blueprint: the mechanic, the rig (up to 3), the turret (onto a
     belfry or a keep); scenarios E12, E13; the fortification steps moved to `Fortifications` for both sections.
     Looked at with the real content: a Ballista assembled onto the starting Watchtower by an Engineer on a Wall
     beside it (drawn at the tower's height, above it, with Vantage Point's buff), a Radar and a Cannon on the
     ground. The starting Watchtower lands in a corner of its start area among the other starting entities. The bots
     with Engineers in play: a build may stop because its ability is disabled (the builder seized by a Parasite) or
     because its builder no longer reaches what it builds (enemies or a structure cutting a melee diagonal): the
     contract now accepts both. Found and fixed: two plays of a seed could part (the bot games' determinism check),
     as a tie of creation tokens between a placed entity and one an effect created is broken by instance id and a
     placed entity's id was a fresh GUID; the runner's peers now draw these ids from a seeded source
     (`Game.NewEntityId`; the game keeps fresh ones). Registered: an assembled Radar gets actions it can't use (no
     move, no attack, no ability yet); step 9 removes the known issue once its abilities are in.
5. **Machines and Operate** (core, data, smoke save). Design 5; decisions 1, 2, 6, 13.
   - Core tests: `Counter` (trigger, multiples, maximum, self-removal, duration), `ModifyCounter` (add, subtract, set,
     limits), a destroy ignoring death (no on-death behaviours, no kill, its log entry), the content checks.
   - Scenarios (I, L): a built machine sits out the action phases until its operators came, then acts from the next one,
     each operator gone from the game and logged as leaving; a fully operated machine and one being assembled refused,
     the Engineer keeping its action; a Ballista on its tower operated from up next to it, refused from the ground
     below; the Vessel operated by three; the box's count on every peer; a continued save.
   - Gameplay test blueprint: the machine (fully disabled until its number of operators), the mechanic operates.
   - Bots: a weight aiming targeted abilities at entities in their area (as `TargetTileInReach` for tiles) if the report
     shows Operate never accepted; `BotChecks`: a counter's count within 0 and its maximum.
   - Docs: gameplay-systems.md's tables (`Counter`, `ModifyCounter`) and known gaps.
   - Smoke save `operate.save`; looked at in the game (the count, the machine waking).
   - **Done** (2026-12-29): core `Counter`, `ModifyCounter`, `Departure` (`Entity.Depart`, `Destroy.IgnoreOnDeath`; the
     chain knows its ability, `EffectChain.Ability`, for the log's "left the game (Operate)");
     `ContentChecks.CounterProblems`; `CounterNode`. Data: Operate on the Engineer (`AttackReach(Melee)`), the machines'
     Machine passives, a Vessel among the UEE's starting entities; Operate's validators: the machine is completed, and
     it still has one of the machines' disabling buffs. Blueprint: the mechanic mans the rig (2) and the turret (1);
     scenarios I27 (two), L10. As Operate takes the ability action, an Engineer walks up in one action and operates in
     the next. Decided (the user, 2026-12-29): only own and allied machines can be operated, as Repair's filters do.
6. **Repair** (core, data, smoke save). Design 6; decisions 2, 7, 13.
   - Core tests: `DurationModification` (a wait shortened, ending at once at nothing left, counted in actions, lasting
     until death unchanged).
   - Scenarios (H, I): a structure and a machine gain 2 at the next planning phase's start, 4 with two Engineers, not
     over their maximum; the Engineers sit out the action phase; silenced or killed meanwhile, nothing; a mounting
     Horrior mounts a turn sooner; a full-health or enemy target refused with the reason; a tower repaired from the
     ground next to it, a Ballista on it only from up next to it; a continued save.
   - Gameplay test blueprint: the mechanic repairs (and shortens a waiting transformation).
   - Docs: the known gap of duration modifications gone.
   - Smoke save `repair.save`.
   - **Done** (2026-12-29): `EndsAt.Modify`, applied by `ModificationApplier` (always for good);
     `ContentChecks.DurationModificationProblems`. Data as designed. Found and fixed: an ability with an effect per kind
     of target was refused by the validators of the effects that found nothing (`EffectsValidatorsPass`), so Repair
     could never be aimed. Blueprint: the mechanic's Fix; scenarios H36 (five). Repair doesn't loop (the Slave's does).
7. **The Ballista: an attack override; Aim** (core, client, data, visual data, smoke save). Design 7; decisions 8, 9,
   12.
   - Core tests: the attack override (its area the data's: an attack's reach with modifications, another shape; the
     replaced attack's action, spent as that attack and missing while attacks are disabled or out of ammunition; the
     fallback, also outside its area; `LegalAttacks`; the content check refusing two for one attack type), the attack
     distance condition, behaviours kept apart by owner (instances, conditions, removal).
   - Scenarios (H, G): with test content, a unit with two attack overrides, its melee and ranged attacks running
     different effects, each within its area (one the ranged attack's reach with a bonus, one a circle), its cooldown,
     a fallback, `MustExecuteAttack`; a melee override used after a move as a melee attack can be; the Ballista's first
     action on a target
     aims, the next ones hit, another target aims again; the aim lost by a move, a push or a teleport out of reach, by
     the tower's destruction and by the Ballista's death; two Ballistas on one unit; from a Watchtower 10 tiles; a
     continued save.
   - Gameplay test blueprint: the turret's aim (an attack override).
   - Bots: the new ability type through the attacks, its contract; `BotChecks`: no two instances of one owner on an
     entity.
   - Docs: gameplay-systems.md (the type in Abilities, owners in Behaviours, the condition in Logic, known gaps),
     data-pipeline.md (the line), the abilities diagram.
   - Smoke save `aim.save`; looked at in the game (the override's button opening its description without an
     aim, the attack overlay and cursor, the dotted line).
   - **Done** (2026-12-29): data and core `AttackOverride` (derived from `Target`), its attacks through `Combat`, its
     view `AttackOverrideNode`; `AttackDistanceCondition`; `Behaviour.BelongsTo`;
     `ContentChecks.AttackOverrideProblems`; the line `LinkLine`, `TetherNode`'s before, Aim's in front of every
     entity (the user). No event changed shape. Its effects are each judged on their own (a `Target`'s stay all or
     nothing), or Aim's damage would refuse the first aim. The aim lasts as the data had it, until the end of the next
     action phase, so a Ballista that doesn't shoot its target for a turn aims again. Blueprint: the duellist (a melee
     and a ranged override), the arbalest and the turret (the aim); scenarios H37 (eight). The tile-aimed attack
     command is left to step 8. Found on the way, on `main` too: bot games on the test blueprint with its leader and
     brute part (their peers' initiative orders), which the bot games on the real content don't: fixed in a PR of its
     own.
8. **The Cannon: Heat Up** (core, client, data, visual data, smoke save). Design 8; decisions 2, 10, 12. *Done.*
   - Core tests: vision given to the chain's player (a doodad, a unit; ended with the flag), stats copied from the
     source; the tile-aimed attack.
   - Scenarios (H, F): the Cannon heats a tile 10 away, its player sees around it, its next action spent, then the
     units and structures on the tile (both levels) hurt; silenced or destroyed meanwhile, nothing; a led Cannon a tile
     farther; a continued save.
   - Gameplay test blueprint: the bombard (its ranged attack marks a tile and blasts it at the end of its next action).
   - Bots: the tile-aimed attack's case, weight and contract.
   - The zone's look; smoke save `heat-up.save`; looked at in the game.
   - As built, unlike the design: the Cannon's wait keeps it from attacking and moving but doesn't disable its
     abilities, which would interrupt it and call off its own blast; its action can hold nothing, so it ends by itself
     (`Actor.ActionHoldsNothing`, which also covers the assembled Radar until its abilities come). While the Cannon is
     selected an arrow goes to its zone (`EntityVisual.ArrowFromCreator`). The zone's size
     is its own, not copied (the Cannon's 2×2 would have blasted four tiles), and its vision 0, only its own tile
     (decided by the user, 2026-12-29; a copied stat has no minimum but 0). A tile in the fog may be marked, as any
     targeted ability aimed at a tile may be (decided; scenario H39). The zone and the wait last "until the end
     of this action", as they are applied after the marking action's end was counted. A blast called off destroys the
     zone without its final effects. Vision is seen anew when an action is resolved too, so the zone gives it at once
     (before, what an ability created gave none until another action ended). Scenarios H38; core tests of the vision
     given, the copied stats and the tile attack.
   - Bug found on the way and fixed: a save made by one player could replay another player's research (or any cost paid
     over turns) a step early, as paying for an arrived execution changed the recorded event (scenario D12; the bot
     games compare every player's save).
9. **The Radar** (core, data, visual data, smoke save). Design 9; decisions 2, 11, 12. *Done.*
   - Core tests: the visibility flags (allies only, fog only), on every peer.
   - Scenarios (F, D): the sweep's tiles seen until the next planning phase; dots on the enemy units within 15 in the
     fog only, for the Radar's player and allies, through both phases, updated at each planning phase's start; with
     research played, none before the research; a continued save.
   - Gameplay test blueprint: the sounder (sweeps a tile, dots the enemies in the fog).
   - Looks; smoke save `radar.save`; looked at in the game (the dots above the fog).
   - As built: the sweep's vision is 0, the 3×3 tiles it covers, as its description says (1 showed 5×5). A located
     unit gets one dot, in the middle of its footprint, also where that is between tiles (decided by the user,
     2026-12-29; `Doodad.OffsetToMiddleOfCreatedOn`). The dots go by their own duration (`StartOf.Next.Planning`), so
     the data's search for the old ones went. A Radar an Engineer starts operating locates the enemies at once, as any
     periodic search does when its passive is enabled. Vision is seen anew after a planning phase started. Doodads of
     different types never block each other (decided by the user, 2026-12-29): `AlliesCanStack` and `OnlyOneCanExist`
     are only about the same type, which their summaries now say, their values in the data unchanged; before, the
     Cannon couldn't mark a tile with goo, flames or a cargo on it, nor could flames and goo share one (scenario I28).
     Scenarios F40, F41, H38. Older bugs found and fixed: a passive enabled again had its periodic search asked for by
     every player's peer, so it ran once per player (a Hawk would heal twice as a silence ends); an entity still being
     built had its periodic searches run (a Radar being assembled located enemies). The sweep lasts through the next
     planning phase (decided by the user, 2026-12-29: ending as it starts, a Radar acting last swept for nothing), and
     nothing blocks it: each tile it covers sees itself.
10. **The hard-coded solutions review** (always before the clean-up, `/implementation-plan`; *Done.*): the whole change read
    against rule 6. Above all: no code naming this plan's content; the level, the areas (the attack reach only where an
    ability's data takes it), conditions, counters, duration modifications, the attack override, owner-kept behaviours
    and the lock for any data (the lists above); two numbers the descriptions tie with nothing checking them (a
    machine's helper limit and its operators).
   - **Fixed** (each with a test failing on the old code): a doodad created on a larger unit took the level of the unit's
     point for the tile in its centre, so on a unit standing on both levels it lay on the wrong one or wasn't created at
     all (`CreateEntity`, e.g. no red dot for a Gorger half on some stairs); a sprite doodad stood at the height of its
     first tile, not the highest it covers (`DoodadNode.UpdateElevation`; no content of that size yet).
   - **Data that must agree, now checked** (`ContentChecks`, `RealContentTests`): what an ability is turned into
     (`ModifyAbility`) follows the rules of attack overrides and attack reaches too; the owner or attacker an effect or a
     condition names is one of its chain (any other location silently names nobody); a doodad born with a buff changing
     stats or giving vision copies stats (without, the buff silently does nothing, as the sweep's once would have); a
     machine is assembled by as many as operate it, its descriptions say that number, and something counts them.
   - **Checked and kept:** no content id in the code (searched for); the level, the areas, the conditions, the counters,
     the duration modifications, the lock and what an action can hold go by types, flags and stats alone. An open
     closing path has one look for both sides (`BehaviourVisual.EntityLookWhileOpen`): a second one when a look needs it.
     Vision given by a buff goes to the player who started its chain, not to allies: no vision is shared among allies
     anywhere yet. A size modification of units and structures and the timing of action-phase abilities stay known gaps
     (gameplay-systems.md).
11. **Icons** (visual data; decision 12, the user: all of them here, once the concept art folder is at hand): every
    ability and behaviour of this plan still on `Icon.Placeholder` (the Gate's, Vantage Point's, Battlement's, the
    Engineer's, the machines' and their behaviours'), each cut from the concept art's icon sheets or taken from
    `assets/icons/`, the candidates shown to the user to pick before committing (visual-identity.md, "Icons");
    `RealVisualsTests`; looked at in the game (the panel's buttons, the behaviours' tints).
12. **The clean-up** (always last, `/implementation-plan`): what lasts moves into the permanent docs (with the findings
    for the Vessel's abilities as known gaps), the plan is deleted, the context files are trimmed.
