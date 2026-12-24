# Plan: the Mummy's and the Roach's abilities (`AbilityId.Mummy`, `AbilityId.Roach`): units an ability creates

Status: **decided (the user, 2026-12-24: decisions 2, 3, 5, 8 and 9 as the user set them, decision 4's planned
activations and the Mummy sitting out as the user ruled, the others as proposed); steps 1 to 5 in review, the
clean-up next. Built on the open PRs, taken as merged.**

## Goal

The Revelators' Mummy (2×2) gets Spawn Roach and Leap of Hunger, the Roach its Degrading Carapace and Corrosive Spit.
In the planning phase the Mummy picks a tile next to it, or within 4 tiles once its player has Humanflesh Rations, and
a Roach appears there right before the action phase, in which it acts. A Roach loses more health at the end of each of
its actions until it dies, and once its player has Adaptive Digestion it spits at range. It brings the first unit an
effect creates (`CreateEntity` of a unit), the first ability an effect replaces (`ModifyAbility`) and the first
planning-phase ability aimed at a tile, and plays for the first time a debuff that renews itself and grows. Built
generic: any unit created on any tile by any ability or passive, any ability turned into any other (the UEE's Power
Pole will swap passives), the decay and the spit from their data alone.

Done when, on every peer, in saves and replays, played by the bots, covered by runner scenarios:
- **Spawn Roach:** in the planning phase, the Mummy's player aims at one of the twelve tiles around it (corners
  included) where a Roach can stand; elsewhere the activation is refused and nothing is spent. It is the Mummy's action
  of the turn. When the planning phase ends, a Roach of that player appears there, complete with full health and its
  passives born, and acts in that turn's action phase by its initiative; if the tile was taken in the meantime, nothing
  appears and no cooldown starts. It is ready again after the next action phase.
- **Leap of Hunger:** once its player has Humanflesh Rations (a Mummy born earlier too), Spawn Roach reaches every tile
  within 4, on the same button, its cooldown as it stood; a spawn already planned happens as planned.
- **Degrading Carapace:** at the end of each of its actions the Roach loses 1 health more than at the previous one
  (1, 2, 3…), whatever its armour, so a Roach of 5 health acts three times and dies at the end of its third action.
- **Corrosive Spit:** once its player has Adaptive Digestion, the Roach aims at an enemy unit or structure within 4: 6
  ranged damage, 14 against a mechanical one, previewed while aiming; ready again after the second action phase.

## Where things stand

| Piece (data) | State |
|---|---|
| `Mummy` (size 2: 39 health, no armour, 4 movement, 16 initiative, 5 vision; Infected Syringe 3 melee; Light, Biological) | Promoted at the Citadel (29 Scraps, 5 Special Weapons, 1 Population, 1 Celestium); its two abilities are commented out. Drawn with `mummy indexed 1x1.png`, which stays (decision 9) |
| `SpawnRoach` (`Target`, `Circle(1, 0)`, cooldown until the end of the next action phase; `SpawnRoachCreateEntity`) | Aimed at a tile (its effect targets `Point`). In the action phase in the data; decision 2 moves it to the planning phase. Around a 2×2, `Circle(1, 0)` is the twelve tiles of the 4×4 square around it, corners included |
| `SpawnRoachCreateEntity` (`CreateEntity` of `UnitId.Roach` at `Point`) | Core `CreateEntity` creates doodads only: for a unit its validation says "Creating this is not implemented.", so every activation would be refused |
| `LeapOfHunger` (`Passive`, `hasButton`, research `HumanfleshRations`, on-birth `LeapOfHungerModifyAbility`) | Research-gated passives work: an owner born before the research gets its on-birth effects when its player gains it |
| `LeapOfHungerModifyAbility` (`ModifyAbility`: `SpawnRoach` into `SpawnRoachModified`, on `Inherited`: the passive's owner) | No core class: `EffectChain.CreateEffect` has no case, so the chain fails validation and the passive would silently do nothing |
| `SpawnRoachModified` (`Target`, `Circle(4, 0)`, the same effect and cooldown, shown as "Spawn Roach") | On no actor: only the modification puts it on the Mummy. In the action phase in the data, like `SpawnRoach` (decision 2 moves both) |
| `Roach` (size 1: 5 health, 0 melee and 2 ranged armour, 10 movement, 15 initiative, 5 vision; Corrosive Sting 6 melee, +4 against Mechanical; Armoured, Biological) | Produced nowhere and costs no population: only the Mummy makes it. Its two abilities are commented out; no game has had a Roach yet |
| `DegradingCarapace` (`Passive`, on-birth `DegradingCarapaceApplyBehaviour`: `DegradingCarapaceBuff` on itself) | Implemented types only, never played |
| `DegradingCarapaceBuff` (`Buff`, stacking, until the start of its owner's next action; final effects: a `DegradingCarapacePeriodicDamageBuff`, then itself again) and `DegradingCarapacePeriodicDamageBuff` (`Buff`, stacking, until the start of the next action; initial effect `DegradingCarapaceSelfDamage`, 1 `Pure` damage to its owner; final effect: itself again) | Each time they end, every periodic buff renews itself (1 damage each) and the carapace adds one more: 1, 2, 3… A buff's final effects run before it leaves its owner, so a renewed buff stacks with the ending one (`canStack`: a non-stacking one would have to end at once), and its duration, attached while the old one ends, counts from the next action. Pure damage ignores armour, not interceptions. Decision 5 moves both ends to the end of the owner's action |
| `CorrosiveSpit` (`Target`, action phase, `Circle(4, 0)`, research `AdaptiveDigestion`, cooldown until the end of the second action phase; `CorrosiveSpitDamage`: 6 `Ranged`, +8 against Mechanical, enemy units and structures) | Implemented types: the gameplay test blueprint's archer has the same (Strike: research-gated, ranged with a bonus, enemies only). Seen in the game with throwaway data (Unleash the Rage, step 3) |
| `HumanfleshRations`, `AdaptiveDigestion` (the Workshop's research: 15 Scraps, and 70 or 60 Celestium) | Work |
| Visuals | The four abilities, the modified spawn and both buffs are `Icon.Placeholder`, without previews. The Roach is drawn with `roach indexed 1x1.png` |

- The design document and the Trello board have nothing on the Mummy or the Roach (read 2026-12-23): the data's
  descriptions and the decisions below are the rule.
- **Creating entities today:** placements (candidates the server confirms, with creation tokens it hands out),
  starting entities, and doodads an effect creates (`EffectHost.CreateDoodad`: an id from the shared random while the
  effect executes, placed and complete at once, on every peer, without an event of its own, keeping the chain that
  created it, `Doodad.CreatedBy`). An entity the registry adds gets its view at once (`Entities.OnEntityAdded`, units
  too); the client positions a placed doodad in `IMapView.ShowOccupation` and a confirmed placement in
  `Entities.ShowPlaced`.
- **The action phase's order** is rolled once, when the phase starts (`Initiative`: dice per point of maximum
  initiative; ties keep the creation order, by creation token): an actor completed later isn't in it, by design
  (decision 2). Vision is seen anew when the action phase starts and after each action.
- **No planning-phase ability is aimed at a tile yet:** the content's and the blueprint's are aimed at entities (Hex,
  the repairs, One for All). A target ability always takes its user's action (`ActiveAbility.CasterConsumesAction`, no
  data option as builds have): in the planning phase it is a planned action, its user sits out the action phase, its
  focus executes when the planning phase ends (after the placements are confirmed) and stays until the action phase
  ends. `Target.ExecuteFocus` validates the effects again: when they no longer do, nothing runs and no cooldown starts.
- **Research completes at the planning phase's end:** its focus executes with the other planning-phase executions
  (`Research.ExecuteFocus` → `ResearchState.ResearchGained`), and what the research brings to an owner born before it
  (a passive's on-birth effects) is requested only then, so it executes after every execution its player requested
  when the planning phase ended.
- **The same types elsewhere** (UEE, commented out, not this plan's): `CreateEntity` of a unit or a structure on its
  creator, which a later effect destroys (the Horrior's Mount, the Surfer's Dismount, the Battery and Fusion Cores'
  upgrades), and `ModifyAbility` of passives (the Power Pole's Improved Power Grid). The designs keep them possible.
- Bot games play without research needs unless `LOWAGE_BOT_RESEARCH=1`: a Mummy is then born with Leap of Hunger, so
  only the modified spawn is played.

## Decisions (the user, 2026-12-24)

1. **Where a Roach may appear** (agreed): on the aimed tile, on its level (target abilities aim at the highest tile of
   a position), when a unit of its size and player could stand there (`CanStandOn`: no unit, no structure but its
   walkable area, no mountain or missing tile, no occupying doodad, no reservation), checked when the spawn is aimed
   and again when it executes. No path from the Mummy is needed (a leap, high ground included). A larger unit would
   have the aimed tile as its primary (top-left) tile, as a placement does. Refused when aimed: "There is something in
   the way already.", nothing spent.
2. **Spawn Roach in the planning phase** (the user): Spawn Roach and its modified version are planning-phase
   abilities, executed when the planning phase ends, right before the action phase: the Roach appears then and acts in
   that action phase by its initiative. An actor created during an action phase doesn't act in it, by design: the next
   action phase's roll takes it. Spawning is the Mummy's planned action: it sits out that action phase, by design (the
   user), as the user of any action-taking planning ability does. From rules already decided: a spawn cancelled before
   it executes is refunded, and a Mummy that dies before then (or at the start of its planned action) spawns nothing.
   Proposed: the aimed tile isn't held while the spawn waits, so a placement confirmed when the planning phase ends or
   an earlier spawn there makes it create nothing and start no cooldown, as any execution whose effects no longer
   validate.
3. **A created unit** (the user): complete at once (no build and no cost: full health), its creator's player's, its
   passives born (the Roach's decay starts), its action economy full; a doodad on its tile does to it what it does to a
   unit placed there. It keeps the effect chain that created it: passing it on is `CreateEntity`'s default, as for a
   doodad. A build differs on purpose: it doesn't pass its chain to what it builds, and it handles help, cost and
   progress.
4. **A modified ability takes the place of the one it modifies** (agreed): the same button slot; the time left on the
   old one's cooldown carries over (at most the new one's own cooldown: a modification neither resets nor starts one);
   what the old one did stays (a buff it applied, a Roach it created). The old one's planned activations still execute,
   as the old ability (the user: they were planned and the player expects them), so it is replaced once it has none
   left, at once when nothing is queued. A passive taking a passive's place is born at once when its owner already is
   (its on-birth effects, its periodic search), and the old one's periodic effects are taken back, as when it is
   disabled. On an actor without the ability, nothing happens. It stays modified (the data has no undo). For Leap of
   Hunger: Humanflesh Rations completes at a planning phase's end, and the modification is requested only then, after
   that phase end's spawn (see "Where things stand"). So a spawn planned in that phase executes as the plain Spawn
   Roach, and its executed focus keeps the Mummy out of the action phase until the phase ends: the farther spawn
   replaces it then. Found in step 3: an activation its player's peer hasn't sent yet can't wait for the replacement,
   since only that peer knows of it; it is cancelled and refunded (no content can modify an ability then).
5. **The decay at the end of the Roach's actions** (the user: one more action for its player, and easier to read):
   both buffs last until the end of their owner's action (`EndsAt.EndOf.This.Action`), so the damage comes at the end
   of each of its actions (1, 2, 3…) and a Roach of 5 health dies at the end of its third. Counted on its own actions
   only, pure damage (armour doesn't reduce it, an interception does: a population deficit doubles it). The
   descriptions follow (proposed): Degrading Carapace "At the end of each action loses 1 Health more than the previous
   action.", its buff "Increases periodic damage by 1 at the end of each action.", the periodic buff "This unit will
   continue to receive 1 damage at the end of each of its actions."
6. **The spit is an ability, as its data says** (agreed): it takes the Roach's ability action, which the action economy
   treats like a ranged attack: no other attack in that action, none after moving more than a tile, no move after it.
   It isn't an attack for what reacts to attacks (on-hit passives, being-attacked triggers), and like every ability it
   doesn't get the high ground's +1 ranged distance.
7. **The descriptions and numbers stay** (agreed), the decay's aside (decision 5): "an adjacent tile" covers the
   corners; the cooldowns as they are (Spawn Roach every other turn; the spit once in three turns, so about once per
   Roach).
8. **Only the Mummy among the Revelators' starting units** (the user), from step 4. A Roach only ever comes from a
   Mummy, so the bots play Roaches from step 4 on.
9. **Visuals** (the user): icons for the four abilities from the concept art's icon sheets, as for Unleash the Rage
   (visual-identity.md), shown before committing; the buffs and the modified spawn reuse them. Spawn Roach's preview:
   where the Roach would stand (`EntityArea` of the Roach), at the hovered tile, then at the aimed one until it
   executes. The Mummy keeps its sprite.

## Design

### 1. Core: creating a unit (`CreateEntity`)

- **Pathfinding:** nothing new (rule 8). Where a unit to be created can stand is the pathfinding's `CanStandOn` for its
  size and its player's team at the aimed point, climbing as `CreateEntity`'s initial behaviours make it climb (the
  connector its footprint is looked up in), as a placement asks (`GameMap.CanStandWhereItIs`); it is tested already.
- **Validation** (`CreateEntity.ValidateOwnRules`): a unit blueprint, a target tile, and a unit of its size could stand
  there for the initiator's player (decision 1), when aimed and again when executed; otherwise "There is something in
  the way already.". Structures stay "not implemented".
- **Execution** (`IEffectHost.CreateUnit`, beside `CreateDoodad`): the unit is created with an id from the shared
  random (while executing, as for doodads), its primary tile the aimed one on its level, then made a candidate and
  placed at once (`ForceCandidate`, `TryPlace`: it occupies its tiles, doodads act on it as on a placement), complete
  since it has no cost (`Actor.OnCompleted`: its passives are born).
- **Its chain** (decision 3): what `Doodad.CreatedBy` holds is kept by every entity `CreateEntity` makes, a unit too
  (on `Entity`). Its initial behaviours (`InitialEntityBehaviours`) are applied by that chain and continue it (a tether
  among them would have its creator as its source, as the cargo has Pyre), and what reads the chain an entity came
  from sees its creator as the source. Its abilities start chains of their own, as any actor's do, so its attacks, its
  spit and its decay are its own (a damage effect is dealt by its chain's source, and an ability's first effect has
  none before it), and its durations count its own actions (`ActionsCountedFor`: an actor's are its own).
- **Creation token:** initiative ties keep the creation order by `CreationToken`, which the server hands out at
  placements and an effect can't ask for. A created unit takes the next one after every placed entity's (every peer
  has the same), and the order breaks equal tokens by instance id, so a later placement's token equal to it is still
  ordered the same on every peer.
- At an entity (`Self`, `Entity`): its primary tile is the entity's, so it is created only where that entity doesn't
  keep it from standing, never on its creator (a unit replacing its creator is the UEE's case, later).
- No new game event and no save version bump: the execution event is the ability's, applied the same on every peer.
  `CreateEntity` doesn't act in a dry run (the damage preview).
- `IMapView`: a created unit is shown where it was placed (as `ShowOccupation` shows a doodad, or a `ShowCreated` of
  its own); the runner's view records it.

### 2. Core: a spawn in the planning phase (decision 2)

- Nothing new in the turn flow: the spawn executes with the planning phase's other executions, the Roach is complete
  before the action phase starts, and that phase's roll takes it (it works on nothing, and its action economy is
  restored with the phase).
- Spawn Roach is the first planning-phase ability aimed at a tile: its focus (`TargetFocus.TargetTile`) waits through
  the planning phase with its tile marked and previewed (data-pipeline.md, "Previews"), can be cancelled (refunded),
  and executes in the order the server relays the executions, after the placements were confirmed, its effects
  validated again then. All of it is generic but untried with a tile: step 2's scenarios play it.
- The Mummy's planned action starts right before the spawn executes and ends with the other planned actions, before
  the action phase (gameplay-systems.md, "Decided"): a Mummy that dies at that start doesn't spawn.

### 3. Core: modifying an ability (`ModifyAbility`)

- A core `ModifyAbility` (registered in `EffectChain.CreateEffect`), on its target actor (`Inherited` by default: the
  passive's owner), valid when the actor has `AbilityToModify`, replaces it with a new core ability of `ModifiedAbility`
  (`Actor.ReplaceAbility`, decision 4):
  - while the old one has foci (planned, or executed and waiting for the action phase's end, as a planned action's
    are), the replacement waits: they execute and finish as the old ability's, its owner still sitting out where
    planned. Once its queue is empty (`ActiveAbilityLifecycle.RemoveFocus`), or at once when it is, the old one is
    detached (a passive's periodic effects taken back). A looping focus goes on until it is cancelled or dropped;
  - the new one is created like the actor's others (`Ability.Create`), in the old one's place in `Actor.Abilities`,
    given the time left on the old cooldown as it stands after that moment's countdowns (a swap at a phase's end adds
    no phase), attached, and born if it is a passive and its owner is complete;
  - the actor's ability actions per phase are recomputed from its abilities, as `Actor.Initialize` does;
  - `Actor.AbilityReplaced(old, new)` tells the views.
- Executions find an ability by its id (`AbilityExecutionRequestedEvent.AbilityId`): the modified one's from then on.
  A save replays the research and the passive's execution, so the same replacement at the same event.
- Not in a dry run; no new event; no save version bump.

### 4. What follows from rules already decided (nothing to build; scenarios check it)

- **The decay**, with decision 5's data: applied at birth (before the Roach's first action), renewed at the end of
  each of its actions. Its end is the risk: the Roach dies at the end of its own action, while that action is ending,
  so the turn flow must end the action as usual and go on, and its buffs' final effects (renewing them) must apply
  nothing to the dead Roach, nor loop. Step 1's scenarios check it; a fix goes into the core (`TurnFlow`, `Buff`,
  `Behaviour`), for any content.
- **The spit** is the archer's Strike with other numbers: `Target` and `Damage` as they are, with the aimed ability's
  damage preview (`Target.PreviewDamage`) and its bot contract.
- **A Roach created on a doodad** is treated as a unit placed there (decision 3).

### 5. Bots and checks

- `RandomBot`: no new ability type or command (Spawn Roach and the spit are target abilities, which it aims at tiles in
  reach and at entities, in either phase; a tile a Roach can't stand on is refused and it tries another), no new
  weight.
- `CommandContracts`: "an executed ability that creates a doodad puts it on its tile" covers any entity: a created
  unit stands on its tile on every peer, its creator's player's, complete. Only executions whose effects ran are
  checked: a spawn whose tile was taken by then creates nothing and starts no cooldown. A replaced ability's foci are
  followed to their execution like any other's, the ability leaving only once they are done.
- `BotChecks`: the occupation checks (two units on a tile, a unit where it can't stand) cover created units.
- `BotStatistics`: units created by abilities and abilities modified, counted per game, so the report shows the bots
  use them.
- The Mummy among the starting units (decision 8) brings the first unit created mid-game and the first unit dying of
  itself (at the end of its action) to the bot games: the report may show what they set off elsewhere (vision, the
  AI's steps, the order): fixed, or registered as known issues.

### 6. Engine and visuals

- A created unit appears where it is placed, with its health bar, sorted and hovered like any unit: the client
  positions and registers a placed doodad in `ShowOccupation` and a confirmed placement in `ShowPlaced`, so a created
  unit needs the same.
- A planning-phase ability aimed at a tile: its tile marked, previewed and pointed at (`MapArrows`) until the planning
  phase ends.
- A modified ability's button changes in place: `Abilities` replaces the old view node with the new one at its index;
  the ability buttons and an ability being aimed follow.
- The Roach's stacked debuffs show in its panel with their counts.
- Each is looked at in the game (`/look-at-the-game`). Visual data: decision 9.

### What still works when only the data changes (rule 6)

Any unit of any size, created by any ability or passive in either phase (created during an action phase, it acts from
the next one), on any tile it could stand on, on either level, for its creator's player, keeping its creating chain,
with initial behaviours. Any ability turned into any other of any type (a target into a target, a passive into a
passive), research-gated or not, at birth or later, its cooldown carried over, the old one's planned activations
executed first. The decay and the spit with other numbers, durations (an action's start or end, phases), damage
types or units. No code names content or uses its numbers. Not implemented, with no content in this plan needing it:
creating a structure (its footprint, rotation, walkable areas), creating a unit on its creator's tiles to replace it
(the creator destroyed by a later effect of the same chain: the UEE's Mount and core upgrades),
`CreateEntity.BehaviourOwner`, undoing a modification.

Considered and not chosen:
- **A unit created during an action phase joining that phase's order** (rolled and inserted among the actors still to
  act): by design an actor created in an action phase doesn't act in it (the user); the spawn is a planning-phase
  ability instead.
- **Creating the Roach as a placement** (a candidate the server confirms with `EntityPlacedResponseEvent`): a round trip
  and events per creation, while the execution already runs on every peer in the same order; the effect creates it as
  it creates a doodad.
- **Giving the ability its new blueprint in place** (the same core object): the type may differ, and a core ability's
  state (listeners, tracking, foci) belongs to its blueprint; replacing it is one rule for every type.
- **A range buff instead of a modified ability** (widening the target area): the data names the modified ability, and
  the Power Pole's modifications aren't ranges.

## Steps (one PR each)

1. **The Roach's abilities: the decay at the end of its actions, and the spit** (data, gameplay test blueprint,
   scenarios). Design 4, decisions 5 to 7.
   - Data: both abilities on the Roach; the decay's buffs until the end of their owner's action and the three
     descriptions (decision 5); `data.json` regenerated. No Roach plays yet: only a Mummy creates one (step 4).
   - Gameplay test blueprint: a unit decaying at the end of its actions, by a passive applying two self-renewing
     stacking debuffs (numbers of its own, e.g. 7 health: 1, 2, 3, then dead at the end of its fourth action).
   - Scenarios (I, from I18): the decay at its own action ends (none at other actors' actions or at phase ends), its
     stacks; its death at the end of the action the decay reaches its health (that action ends as usual, the next
     actor acts, nothing is applied to it after, nothing loops); a save continued mid-decay
     (`ScenarioBuilder.Continuing`). The spit's mechanics are the archer's Strike's, covered by D6 (research), G4 (a
     bonus against its attribute), I6 (target filters) and H24 (the damage preview).
   - Looked at with throwaway data (a Roach among the starting units, not committed): the debuffs stacking in its
     panel, the spit's preview.

   *Verify:* pure .NET tests (the bot games have no Roach yet). In the game: with step 4.
   *Done:* the data (both abilities on the Roach, the decay's buffs until the end of their owner's action, the three
   descriptions); the blueprint's grub (7 health, its passive Wither applying Withering, which adds a Decaying and
   renews itself when it ends; each Decaying hurts 1 when it starts and renews itself when it ends); I18: the decay
   1, 2, 3 at its action ends and nothing between (its birth, other actors' actions, phase ends, its action's start),
   its stacks; its death at the end of its fourth action (its action ending as usual, nothing attached to it after,
   the game going on); a save continued mid-decay. They fail when the decay doesn't stack. No core change was needed.
   Looked at with throwaway data (a Roach among trimmed starting units, seed 1): in its third action the Roach has 2
   health and the panel shows the periodic debuff stacked twice; aiming Corrosive Spit at a Marksman 3 tiles away
   previews "-5" over it (6 less its ranged armour). Found: with the real starting units the Revelators are in a
   population deficit from the start, so their units take double damage and a Roach's decay goes 2, then 4: it dies at
   the end of its second action (decision 5's rule; it shows once the Mummy brings Roaches to the bot games, step 4).
2. **Creating a unit** (core, runner, bots, engine). Designs 1 and 2, the bots' contract and checks, the engine's part
   of design 6.
   - Gameplay test blueprint: the spawner (2×2), whose planning-phase target ability creates step 1's decaying unit on
     a tile around it (`Circle(1, 0)`), with a cooldown; an action-phase variant of it for the by-design rule.
   - Scenarios (H, from H26): aimed in the planning phase, its tile marked; the unit appears there when the planning
     phase ends, on every peer, complete with full health, its player's, its passive born; it acts in that action phase
     by its initiative while the spawner sits it out, and decays from its first action; on the tower's high ground;
     refused when aimed where it can't stand (a unit, a structure but not its walkable area, a mountain, an occupying
     doodad, a reservation), nothing spent; nothing created, and no cooldown, when its tile was taken by then (an
     enemy's placement confirmed at the planning phase's end, an earlier spawn there); cancelled before the end:
     refunded, the spawner acting in the action phase; the spawner dying at the start of its planned action: nothing
     created; onto a puddle and an ember (as a unit placed there); the cooldown; a unit created during an action phase
     (the action-phase variant) acting only from the next one; a save continued after a spawn (the same unit, the same
     id).
   - Core tests: a created unit keeps its creating chain (and counts its own actions); a 2×2 created unit on its
     primary tile (no content has one); the creation token and its ties.
   - Engine: a created unit and a waiting spawn's tile in the game (`/look-at-the-game`, with throwaway data: the Mummy
     with a planning-phase Spawn Roach among the starting units).

   *Verify:* pure .NET tests, the bot report (the creation contract runs from step 4, when the Mummy spawns), the smoke
   test.
   *Done:* `CreateEntity` creates units (`IEffectHost.CreateUnit`, `CanCreateUnitOn`; `GameMap.CanStandOn` for a unit
   not on the map yet; `Unit.CreateAt`); `Entity.CreatedBy` (moved from `Doodad`); `EntityRegistry.NextCreationToken`
   and initiative ties by instance id (`InitiativeOrder`); `IMapView.ShowCreated` (the client shows it as a confirmed
   placement). Blueprint: the spawner (2×2) with Hatch (planning, the grub around it, every other turn) and Hatch Now
   (action phase, the 2×2 brute). Scenarios H26: hatched when the planning phase ends, complete, its passive born,
   acting in that phase while the spawner sits out, decaying, the cooldown; refused at a structure, a mountain and a
   unit, nothing spent; nothing created and no cooldown when an enemy's placement took the tile first, or another hatch;
   a cancelled hatch refunded, the spawner acting; onto a puddle (muddied when the planned actions end, as a unit
   standing there); the brute created in an action phase on its primary tile, acting only from the next phase; onto the
   tower's high ground; a continued save (the same unit, id and token). Core tests: initiative ties by instance id
   whatever the order, the next creation token. `CommandContracts`: a created entity (doodad or unit) on its tile on
   every peer, unless its effects no longer validated right before they ran (counted apart); each game's row counts the
   entities created by abilities. Looked at with throwaway data (the Mummy among the starting units with a
   planning-phase Spawn Roach, seed 1): the Roach appears next to the Mummy when the planning phase ends, sorted with
   the others, and walks off in the action phase. Not played by a scenario: a spawner dying at the start of its planned
   action (the general rule's), an occupying doodad and a reservation on the tile (the pathfinding's standing rule,
   `PushTests` and `PathfindingPipelineTests`); the waiting tile's marking isn't in a save, so it wasn't looked at.
3. **Modifying an ability** (core, runner, bots, engine). Design 3, the engine's part of design 6.
   - Gameplay test blueprint: a research-gated passive of the spawner turning its spawn into a farther one (like Leap of
     Hunger), and one turning the leader's dread aura into a wider one (a passive into a passive, like the Power Pole).
   - Scenarios (H, next numbers): the farther spawn once researched, a spawner born before the research too; the time
     left on its cooldown carried over (ready when the plain one would have been); in the old one's place; the research
     completing at the end of the planning phase in which a spawn is planned: the spawn happens as planned (the plain
     one), the spawner sits out, and the farther spawn takes its place when the action phase ends; the aura: the old
     one's effects taken back, the new one's applied; an actor without the ability unchanged; a save continued after
     the modification.
   - Core tests: a modification applied while the old ability has a focus not executed yet (no content does it): the
     focus executes as the old ability, then the swap.
   - Engine: the button changing in place (looked at, with throwaway data).

   *Verify:* pure .NET tests, the bot report.
      *Done:* core `ModifyAbility` (`Actor.ReplaceAbility`, `Actor.AbilityReplaced`; `Ability.HoldsSharedFoci`,
   `JoinOwner`, `LeaveOwner`: an active ability's unsent activations cancelled, a passive's periodic effects taken back,
   a new passive born; `EndsAt.CarryOver`). The replacement waits while the old ability holds focuses every peer knows
   of (executions that arrived, a planned action's held until the action phase ends) and happens right after a phase or
   action end, after the countdowns, so the cooldown carried over loses no count. Found on the way: waiting on all of an
   ability's focuses made the peers diverge, since a planned activation its player hasn't sent exists only on that peer;
   so the wait is decided on shared focuses, and an unsent activation is cancelled and refunded (no content can modify
   an ability then: research completes after the planning phase's activations were sent). Blueprint: Fling (research
   Brood) turning the spawner's Hatch into Hatch Far (`Circle(3, 0)`), Awe turning the leader's Dread into a wider one.
   Scenarios H27: the research completing in the planning phase a hatch was planned in (it executes as the plain one;
   the farther one takes its place when the action phase ends, its cooldown carried over, ready when the plain one would
   be; a continued save keeps it); a modification before the activation was sent (at once on every peer, the activation
   refunded, through the core's call); the aura swapped at once, the wider one applied from the phase start, the old one
   no longer tracking. Checked to fail without the wait and without the carry-over. Core tests: an actor without the
   ability, a missing modified ability, a replacement at once and only once, the ability actions per phase recomputed.
   Engine: `Abilities` puts the new view in the old one's place, the entity panel shows the buttons anew; looked at with
   throwaway data (the Mummy with both abilities, research needs on, seed 1): its buttons went from Spawn Roach and Leap
   of Hunger to the modified spawn and Leap of Hunger in turn 10, nothing thrown. Bots: a focus dropped with its ability
   replaced has that reason; each game's row counts the abilities modified.
4. **The Mummy playable: Spawn Roach and Leap of Hunger** (data, visual data, smoke save). Decisions 2, 7 to 9.
   - Data: Spawn Roach and its modified version in the planning phase, both abilities on the Mummy, the Mummy among the
     Revelators' starting units; `data.json` regenerated.
   - Visual data: the icons and the spawn's preview; `visual.json` regenerated. Seen in the game.
   - Smoke save `mummy-and-roach.save`, scripted on the real content so that all five ability ids are in it: a Roach
     spawned next to the Mummy, acting and decaying; Adaptive Digestion researched and a Roach spitting; Humanflesh
     Rations researched and a Roach spawned 4 tiles away.
   - Bots: the Mummy and its Roaches in play (the creation contract, the decay's deaths, the spit's preview contract).
     Without research needs the Mummy is born with Leap of Hunger, so the plain spawn is played with
     `LOWAGE_BOT_RESEARCH=1` and in the scenarios.

   *Verify:* the bot report, the smoke test.
   *Verify in game:* the Revelators (a Mummy among the starting units) against a second client (UEE). In the planning
   phase, select the Mummy, then Spawn Roach: the twelve tiles around it light up and the hovered one shows the
   Roach's tile; a tile with a unit, a structure or a mountain is refused, nothing spent. Aim at a free one: it stays
   marked until the planning phase ends. End the turn: before the action phase a Roach appears there with 5 health; it
   acts in the action phase by its initiative, and the Mummy sits it out. Spawn Roach is ready again in the planning
   phase after next. The Roach loses 1 health at the end of its first action, 2 at the end of its second, and dies at
   the end of its third; its panel shows the debuffs stacking. Research Adaptive Digestion at the Workshop: a Roach's
   Corrosive Spit, aimed at a UEE unit within 4, previews 6 less its ranged armour (14 against a mechanical one) and
   does it; aimed at an own unit it does no damage; it is ready again after the second action phase. Aim a spawn at a
   tile the second client builds on in the same planning phase: when it ends, the structure stands, no Roach appears,
   and Spawn Roach is ready the next turn. Research Humanflesh Rations: a spawn planned in the planning phase it
   completes in still happens next to the Mummy, and from the end of that action phase the Mummy's Spawn Roach (the
   same button, its cooldown kept) reaches tiles within 4, high ground included. The second client sees the same; save
   and load: the same.
   *Done:* the data (Spawn Roach and its modified version in the planning phase, both abilities on the Mummy, the Mummy
   among the Revelators' starting units) and the spawn's preview (`EntityArea` of the Roach); the icons cut from the
   concept art (Spawn Roach: the trilobite, icons 2 row 9 column 8; Leap of Hunger: the arching arrow, icons 6 row 10
   column 4; Degrading Carapace: the shell, icons 2 row 7 column 7; Corrosive Spit: the cracked drop, icons 2 row 5
   column 2) were shown to the user and added (the buffs reuse the carapace's, the modified spawn the spawn's; seen on
   the Mummy's and the Roach's panels). `RealContentTests` takes created units. The bot games with the Mummy found three
   things, all fixed: a contract finding where the Mummy died at the start of its planned action (the spawn rightly
   never ran; the contract now skips executions whose effects never came to run), one where the Roach was created onto
   Pyre's flame and died there (decision 3; the contract records what appeared right after the execution, a created
   entity destroyed where it appeared being fine, and so no longer misses a Roach that moved off its tile later), and,
   in the smoke test, an engine crash when a Roach died of its own decay: the renewed debuff whose initial damage killed
   it was still announced as started, the view threw, and the action's end was cut short (a behaviour whose start
   destroys its owner now ends there, `Entity.ApplyBehaviour`; I18 checks it). Found, not this plan's: bot games keep
   the research option off even with `LOWAGE_BOT_RESEARCH=1`, so every research counts as had and the plain Spawn Roach
   is never played by them (the scenarios and the smoke save play it). With the real starting units the Revelators are
   in a population deficit, so a Roach's decay goes 2, then 4. Smoke save `mummy-and-roach.save`: scripted on the real
   content with research played (seed 2): the plain spawn from turn 1, Adaptive Digestion and Humanflesh Rations
   researched, the 4-tile spawn in turn 21, a Roach spitting at the Battery Core in turn 22. Seen in the game: the
   twelve target tiles around the Mummy and the hovered tile's preview, a Roach in action in the turn it appeared, the
   spawn's cooldown on its button.
5. **Hard-coded solutions review** (always before the clean-up, `/implementation-plan`): the whole change of steps 1
   to 4 read against rule 6, each finding made data-driven or named as a shortcut with the user.
   *Done:* one finding, fixed: whether a created unit fits on its tile was looked up for a unit that doesn't climb
   (the default connector), so a `CreateEntity` whose initial behaviours make the unit climb (a climbing modification)
   would have been refused or allowed on the wrong footprint; `CreateEntity` now works out the climbing from its
   initial behaviours and `IEffectHost.CanCreateUnitOn` and `GameMap.CanStandOn` take it (`EffectChainTests`).
   Checked and kept: the spawn's preview names the Roach (visual data names what it draws, as the Shaman's names its
   goo; a unit's preview area starts at its primary tile, as the creation does, so a larger unit still matches);
   `CreateEntity` tells doodads and units apart by the blueprint's type and centres only doodads (decided); the
   replacement's timing, the decay and the contracts know only types. Tidied: two summaries the step 2 methods had
   split from their methods (`Unit.TeleportTo`, `GameMap.CanStandWhereItIs`), byte-order marks added to four files,
   the icon lines over 120 characters.
6. **Clean-up** (always last, `/implementation-plan`): what lasts into gameplay-systems.md (`CreateEntity` of units and
   the chain it passes on, how a build differs, `ModifyAbility`, the decided rules), architecture.md (an actor created
   during an action phase acts from the next one) and testing.md (the blueprint's decaying unit, spawner and
   modifications); delete this plan and its references; trim the context files.

The steps go in order, each branching from the previous: step 2's spawner creates step 1's decaying unit, step 3
modifies step 2's spawn, step 4 needs all three; steps 5 and 6 are last.

## Open questions

- **Hidden information:** the rules know every entity, so a tile with a unit the player doesn't see is refused, which
  tells them something is there. Moves and placements check against every entity too today; kept so, unless the user
  wants a rule for what validation may reveal.

## Later (not in this plan)

- While aiming a creating ability, showing only the tiles the unit could appear on.
- Holding a waiting spawn's tile (a reservation), if losing it to a placement feels wrong in play.
- Creating structures, and a unit replacing its creator (the UEE's Mount, Dismount and core upgrades), with the UEE's
  content.
- The Parasite, the Revelators' last unit without its abilities, for the "all content for the Revelators" milestone.
