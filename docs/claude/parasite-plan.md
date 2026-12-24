# Plan: the Parasite's Paralysing Grasp (`AbilityId.Parasite`): a unit possessing another

Status: **decided (the user, 2026-12-24, in seven rounds; no open question left). Independent of the Mummy's and the
Roach's abilities (see "Dependencies"). Steps 1 to 5 done (branches `feature/parasite-same-tiles`,
`feature/parasite-shared-damage`, `feature/parasite-forced-attack`, `feature/parasite-playable` and
`feature/parasite-review`, their PRs open, 2026-12-24); step 6 (the clean-up) next.**

## Goal

The Revelators' Parasite (1×1) gets Paralysing Grasp: its melee touch (1 damage) seizes the enemy unit it
hits. From then on the two stand on the same tiles, no unit passes through them, and they share damage. On its turn the
Parasite moves them both at the possessed unit's speed and does nothing else. The possessed unit uses no planning-phase
ability (its passives keep working), and in its action it can only attack, melee or ranged, a unit of any team in its
reach; its action is skipped when there is none. It lasts until one of them dies. It brings the first two units on the
same tiles, the first damage shared by two actors, the first stat copied from another entity, the first skipped action,
and the first rules for four of the data's flags (`CannotAttack`, `MovementDisabled`, `CanAttackAnyTeam`,
`MustExecuteAttack`) and four new ones (`BlocksEveryone`, `BlocksNobody`, `PlanningAbilitiesDisabled`,
`ActionAbilitiesDisabled`). Built generic: any unit seizing any unit of any size (the real content's go up to the Big
Bad Bull's 3×3), any tether keeping two units together or sharing damage between two actors, the flags and the stat
copy on any buff, any behaviour switching its entity's look.

Done when, on every peer, in saves and replays, played by the bots, covered by runner scenarios:
- **The grasp:** the Parasite's melee attack on an enemy unit (1 damage) seizes it: the Parasite leaps onto it
  (decision 1), spending nothing, and its attack is used. A unit already seized isn't seized again (the attack is made,
  for nothing).
- **Together:** the two stand on the possessed unit's tiles; no unit passes through or stops on any of them; pushed,
  they go together; when the high ground goes from under them, both drop (decision 2).
- **Chains:** a unit that drags something can be seized, by an attack on it or on what stands for it (Pyre, through
  its cargo too); the Parasite clings to the unit, and what the unit drags follows the pair (decision 10). Never three
  on one tile: nobody seizes either of a possessed pair, and a possessed Parasite seizes nobody (decision 11).
- **Shared damage:** a hit on either hurts both, the one hit first, each as if hit itself. An area (marked so in the
  data) reaching both hurts each once and shares nothing; one reaching only one of them hurts the other too. Nothing
  comes back, and along a chain each actor is hurt once; previews show both (decision 3).
- **The Parasite's turn:** it can only move, carrying the possessed unit, with the possessed unit's maximum movement
  (decision 6).
- **The possessed unit:** it uses no planning-phase ability, and its passives keep working. In its action it doesn't
  move and uses no ability; while it sees a unit of any team in the reach of its melee or its ranged attack (its own
  player's included, never the Parasite on it), it must attack one before its action can end. With none, its action is
  skipped at once (decision 5).
- **The end:** when the possessed unit dies, the Parasite is free where it stands, its attack, abilities, movement and
  own look back; when the Parasite dies, the unit is free. Neither lets go otherwise.

## Dependencies on the Mummy's and the Roach's abilities

None (checked 2026-12-24): the grasp uses nothing they brought (a unit an effect creates, an ability replaced, a
planning-phase ability aimed at a tile, the decay). It builds on tethers, on-hit passives, buffs with flags and
triggers, the damage pipeline. Their common ground:
- `BotChecks`' occupation checks: created units rely on "no two units on one tile"; this plan's pair is its one
  exception (step 1).
- `RandomBot`, `CommandContracts`, `BotStatistics`, the gameplay test blueprint and gameplay-systems.md.
- Scenario numbers: theirs are I18, H26 and H27; this plan's C14, F21, G9, I19 and K6 on (renumbered if they clash).
- The Revelators' starting units: the Mummy is among them, the Parasite joins in this plan's step 4.
- **Whether an ability is disabled:** `Actor.ReplaceAbility` (#187) disables a replacement by `AbilitiesDisabled` alone;
  the phase flags (step 2) make that one rule for every ability, a replacement included. In play they meet only in a
  Revelators mirror game: a possessed Mummy can't spawn (Spawn Roach is a planning-phase ability), also after research
  replaces it.

## Where things stand

| Piece (data) | State |
|---|---|
| `Parasite` (size 1: 36 health, 1 melee and 1 ranged armour, 12 movement, 14 initiative, 5 vision; Shrivelling Touch 1 melee (0 until step 1); Light, Celestial) | Promoted at the Citadel (21 Scraps, 2 Melee, 2 Ranged and 2 Special Weapons, 1 Population, 1 Celestium); its ability is commented out. Drawn with `parasite indexed 1x1.png` |
| `ParalysingGrasp` (`Passive`, `hasButton`; on a melee hit: the tether, then the attack buff, on the unit hit) | Works as a type: on-hit effects are requested before the attack, so the grasp holds before the hit lands, and the attack still uses the Parasite's action |
| `ParalysingGraspApplyTetherBehaviour`, `ParalysingGraspApplyAttackBehaviour` (`ApplyBehaviour` on an enemy unit, unless it has that behaviour already) | Work |
| `ParalysingGraspTether` (`Tether` on the possessed unit: its source the Parasite, who applied it; leash 0; shared damage; calculated for the source's pathfinding; no extended selection) | Two gaps. Shared damage reaches an actor only from an entity that isn't one (Pyre's cargo, `Entity.TakesDamageAs`): two actors each keep their own. A follower that occupies space keeps its source from ending a move on it (`Follower.MayEndAt`), so on a leash of 0 the Parasite could never move again. Nothing in the data brings the two together (decision 1) |
| `ParalysingGraspBuff` (`Buff` on the possessed unit: `CanAttackAnyTeam`, `MovementDisabled`, `MustExecuteAttack`; its initial effect puts the self-buff on the Parasite; ends when the Parasite is destroyed: `OriginIsDestroyed`) | The buff, its effect and its trigger work; the three flags do nothing (only `AbilitiesDisabled`, `CannotBeHealed` and `MovesThroughEnemyUnits` have rules). Gets `PlanningAbilitiesDisabled` and `BlocksEveryone` (decisions 2, 5) |
| `ParalysingGraspSelfBuff` (`Buff` on the Parasite: `AbilitiesDisabled`, `CannotAttack`; `StatCopyModification`: its maximum movement set to the possessed unit's; ends when the possessed unit is destroyed: `SourceIsDestroyed`) | `AbilitiesDisabled` and the trigger work; `CannotAttack` does nothing, and the stat copy is skipped (`ModificationApplier.Visit(StatCopyModification)` is empty). Gets `BlocksEveryone` (decision 2) |
| Visuals | The ability and its three behaviours are `Icon.Placeholder` |

- The design document has nothing on the Parasite, and the Trello board's "Content: Parasite abilities" card has no
  description (read 2026-12-24): the data's descriptions and the decisions below are the rule.
- **The data's chain resolves as intended** (checked against the core): the tether's source and the attack buff's
  origin are the Parasite; a buff's initial effects are initiated by its owner, so the self-buff's source is the
  possessed unit: the movement is copied from it, and the self-buff ends with it.
- **Nearest concepts today:** Pyre's cargo, a doodad on a leash of 1 that stands for Pyre and shares its damage, and the
  blueprint's drover hitching its own unit on a leash of 1 (F17). A follower on a leash of 0 is tested only when it
  doesn't occupy space.
- **`AbilitiesDisabled`** (the Parasite's self-buff) disables every ability of its actor, passives included: a
  passive's periodic search is reset and its on-hit and other triggers stop (`Passive.SetDisabled`,
  `Passive.CanBeTriggered`), while what it applied at birth stays (the Parasite's population cost); an active ability's
  activations are cancelled and refunded (`ActiveAbility.SetDisabled`). The grasp itself is disabled while it holds, so
  there is no second grasp. Passives have a phase of their own (`TurnPhase.Passive`), so a flag for the planning or the
  action phase leaves them alone.
- **Who can be seized:** any enemy unit. The UEE's Cannon and Vessel are 2×2; in a mirror game the Leader, Gorger and
  Mummy are 2×2 and the Big Bad Bull 3×3.
- **The turn flow** has no way to skip an action or refuse its end: a player ends their actor's action whenever they
  like (`LocalPlayer.CanEndTurn`), and `TurnFlow.RequestEnd` sends one request however often it is asked. The
  initiative order is rolled once, when the action phase starts; only units act in it (no structure has initiative). The
  bot checks expect every actor whose action starts to have an action, and no two units on a tile.
- **`FullyDisabled`** ("Action turn is always skipped") has no rules and is used only by the UEE's machines, whose
  passives are commented out.
- **The bots:** `RandomBot` attacks enemies and sometimes its own units (to check the refusal), maybe moves, then ends;
  it would be refused ending a forced attack. `CommandContracts` treats an attack on an own unit like any attack (it
  takes effect, or the refusal says why).

## Decisions (the user, 2026-12-24)

1. **The grasp brings them together** (agreed): the Parasite leaps onto the unit it seized, onto the tile of its
   footprint closest to where it stood (on that tile's level), spending nothing; the unit stays where it was.
2. **Together, they move and stand as one body** (agreed; rule 8, the pathfinding first): the possessed unit's footprint
   with the Parasite on its spot, kept while they move. On the Parasite's turn the body moves along a path searched for
   its size, at the costs of a unit of its size, passing only where both of them may pass, and ending where it can stand
   (the two aside). Nobody stops on them. Pushed, the two go together whichever was hit, stopped as the body would be;
   when their high ground goes, both drop. Of this, only who may pass through them is a content choice (design 1): a
   new flag, `BlocksEveryone`, on both buffs, and with it its opposite, `BlocksNobody`, decided by the same rule (the
   user: it saves finding the context again).
3. **Shared damage** (agreed; area damage from the user's third and fourth rounds): what hurts one hurts the other, each
   taking it as if hit itself (its armour, its attributes for a bonus, its interceptions, its shields). Other on-hit
   effects stay on the one hit; a kill by it is the attacker's. The one the hit reached is hurt first, then the other,
   both decided when the hit lands, so the first one's death doesn't spare the second. A hit reaches every actor the
   tethers share it with, along a chain too (decision 10), each once: nothing comes back.
   **Area damage is data** (the user): a hit says whether it is area damage (a damage effect now, an attack once
   attacks can hit an area, like the Mortar's), and a tether sharing damage says how it shares area damage. As a general
   rule an area hurts only those it reaches; for the grasp (the player's expectation, the user), an area reaching both
   hurts each once and shares nothing, and one reaching only one of them (by its filters: friends or enemies only; or by
   its shape: a larger possessed unit's tiles without the Parasite's) hurts the other through it. Pyre's cargo takes the
   same choice, so an area reaching Pyre and its cargo hurts Pyre once. An area's lingering effect (the goo's
   contamination, the disease) is shared the same way when the area applies it, and the damage it deals later is each
   one's own (the user, fifth round: a larger possessed unit partly in goo must hurt the Parasite too). Settled with the
   user: the marks and the choice's three values, their names and defaults (design 2), falls counting as area damage,
   and the content's marks as listed in design 2.
4. **"Considered enemy to all players"** (agreed): what the data gives, with decision 2's flag. No unit passes through
   or stops on them, every player hurts both through whichever of the two is their enemy (decision 3), an area finding
   only that one included, and the possessed unit attacks any team (decision 5); otherwise each stays its own player's
   (filters, auras, vision, panels).
5. **The possessed unit** (agreed; the user's second round): its passives keep working (on-hit effects, auras), so not
   `AbilitiesDisabled`. A new flag, `PlanningAbilitiesDisabled`, disables only its planning-phase abilities, and
   `MustExecuteAttack` disables its action-phase ones: in its action it may only attack, and only units, of any team,
   with its melee or its ranged attack (never the Parasite on it). While it sees one in either attack's reach and has an
   attack left, its action can't end ("This unit must attack."); with none, its action is skipped. The skip is
   `MustExecuteAttack`'s alone (the user: a skip for every unit needs a check intelligent enough for any unit, whose
   player may still want a move or an ability; the flag's decision area is smaller): its action is skipped when it
   starts with neither a legal attack nor a move, and it ends once its attack is made with no move left. The flag for
   the action phase, `ActionAbilitiesDisabled`, comes with the planning one, being the same rule (by the user's
   reasoning on decision 2).
6. **The Parasite's action** (agreed): it may only move, carrying the possessed unit. Its maximum movement is the
   possessed unit's, copied when the grasp takes hold and given back when it ends; the possessed unit's later changes
   aren't followed (a buff's initial modifications apply once).
7. **The descriptions stay unless a decision changes what they say** (the user). Decisions 3 and 5 do, and the buffs'
   texts left their restrictions unsaid (agreed; "use abilities" means the abilities a player uses, not passives), in
   step 4's data:
   - Paralysing Grasp: "Instead of attacking, Parasite leaps onto the target and attaches to it. Both units occupy the
     same space, block every unit's way and are considered enemy to all players. Parasite can only detach when the
     target is killed. All units who attack this combined unit do damage to both, and an area hurting either of them
     hurts both, once. On its turn, Parasite can only move the target, using target's Movement. The target cannot use
     abilities or move; on its turn, it must attack (melee or ranged) any friendly or enemy unit in range, otherwise its
     turn is skipped."
   - Its tether: "This unit is possessed by Parasite. On Parasite's turn, it moves both units using the movement speed
     that the possessed unit has. Any damage either of them receives is also done to the other; an area hitting both
     hurts each only once."
   - Its buff on the possessed unit: "This unit is possessed by Parasite: it cannot move or use abilities. On its turn,
     it must attack (melee or ranged) a unit in range, friendly or enemy, otherwise its turn is skipped."
   - Its buff on the Parasite: "Parasite has possessed the unit it clings to, gaining its movement speed and the
     ability to move both units on Parasite's turn. It cannot attack or use abilities."
8. **Visuals** (agreed; the user: the Parasite's look must change while it clings, both health bars must read, each unit
   must be hovered and selected on its own, and a mark wouldn't do, not being the unit): the Parasite's own sprite is
   switched while it clings and switched back when the possession is over (design 5). Where it sits on the possessed
   unit is visual data; both health bars show while either is hovered or selected; each is hovered by its own visible
   pixels. Icons for the ability and its three behaviours from the concept art's icon sheets, as for Unleash the Rage.
   Screenshots before committing.
9. **The Parasite among the Revelators' starting units** (agreed), from step 4, so the bot games play the grasp.
10. **Chains of tethers** (the user, sixth round, correcting the proposal that such a unit isn't seized): a unit that
    drags something can be possessed. Pyre with its cargo is seized by an attack on Pyre or on its cargo, which stands
    for Pyre (the grasp lands on the actor the attack is aimed at, `Entity.AimedAt`). The Parasite then stands on top
    of Pyre, and when the two move, the cargo follows Pyre as it does today. It works as a chain of tethers: the links
    on a leash of 0 make one body (of two for the grasp, decision 11), and the body drags the follower of a member along
    its leash. A hit on the cargo is Pyre's (the cargo has no health of its own) and reaches the Parasite like any hit
    on Pyre. An entity that already follows another source (a unit hitched to another) isn't seized, as two sources
    would pull it apart (agreed, seventh round); in the content only a possessed unit follows one. Not searched
    (agreed): a body dragging more than one follower on a longer leash, and a follower's own follower.
11. **Never three on one tile** (the user, seventh round): once a Parasite possesses a unit, no other Parasite can
    seize either of the two, and a possessed Parasite seizes nobody; an unpossessed Pyre, attacked itself or through its
    cargo, can still be seized. Configured in the grasp's data (design 1): its application refused on a target that is
    possessed or possessing, and when the attacking Parasite is possessed itself.

## Design

### 1. Pathfinding and core: two units on the same tiles, and chains (decisions 1, 2, 4, 10)

- **Pathfinding** (rule 8): a follower on a leash of 0 that occupies space stands with its source as one body: the
  larger footprint, the other at its offset on it. `Follower` gains the case: the offset kept at every step (`Follow`),
  both footprints passable at every step for both teams (the source's team's graphs at the body's size, with steps of
  its own as for a passage, `MoverSteps`, keeping those the follower's team could take too), ending where the body can
  stand (`CanStandOn` for its size, all its members' ids aside; `MayEndAt`). `GetAvailablePoints`, `FindPath`,
  `GetFollowerPoints` and `GetPushPath` take it (whichever is pushed, the body goes); reach (`GetPointsInReach`) stays
  each unit's own. Tests in a test class of their own (`BodyTests`), each scenario drawn in its comments; the existing
  test classes are left alone (the user).
- **Chains of tethers** (decision 10): the links on a leash of 0 make one body, of as many members as the data lets join
  (the grasp's lets two: decision 11), and the body drags the follower of a member along that follower's leash, as a
  source drags its follower today: the body's moves are searched with it (`FollowerSearch`, pairs of the body's point
  and the follower's), the follower following the member it is tethered to, and the body passing it only where every
  member may (`Follower.LetsPass`; a possessed Pyre doesn't pass over its own cargo, which its enemy on top of it
  can't). Pushes and falls take the follower along as today. Not searched, with no content needing it: a body dragging
  more than one follower on a longer leash (as a unit drags one today), and a follower's own follower.
- **The passing flags** (decided): the body (one footprint, the spot kept, each step passable for both, ending where it
  can stand, pushed and dropped together) is what a leash of 0 between two units that occupy space means, so it is the
  type's rule. Who may pass through a unit is the data's, by two modification flags read in one place, the unit's pass
  rule (`Unit.CanBeMovedThroughAt`, as `Unit.Passage` reads `MovesThroughEnemyUnits` for the mover):
  `BlocksEveryone`, no unit passes through it, its allies included; `BlocksNobody`, every unit passes through it, its
  enemies included. With both, `BlocksEveryone` wins. A unit passing units (Pyre with Phantom Menace) still passes a
  unit that blocks everyone: a passage only adds (architecture.md, "Passages"). Nobody stops on a unit either way (what
  a unit may stand on is unchanged). The unit's pathfinding entity is updated when its flags change. On both grasp
  buffs, `BlocksEveryone` keeps everyone off a larger possessed unit's tiles too, the Parasite's or not; without it,
  those tiles would let the possessed unit's allies through. Not chosen: a tether property for who passes the pair
  (a unit's pass rule depending on the tethers it is in, and no use outside a pair).
- **The join** (decision 1): a tether starting farther from its source than its leash brings them within it at once,
  spending nothing, the one coming moving as when dragged. Who comes is the data's: a new `Tether` field (its owner by
  default, as a follower comes to its source; for the grasp its source, onto the owner's tile closest to it). No content
  starts a tether out of its leash today (Pyre's cargo is born on Pyre's tile, the drover hitches next to it). When the
  one coming can't stand there, the tether ends at once.
- **Core:** `TileGrid` lists every member on its tiles. `Movement` asks for the body's moves on its source's turn (its
  path shown as the body's) with the follower of its members (`Movement.FollowerOf` over the body), `GameMap.MoveUnit`
  drags the members by their offsets and the follower by its follow, `Movement.Push` moves the body and drags the
  follower, and `Destruction` drops every member from a high ground that goes, each taking its own fall damage once
  (decision 3). The grasp lands on the actor its attack was aimed at: an attack on Pyre's cargo seizes Pyre, and the
  Parasite leaps onto Pyre's tile (the join, above), the cargo staying tethered to Pyre.
- **A tether's own rules** (decided, decisions 10 and 11): a tether calculated for its source's pathfinding doesn't
  take hold of an entity that already follows another source (pulled two ways), nor when the one coming is held in a
  body of its own (it can't leave it) or can't stand where it would come. These are `ApplyBehaviour`'s own rules for a
  tether it applies, validated with its validators, so a refusal refuses the whole application and nothing is half
  applied. An entity that drags something is seized and keeps dragging it.
- **The grasp's conditions** (decided, decision 11), in data:
  - The grasp's two applications (the tether, then the buff) become one `ApplyBehaviour` applying both (in the
    content's order: the tether first), so they hold or are refused together. As two, they can't depend on each other:
    a passive validates each of its on-hit effects before any of them runs (`Passive.Activate`), so the buff's could
    never see that the tether took hold.
  - Its validators, all of which must pass: the target has no `ParalysingGraspTether` (it isn't possessed: there
    today), the target has no `ParalysingGraspSelfBuff` (it isn't possessing anyone: new), and the attacking Parasite
    has no `ParalysingGraspBuff` (it isn't possessed itself, so its forced attack seizes nobody: new). An attack on
    Pyre's cargo is checked against Pyre, the actor it is aimed at.
  - The last needs `BehaviourCondition.BehaviourOwner`, a data field the core doesn't read yet: with `Self` the
    condition looks at the effect's initiator (with `Source`, `Origin` at the chain's), instead of its targets (the
    default, as today).
  - With these, a body never holds more than two; the core keeps bodies of any number of members (rule 6: what may
    join is the data's to say).
- **`BotChecks`:** "two units on one tile" and "a follower out of its leash" accept the members of one body (on a leash
  of 0 to each other) and a follower within its leash of the member it follows.
- No new game event and no save version bump: the join is part of the effect's execution, the moves are the Parasite's
  `UnitMovedAlongPathEvent`s. The new `Tether` field and flags change `data.json` only.

### 2. Core: shared damage, the stat copy and the flags (decisions 3 to 6)

- **Shared damage:** `Tether.SharedDamage` between two actors. `Entity.TakesDamageAs` becomes the actors a hit on an
  entity reaches: itself if it is an actor, and the actors its tethers share damage with, both ways and on along a chain
  (decision 10: a hit on Pyre's cargo is Pyre's, then shared with the Parasite on it), each actor once, an area's damage
  as each tether's choice says (below); a doodad reaches its actor as today. Every way damage comes goes through it:
  attacks (`Combat.Apply`), damage effects (`Damage`, `EffectHost`), falls (`Actor.TakeFallDamage`) and collisions
  (`Collisions`). The attack preview (`Actor.ReceiveAttack` simulated) and an ability's dry run (`DryRun`) count each
  actor it reaches.
- **Who is hurt first** (decided): a hit shared between them (an attack, a targeted damage effect, damage over time, an
  area's share with the one it missed) hurts the one it reached first, then the other, each through its whole pipeline
  (resolved against its attributes, its interceptions, its armour, its shields, then its health). Both are decided when
  the hit lands, so the first one's death doesn't spare the second: the grasp ending with it (the tether goes with its
  source, a buff with its origin) changes nothing for that hit. When both die, they are destroyed in that order, and
  what dying sets off follows it (the possessed unit dying first, the Parasite's self-buff ends before the Parasite dies
  too), the same on every peer. Nothing is split, and neither shields the other. An amount scaled by the target's stats
  (e.g. its missing health) is resolved for each against itself.
- **The area's marks** (decided; the user, third to fifth rounds): in the data, not deduced, on what an area does.
  `Damage` gets `AreaOfEffect` (off by default): its hit is an area's, at once. `ApplyBehaviour` gets the same
  `AreaOfEffect`: what it applies is an area's lingering effect on each unit it reaches (the goo's contamination, the
  disease), shared like the area's damage and dealing its damage later as its owner's own. The marks are kept apart
  from the damage type, which decides armour and which interceptions apply, and the pipeline carries the hit's with
  every hit (`ReceiveAttack`, `ReceiveDamage`), so whatever shares or intercepts a hit can read it. Attacks are single
  hits today; an attack that hits an area gets the same mark on its attack data when attacks can (the Mortar's shell:
  its ranged attack and the full damage it deals around its target, one area hit). Falls have no data: a fall is an
  area's hit on each one that falls.
- **How a tether shares area damage** (decided): a tether sharing damage says how, in a new field
  (`SharesAreaOfEffect`), one of:
  - `Never` (the default, the general rule): an area hurts only those it reaches.
  - `WhenMissed` (the grasp's tether, and Pyre's cargo's and the blueprint's cart's and wagon's, which keep what they
    do today): an area reaching both hurts each once and shares nothing; one reaching only one of them, by its filters
    (friends or enemies only) or its shape (a larger possessed unit's tiles without the Parasite's), shares it with the
    other, hurt as if hit itself. So an area of 5 over both takes 5 from each (less its armour), never 10; an area
    reaching Pyre and its cargo hurts Pyre once, and one reaching only the cargo still hurts Pyre.
  - `Always` (in the same rule, for content that wants every hit passed on, as the Vessel's interception will): every
    area hit is shared too, so an area reaching both hurts each twice.

  **An area's lingering effect is shared when it is applied** (the user, fifth round): sharing the goo's damage when it
  hurts can't work, as by then whom the goo reached is no longer known (each one's contamination ends at the end of its
  own action), so a share would hurt a unit twice for one stay in the goo. Instead the contamination itself is shared,
  by the same choice: under `WhenMissed`, goo reaching only the possessed unit (a larger one partly in it) contaminates
  the Parasite too, as if it stood in it, and goo reaching both contaminates each once (the debuff doesn't stack, and a
  doodad acts once per entity on a move). Each then takes its own contamination's damage at the start of its own
  action, once, and that damage isn't shared again: a hit dealt by what an area's marked application left is its
  owner's own, as the chain it comes from shows (`Behaviour.History`: the chain carries on through what it applies).
  Under `Always`, the effect is applied to the other even when the area reached it (stacking decides); under `Never`,
  not at all.
- **What the core keeps** (the user asked): the record of whom one area hit has reached. For an ability's area, that is
  the units it found; for a doodad's, the units it touched during one move, which is made in parts. Both records exist
  today (`Damage.Execute`'s set, `Collisions`' record per move). `WhenMissed` needs the record to tell an area reaching
  both from one reaching one, and to skip a unit the area reaches after its share already hurt or contaminated it.
  Nothing is deduced: the marks and the choice are data; the record counts whom an area reached, and the chain tells
  which hits an area's lingering effect dealt. A content check flags a search's damage left without a mark, so no area
  damage passes as a single hit by mistake.
- **The content's marks** (step 2; nothing changes in play, as the cargo tethers get `WhenMissed`): on the damage of
  Barricade's Caltrops, Gorger's Fanatic Detonation, Pyre's Wall of Flames, Big Bad Bull's Unleash the Rage (its damage
  and its push's), Mortar's Deadly Ammunition, Cannon's Heat Up, Omen's Rendition and the blueprint's areas; on the
  application of Shaman's Wondrous Goo (`WondrousGooApplyBehaviour`, run by the goo's collision search) and Gorger's
  Disease (`DiseaseApplyBehaviour`, run by the detonation and the disease's spread), their damage left unmarked. Single
  hits: the UEE's power dependency, Barricade's Decompose, the cores' Defence Protocol, Silent Assassin's on-hit damage,
  the Roach's decay (a possessed Roach's decay is shared) and spit, Critical Mark, the Ballista's Aim.
- **The stat copy:** `StatCopyModification` resolves `CopyFrom` from the buff's chain (`Source`: who applied it;
  `Origin`; `Self`) and applies its `Change` with that entity's stat (its maximum for `SetMax`) plus
  `AdditionalAmount`, restored when the buff ends (`RestoreChangesOnEnd`). The applier and restorer get the entity to
  copy from.
- **The flags,** re-evaluated on every flag change as `AbilitiesDisabled` is, their meaning in their data summaries:
  `CannotAttack`: no attack actions; `MovementDisabled`: no move (`ActionEconomy.Config.MovementAllowed`);
  `CanAttackAnyTeam`: its attacks may target any team (`Combat.ValidateAttack`, as if same-team combat were allowed for
  it); the passing flags: design 1.
- **Whether an ability is disabled:** one rule of `Actor`, for every ability it has or is given (a replacement too): all
  of them with `AbilitiesDisabled`, those of the planning phase with `PlanningAbilitiesDisabled`, those of the action
  phase with `ActionAbilitiesDisabled` or `MustExecuteAttack`. Passives, of a phase of their own, only by
  `AbilitiesDisabled`. Disabling cancels and refunds an ability's activations, as it does today: a possessed unit's
  build or research in progress is cancelled when it is seized.

### 3. Core: the forced attack and its skipped action (`MustExecuteAttack`, decision 5)

- **What its action may hold:** attacks, and moves where it may move; its action-phase abilities are disabled (design
  2). A **legal attack**: with its melee or its ranged attack (whichever it has and its action economy still allows), on
  a unit in that attack's reach (melee along paths, ranged by distance: `Unit.GetAttackTargetTiles`), one its rules let
  it target (`Combat.ValidateAttack`: any team with `CanAttackAnyTeam`, none with `CannotAttack`), that its player
  sees. A **move**: its action economy allows one (not `MovementDisabled`, movement left) and it has somewhere to go.
- **The obligation:** while it has a legal attack, `LocalPlayer.CanEndTurn` refuses ("This unit must attack."), and it
  may attack only units.
- **The skip** (decided, scoped to the flag): when its action starts (`WhenInitiativeActionStarted`) with neither a
  legal attack nor a move, its player's peer ends the action at once, as "Next" does (`TurnFlow.RequestEnd`; never
  while a save loads, whose events hold the request; AI seats in their own games). The same after each of its moves and
  attacks, so its action ends once its attack is made with no move left. The possessed unit, which can't move, is
  skipped exactly when no unit is in its reach. No code reads a combination of flags: each counts through what it
  forbids.
- No new game event and no save version bump: the end is an `ActionEndedRequestEvent` as today.

### 4. Bots and checks

- `RandomBot.Act`: an actor that must attack attacks one of its legal targets (melee or ranged, any team), then ends; an
  actor whose action the core ended isn't acted for. No new ability type, command or weight.
- `CommandContracts`: the grasp (an accepted melee attack whose on-hit effects seized: the Parasite on the tiles of the
  actor the attack was aimed at, tethered to it, what that actor drags still within its leash; a grasp the data refuses
  applying nothing, the attack still made); ending an action that
  must attack is refused with its reason; a skipped action ends on every peer; a possessed unit's attack on its own
  player's unit takes effect.
- `BotChecks`: the body and its follower (design 1); an actor whose action is skipped has its action ended at once.
- `BotStatistics`: grasps and skipped actions counted per game, so the report shows the bots meet them.

### 5. Engine and visual data (decision 8)

- **The clinging look** (decided): the Parasite's own sprite is switched, not marked. A behaviour's visual may give its
  entity another look while the behaviour lasts (a new `BehaviourVisual` field, with its back side as an entity's has),
  drawn as the entity's own sprite (`EntityRenderer`): hovered by its opaque pixels, selected, outlined and sorted as
  the entity, its health bars over it. When the behaviour ends (the possession is over: either of them died), the entity
  takes its own look back; with several such behaviours, the latest one's shows. The look follows the behaviours the
  entity has, so a loaded save shows it too. The Parasite's self-buff gives it the clinging look: a new sprite from the
  concept art (visual-identity.md), shown before committing.
- **Where it sits:** visual data on the tether's `BehaviourVisual`, as a `Link`'s ends are: a pixel of the one that
  came, placed on a pixel of the other's sprite, each mirrored with its sprite. The one that came is drawn in front of
  the other.
- **Health bars:** each actor's bars stay over its own sprite, so the clinging one's sit above the other's. While either
  of the two is hovered or selected, both show their bars (today an actor shows its bars only while it is outlined), so
  the pair's health reads at a glance.
- **Hovering and selecting each one:** the top sprite under the cursor by its opaque pixels
  (`EntityRenderer.ContainsSpriteAt`), so the clinging look and its place must leave enough of the other unit to point
  at. The hovering panel shows the one hovered, with its health and buffs; a click selects it. If a look leaves too
  little: clicking the selected one again selects the other on its tiles.
- **The possessed unit's action:** only its attack offered, "Next" refused with the reason
  (`ClientState.RaiseValidationError`), a skipped action shown starting and ending.
- Each looked at in the game (`/look-at-the-game`), screenshots shown before committing.

### What still works when only the data changes (rule 6)

Any unit seizing any unit of any size, larger or smaller than itself, on either level, through any effect applying a
tether on a leash of 0; any tether starting out of its leash, by its data's choice of who comes; shared damage on any
tether between two actors (and between an actor and a doodad, as now), any damage an area deals and any effect it
leaves marked so (an attack's too, once attacks can hit areas), and any tether's way of sharing them; any stat
copied from the source, the origin or itself, by any change; the eight flags on any buff of any actor (the passing
flags on any unit); the forced attack and its skip with any attack, melee or ranged, whatever else the actor may or may
not do; any behaviour's look for its entity and any tether's clinging place; chains of tethers (a body of any number of
members on a leash of 0, dragging the follower of one of them). No code names content or uses its numbers. Not
implemented, with no content needing it: a body dragging more than one follower on a longer leash, a follower's own
follower, an entity with two sources, a stat copy following its source's later changes, letting go (the data has no
way to).

Considered and not chosen:
- **A team of its own for the pair** (enemy to all for movement and targeting alike): a team needs graphs of its own
  (memory and start-up time per team), and the flags and the shared damage give what the data asks.
- **The possessed unit moving the pair on its own turn:** the data gives the moves to the Parasite (its copied
  movement, the tether calculated for its pathfinding).
- **A teleport effect for the leap:** a teleport lands on a tile, which an on-hit effect's chain doesn't carry, and
  never onto a unit; the tether, which knows both, brings them together.
- **Refusing a unit that drags something** (the first proposal, as chains weren't searched): the user wants Pyre
  possessable, its cargo following the pair as a chain of tethers (sixth round).
- **Deducing area damage from the chain** (damage a search ran): the goo's and the disease's damage come later, from a
  debuff an area applied, which the chain doesn't tell apart from a single hit's; the mark says what the content means
  (the user, third round).
- **A damage type for area damage:** damage types decide armour and which interceptions apply (an interception names
  the types it takes), so a type of its own would change those.
- **A yes or no for sharing area damage** (the third round's): the grasp and Pyre's cargo need an area's damage shared
  only with the one it missed (the user, fourth round), and the Vessel every hit passed on.
- **Sharing an area's lingering damage when it hurts:** by then whom the area reached is no longer known, so one stay
  in the goo would hurt a unit twice; keeping it each one's own (the fourth round's `Lingering`) would spare a Parasite
  outside the goo while its larger host stood in it. The effect is shared when the area applies it instead (the user,
  fifth round).
- **`AbilitiesDisabled` on the possessed unit:** it would silence its passives too (the user, second round).
- **A skip for every unit with nothing it may do:** whether a move or an ability is worth something to a player is no
  rule's to judge; the flag's skip has a small decision area (the user, second round).
- **A mark for the clinging look:** a mark draws over the entity and isn't it, so the look couldn't be hovered or
  selected as the unit (the user).

## Steps (one PR each)

1. **Two units on the same tiles, and chains** (pathfinding, data types, core, runner, bots, engine, visual data
   types). Design 1 and design 5; decisions 1, 2, 8, 10, 11.
   - Pathfinding: the leash-0 follower that occupies space and the body dragging a member's follower, with their
     tests, in a test class of their own with each scenario drawn in its comments.
   - Data types: the tether's field for who comes, `BlocksEveryone` and `BlocksNobody`; visual data types: a
     behaviour's look for its entity and a tether's clinging place; `data.json` and `visual.json` regenerated (no
     content uses them yet). Core: `BehaviourCondition.BehaviourOwner` read, and `ApplyBehaviour`'s own rules for a
     tether it applies.
   - Gameplay test blueprint: the leech (1×1, faction A), whose melee touch seizes an enemy unit through one on-hit
     application of a tether (leash 0, shared damage, the leech coming) and buffs blocking everyone, with the grasp's
     three conditions (decision 11); a 2×2 unit for faction B to be seized; a buff letting everyone through, for
     `BlocksNobody`.
   - Scenarios (F, from F21): the leech on its prey's tile next to where it stood, the same on every peer, its attack
     used; the body moving on the leech's turn (a 1×1 and a 2×2 prey, the leech keeping its spot), past no unit, ending
     only where it can stand; no unit passing or stopping on any of its tiles, its allies' neither, while a unit passing
     units still passes; a unit letting everyone through passed by its enemies, stopped on by none; pushed together
     whichever is hit; onto high ground and dropped together; a prey already seized not seized again; the hauler seized
     by an attack on it and by one on its cart (the leech on the hauler), the cart following the pair on the leech's
     turn within its leash, pushed and dropped with it, the pair not passing over the cart; never three on one tile:
     a second leech's attack on the prey, on the leech holding it or on a seized hauler's cart seizing nothing (the
     attack made), a seized leech's attack seizing nothing; a save continued with a pair and with a chain.
   - Core tests: the join onto a larger prey's closest tile and onto another level; a tether refused, the whole
     application with it, on an entity that already follows another source, from one held in a body, and where the one
     coming can't stand; a behaviour condition on its effect's initiator, source and origin; both passing flags at once.
   - Engine: the pair drawn (the switched look, its place, switched back when the pair parts), both health bars, each
     one hovered and selected on its own, moving together (looked at with throwaway data: a Parasite with its grasp
     among the starting units).

   *Verify:* the pathfinding tests, pure .NET tests, the bot report (no pair in the real content yet), the smoke test.

   *Done* (2026-12-24, branch `feature/parasite-same-tiles`), and how it came out:
   - **Pathfinding:** a body is a `Body` given with one member's query (`Body.MemberId` and the others at their
     offsets from it, `BodyMember`), not a case of `Follower`: so a body may hold any number of members. The queries
     (`GetAvailablePoints`, `FindPath`, `GetFollowerPoints`, `GetPushPath`, `CanStandOn`) take and give that member's
     own points; `GetBodyMemberPoints` gives another member's. Inside, the body's footprint (the square covering every
     member) is searched on the queried member's team's graph at its size, every point decided again
     (`MoverSteps`' new `decidesEveryPoint`, and `allowsStep` for each member's own connection), so it costs what a
     lone entity of its size costs (`BodyTests`' parity test). A `Follower` on a leash of 0 that occupies space still
     never lets its source end: the core gives such a pair as a body. Tests: `BodyTests` (moves, standing, costs,
     chains and pushes); the existing pathfinding test classes are untouched.
   - **Core:** `EntityBody` (the members, through every tether holding two in a body: `Tether.HoldsInBody`, and the
     follower the body drags) is what `Movement` asks the pathfinding with for any member: **whichever member moves or
     is pushed, the body goes** (until step 2's `MovementDisabled`, the possessed unit's own move moves the pair too).
     `GameMap.MoveUnit` carries every member and the follower (`Unit.Dragging` and `UnitMove.Dragged` are lists now). A
     body's move spends what the mover's own tiles cost, as a larger unit's move does today (searched at the body's
     costs). A pushed member that isn't a unit is carried by a unit of its body. The tether's own rules are
     `Movement.CanTether` (validated by `ApplyBehaviour.ValidateOwnRules`), the join `Movement.JoinTether` (run before
     the behaviours are added; the one coming moves as when pushed, spending nothing, doodads acting on it). The unit's
     pathfinding entity is decided again when its passing flags change (`Entity.PassRuleChanged`).
   - **Data types:** the tether's field is `Joining` (`Location.Self`, the default, or `Location.Source`).
   - **Visual data types:** `BehaviourVisual.EntityLook` and `EntityBackSide`; `Clinging(ComerPixel, HostPixel)` on a
     tether's visual. Units have no back side today (only structures turn to one), so `EntityBackSide` applies where an
     entity's own back side would.
   - **Gameplay test blueprint:** the leech (`Latch`, `LeechTether`, `Latched`, `Latching`), the 2×2 tusker and its
     `Fade` (`Faded`: `BlocksNobody`). Scenarios F21 to F29; core tests `TetherRulesTests`.
   - **Engine:** looked at with throwaway data (the Parasite with its grasp among the Revelators' starting units, a
     roach sprite as the clinging look): the pair drawn with the switched look, clinging and in front, moving together,
     both health bars while either is selected (the clinging one's above), the Parasite's own look back when its prey
     died. The renderer sorts a clinging sprite in front of its host (`EntityRenderer.Cling`).
   - **Decided with the user** (2026-12-24, on the PR):
     - **The grasp lands on a unit whose follower still shares its tile** (a hauler's cart or Pyre's cargo, born on its
       tile, until it first moves): the one coming stands there, what the body drags aside (`Movement.Joining`,
       `IPathfinding.CanStandOn` given a body and entities to ignore); the follower moves off when the body first moves
       (scenario F28). Found first as a refusal (nowhere to stand).
     - **The touch deals 1 damage, and says so:** an attack never deals less than 1 after armour, so the Parasite's
       Shrivelling Touch and the leech's touch are 1 in the data, keeping what the player sees in line with what
       happens.
2. **Shared damage, the copied movement and the flags** (data types, data, core, runner, engine). Design 2; decisions 3
   to 6.
   - Data types and data: the hit's mark on `Damage` and the tether's way of sharing area damage; the content's marks
     and the cargo tethers' `WhenMissed` (design 2); `data.json` regenerated, changing nothing in play (the existing
     scenarios and bot games show it).
   - Gameplay test blueprint: the leech's buffs as the grasp's (on the prey `CanAttackAnyTeam`, `MovementDisabled`,
     `PlanningAbilitiesDisabled` and `MustExecuteAttack`, its skip coming in step 3; on the leech `AbilitiesDisabled`,
     `CannotAttack` and its prey's movement), ending as theirs do; its tether sharing area damage `WhenMissed`; the
     blueprint's areas and its lingering applications marked, its cart and wagon `WhenMissed`.
   - Scenarios (G from G9, I from I19): an attack or another single hit on either hurts both, the one hit first, each
     through its own armour, as previewed, nothing shared again; the second still hurt when the first dies of it, both
     dying in that order; an area over both hurting each once; one finding only the prey, by its filters or over a 2×2
     prey's other tiles, hurting the leech through it; a goo-like lingering effect reaching only a 2×2 prey also on the
     leech, and reaching both once on each, each hurt once at the start of its own action, nothing shared then; a fall
     and a collision each one's own; the cart still hurting its hauler once, through an area over both or over the cart
     alone; with the hauler seized, a hit on the cart reaching the hauler and the leech, and an area over the cart alone
     too, each once; a kill by shared damage; the leech can't attack or use abilities and moves with its prey's
     movement, given back when the prey dies; the prey can't move or use a planning-phase ability (its build in
     progress cancelled and refunded) while its passives still work (an on-hit effect of its attack, an aura), and
     attacks its own player's units; each free when the other dies, the leech where it stands.
   - Core tests: the stat copy's changes and locations; a flag set by two buffs stays until both end; the phase flags
     on each kind of ability, a replacement included; a tether sharing area damage `Never` and `Always`; a hit dealt by
     what a marked application left not shared again, at any depth of its chain. Content check: a search's damage
     carries a mark.
   - Engine: both health bars falling, the previews, the panels (looked at).

   *Verify:* pure .NET tests, the bot report, the smoke test.

   *Done* (2026-12-24, branch `feature/parasite-shared-damage`), and how it came out:
   - **Shared damage:** `DamageSharing` (whom a hit on an entity reaches, along the tethers sharing damage, both ways,
     each once), asked through `Entity.HitReaches` by `Combat.Apply`, `Damage`, `ApplyBehaviour`, `Destruction`'s
     falls and the previews (`Actor.PreviewAttack`, a damage effect's dry run). An area's runs share one record
     (`Effect.Execute(ISet<Actor>)`, `EffectChain.ExecuteLast(ISet<Actor>)`, from `Search`, `Force` and `Collisions`); a
     hit from what a marked application left is its target's own (`EffectChain.LeftByAreaOfEffect`). Data:
     `AreaOfEffectSharing`, `Damage.AreaOfEffect`, `ApplyBehaviour.AreaOfEffect`, `Tether.SharesAreaOfEffect`.
   - **Not as designed:** the area mark isn't carried into the actor's own pipeline (`ReceiveAttack`,
     `ReceiveDamage`): the sharing reads it before, and no interception needs it yet (the Vessel, "Later"). An area's
     lingering effect shared with the one it missed is applied whatever the effect's filters and validators say of that
     one, its behaviours' stacking deciding. The content check covers a push's collision damage too
     (`RealContentTests`), as the push's damage of Unleash the Rage is marked.
   - **Flags and the stat copy:** `Actor.Disables` (the phase flags, a replacement too), `ActionEconomy.AttacksDisabled`
     and `MovementDisabled`, `Actor.CanAttackAnyTeam` in `Combat.ValidateAttack`, which also refuses an attack on a
     member of the attacker's body. The stat copy is resolved when its buff starts (`ModificationApplier.Resolve`, from
     `Buff`) and given back as applied.
   - **Bug found and fixed:** a buff removed by its trigger (`RemoveOnConditionsMet`, the grasp's buffs) kept its flags
     and its initial modifications: `Behaviour.Withdraw` now takes them back however a buff stops.
   - **Engine:** the attack preview shows a label on each actor the hit reaches, one stacked above another on the same
     tile (`EntityOverlay`); looked at with throwaway data (the Parasite seizing a Marksman, a Horrior's attack on it):
     both labels, both health bars falling.
   - **Tests:** scenarios G9 (attacks, a kill, areas over both or one, by filter and by shape), I19 (the puddle's mud,
     the leech's and its prey's restrictions, each free after), F28 (a hit on a seized hauler's cart), F27 adapted (a
     seized leech can't move, so its pair is moved to the fighter); core tests `DamageSharingTests` and
     `BuffFlagsAndCopiesTests`; the blueprint's areas and lingering applications marked, the bomber's enemies-only
     scorch.
   - **Found:** with damage shared, the grasp's touch (1 damage, see step 1) hurts the Parasite too, the tether taking
     hold before the attack lands. Not covered by a scenario: a seized unit's build in progress cancelled (the existing
     `ActiveAbility.SetDisabled`), an aura of the prey working (the phase flags' core test leaves passives alone).
3. **The forced attack and its skipped action** (core, runner, bots, engine). Designs 3 and 4; decision 5.
   - Scenarios (C from C14, K from K6): the prey's action can't end while it sees a unit in the reach of its melee or of
     its ranged attack (a melee prey and a ranged one), its action-phase abilities disabled; skipped at once without
     one, on every peer (what happens at its action's start happens); a unit that must attack but may move not skipped
     while it can move; the action ending once the attack is made with no move left; an AI seat's prey skipped; a save
     continued past a skipped action (the end not requested twice).
   - Bots: `RandomBot`'s forced attack, the contracts, the checks and the statistics (design 4).
   - Engine: the prey's action in the game (looked at).

   *Verify:* pure .NET tests, the bot report, the smoke test.

   *Done* (2026-12-24, branch `feature/parasite-forced-attack`), and how it came out:
   - **Core:** `LocalPlayer.LegalAttacks` (melee or ranged while the action economy allows it, on a unit or what stands
     for one, in reach, seen, valid by `Combat.ValidateAttack`, which refuses a target that is no unit to an actor that
     must attack); `CanEndTurn` refuses "This unit must attack." while there is one; `EndActionWithNothingToDo` ends the
     action (`TurnFlow.RequestEnd`, once) when the actor has neither a legal attack nor a move (`HasNothingToDo`), run by
     `Game` after an initiative action starts and after each move and attack it applies, never while a save loads.
   - **Not as designed:** whether the turn is the player's to end is `LocalPlayer.HoldsTheTurn`, split from
     `CanEndTurn`: the Next button (`TurnPanel`) is enabled by it, so it stays clickable and says why it refuses,
     and isn't left disabled after the attack. `TurnFlow.IsEndRequested` tells the bot checks and statistics that
     the end was asked.
   - **Bots:** `RandomBot.Act` first tries to end a forced action with a legal attack (the contract: refused with its
     reason, "end forced"), then makes its forced attacks ("forced attack", checked as any attack) before and after its
     move; `BotChecks` finds an action with nothing to do that its player's peer didn't end; `BotStatistics` counts
     forced attacks and skipped actions. Scenario helpers (`Play`) make a forced attack before ending such an action, as
     a player must.
   - **Tests:** scenarios C14 (a melee and a ranged prey refused until they attack, then ended; a prey skipped at once;
     a goaded unit not skipped while it can move, ended once its attacks are made; a save continued past a skip), K6
     (an AI seat's prey skipped by the seat's own game, its bot never ending an action); G9, I19 and F27 adapted (a
     seized unit now attacks, or is skipped); contract and check tests. The blueprint's bomber goads a unit in the
     planning phase (`Goaded`: `MustExecuteAttack` until the action phase ends).
   - **Looked at** with throwaway data (a Parasite seizing a UEE Marksman beside another UEE unit, from the UEE side):
     in the Marksman's action the Next button is enabled, pressing it shows "This unit must attack." and the action
     goes on.
   - **Found:** a unit with an extra attack (the blueprint's fighter, its frenzy) must make every attack it has while a
     target is in reach before its action ends.
4. **The Parasite playable** (data, visual data, smoke save, bots). Decisions 7 to 9.
   - Data: Paralysing Grasp on the Parasite, its two applications merged into one with its three conditions (decision
     11); `PlanningAbilitiesDisabled` joining the possessed unit's buff, `BlocksEveryone` on both buffs, the tether's
     field set to the Parasite coming and its area damage shared `WhenMissed`; the four descriptions (decision 7); the
     Parasite among the Revelators' starting units; `data.json` regenerated.
   - Visual data: the four icons, the clinging look and its place; `visual.json` regenerated; seen in the game.
   - Smoke save `parasite.save`, scripted on the real content so that the ability and its three behaviours are in it: a
     Parasite seizing a UEE unit and moving it, the possessed unit forced to attack (its own player's unit too) and
     skipped, shared damage, the possessed unit killed and the Parasite free, its own look back.
   - Bots: the grasp in play (its contract, the forced attacks, the skipped actions).

   *Verify:* the bot report, the smoke test.
   *Verify in game:* written with the step: the Revelators against a second client (UEE), the grasp, both turns, shared
   damage, hovering and selecting each, both ends, save and load.

   *Done* (2026-12-24, branch `feature/parasite-playable`), and how it came out:
   - **Data:** `ParalysingGraspApplyBehaviour` (the tether, then the buff) replaces the two applications, with the three
     conditions (the last through `behaviourOwner: Location.Self`); the four descriptions; the buffs' flags and the
     tether's `Joining` and `WhenMissed`; the Parasite among the Revelators' starting units.
   - **Visual data:** icons cut from the concept art's icon sheets as Unleash the Rage's was (white, brightness as
     opacity, 32×32): a talon (icons 3, row 8, column 7) for the ability, linked rings (icons 6, row 2, column 5) for
     the tether, a scarecrow (icons 3, row 7, column 10) for the possessed unit's buff, a trilobite (icons 2, row 9,
     column 8) for the Parasite's own. The clinging look `parasite clinging indexed 1x1.png` (chosen by the user from
     seven: upper body, lying, claws, face-hugger, growth, trilobite, tendrils): pale tendrils over the host's
     shoulders from a red-eyed knot on its head, 9×9, in the 130% palette.
   - **Not as designed (rule 6):** the clinging place's host pixel counted from the host image's top-left would have
     fitted only hosts of one shape; `Clinging.HostPixel` is now an offset from the top centre of what the host's sprite
     shows (`EntityRenderer.TopCentrePixel`), so it sits at any host's head.
   - **Smoke save** `parasite.save`, scripted on the real content (seed 5): the Parasite seizes the UEE Marksman, which
     makes its forced attack on its own Horrior; the Parasite moves the pair away, and the Marksman's next action is
     skipped; Pyre hunts the Marksman down, each hit shared with the Parasite; the Marksman dies, the Parasite is free.
   - **Bots:** `CommandContracts` checks that an attack whose tether ties the two in one body brings them onto the
     same tiles; the forced attacks and skipped actions are counted in the bot report.
   - **Looked at:** the tendrils on the Marksman's head and shoulders, drawn in front, the Marksman's body showing,
     and the Parasite's own look back once free; the icons beside Unleash the Rage's. The panels with the icons weren't
     caught by the replay's probe (the selection went to another unit).
   - **Bugs found and fixed** (step 3's, shown by the bots once the Parasite played): `TurnFlow.IsEndRequested` read
     only the planning phase's request, so the bot check took 15 skipped actions for ones not ended; the legal attacks
     were ordered by instance id, which differs between two games of the same seed, so the bot's forced attack picked
     another target in the determinism check (now in the order of the attack's tiles).
5. **The hard-coded solutions review** (always before the clean-up, `/implementation-plan`): the whole change (steps 1
   to 4: pathfinding, core, engine, runner, data, visual data) read against rule 6, on the merged chain or the last
   open branch. Above all: the body and its follower for any sizes, any number of members the data lets join and any
   leash; the passing flags, the phase flags and the forced attack's skip with no flag combination read; the area marks
   and the tether's three ways of sharing on any damage and any applied behaviour, along any chain; the switched look
   and the clinging place for any behaviour and tether; nothing naming the Parasite's, the leech's or Pyre's content.
   Each finding made data-driven with a test that fails on the old code, or asked about and registered as a shortcut;
   recorded here.

   *Verify:* `/verify`; `/look-at-the-game` if what is drawn changed.

   *Done* (2026-12-24, branch `feature/parasite-review`), over `git diff main...feature/parasite-playable` (core,
   pathfinding, engine, runner, bots, data and visual data types):
   - **No content in code:** no content id, name or number in production code; the effect id and the comments' "a
     grasp", "a cargo" are examples only.
   - **Fixed during the steps** (recorded there): the clinging place counted from the host image's corner (one host
     shape only, step 4); the legal attacks ordered by instance id, which differs between two games of the same seed
     (step 4).
   - **Fixed here, two pieces of data that must agree, unchecked:** a clinging place on a tether that doesn't hold
     the two on the same tiles (`RealVisualsTests` now asks for a leash of 0, calculated for the source's
     pathfinding); a tether naming who joins without being calculated for its source's pathfinding, or a way of sharing
     area damage without sharing damage (`RealContentTests.EveryTethersChoices_ShouldBeOnesItActsOn`).
   - **Checked and kept, any shape:** the pathfinding `Body` and the core `EntityBody` (any number of members of any
     sizes, teams and climbing; the join for a larger or smaller joiner, onto either level); `DamageSharing` (any graph
     of tethers, both ways, each actor once); the stat copy (any change, from self, source or origin); the phase flags
     and the forced attack (no flag combination read; each flag forbids its part); the switched look and the clinging
     place for any behaviour, tether and host.
   - **Checked and kept, with the reason:**
     - The skip is checked when the action starts and after each move and attack: during a forced action only its own
       moves and attacks change the state (its abilities are disabled, its on-hit effects come just before its
       attack, planned actions run before the initiative actions).
     - A body drags one follower (the first by instance id) and a follower has no follower of its own: decided, no
       content needs more (decision 10).
     - Orders by instance id (a body's members, the owners a source's tethers share damage with) are what every peer
       shares, as elsewhere in the core (`Collisions`); only what a bot chooses from must not depend on them (the
       legal attacks).
     - An area's lingering effect shared with the one it missed skips the effect's filters and validators: recorded in
       step 2.
     - A pass rule changing clears the whole pathfinding cache (`GameMap.OnPassRuleChanged`): a cost, not a shortcut;
       flags change rarely.
6. **Clean-up** (always last, `/implementation-plan`): what lasts into gameplay-systems.md (shared damage and its order,
   the area marks, the join, chains of tethers, the flags, the stat copy, the decided rules), architecture.md (two units
   on the same tiles and chains under "Movement and occupation", the skipped action under "Turn and phase flow", a
   behaviour's look under "Client composition") and testing.md (the blueprint's leech); delete this plan and its
   references; trim the context files.

The steps go in order: step 2's buffs ride on step 1's pair, step 3 needs step 2's flags, step 4 needs all three; the
review comes after step 4, and the clean-up last.

## Open questions

- None: the last one, a unit that drags something (Pyre and its cargo), was settled by the user as chains of tethers
  (decision 10).

## Later (not in this plan)

- Letting go before the possessed unit dies (the data has no way to).
- A stat copy that follows its source's later changes.
- A skip for every unit that has nothing it may do, once there is a check intelligent enough for any unit.
- Attacks hitting an area (the Mortar's shell as one area hit), with the attack data's mark.
- The Vessel's Absorbent Field passing on part of each hit, area damage included (its interception reading the same
  mark), with the UEE's content.
