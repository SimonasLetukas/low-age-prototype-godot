# Plan: the Parasite's Paralysing Grasp (`AbilityId.Parasite`): a unit possessing another

Status: **decided (the user, 2026-12-24: all nine decisions, with additions to 2, 3, 5, 7 and 8; the details those
additions led to are marked "to confirm"). Independent of the Mummy and Roach plan (see "Dependencies"), so it goes in
parallel with it. Step 1 next.**

## Goal

The Revelators' Parasite (1×1) gets Paralysing Grasp: its melee touch (0 damage) seizes an enemy unit instead of hurting
it. From then on the two stand on the same tiles, no unit passes through them, and they share damage. On its turn the
Parasite moves them both at the possessed unit's speed and does nothing else. The possessed unit uses no ability, and in
its action it can only attack, melee or ranged, a unit of any team in its reach; its action is skipped when there is
none. It lasts until one of them dies. It brings the first two units on the same tiles, the first damage shared by two
actors, the first stat copied from another entity, the first skipped action and the first rules for five flags
(`CannotAttack`, `MovementDisabled`, `CanAttackAnyTeam`, `MustExecuteAttack` and a new one, `BlocksEveryone`). Built
generic: any unit seizing any unit of any size (the real content's go up to the Big Bad Bull's 3×3), any tether keeping
two units together or sharing damage between two actors, the flags and the stat copy on any buff, the skip for any actor
that has nothing it may do.

Done when, on every peer, in saves and replays, played by the bots, covered by runner scenarios:
- **The grasp:** the Parasite's melee attack on an enemy unit (0 damage) seizes it: the Parasite leaps onto it
  (decision 1), spending nothing, and its attack is used. A unit already seized isn't seized again (the attack is made,
  for nothing).
- **Together:** the two stand on the possessed unit's tiles; no unit passes through or stops on any of them; pushed,
  they go together; when the high ground goes from under them, both drop (decision 2).
- **Shared damage:** a hit on either hurts both, the one hit first, each as if hit itself; an area finding both hurts
  each once; previews show both (decision 3).
- **The Parasite's turn:** it can only move, carrying the possessed unit, with the possessed unit's maximum movement
  (decision 6).
- **The possessed unit:** it uses no ability, in either phase, and doesn't move. While it sees a unit of any team in the
  reach of its melee or its ranged attack (its own player's included, never the Parasite on it), it must attack one
  before its action can end; with none, its action is skipped at once (decision 5). Any unit that has nothing it may do
  when its action starts is skipped the same way.
- **The end:** when the possessed unit dies, the Parasite is free where it stands, its attack, abilities and movement
  back; when the Parasite dies, the unit is free. Neither lets go otherwise.

## Dependencies on the Mummy and Roach plan

None (checked 2026-12-24, again against that plan's open PRs #184, #186 and #187): the grasp uses nothing that plan
builds (a unit an effect creates, an ability replaced, a planning-phase ability aimed at a tile, the decay). It builds on
what `main` has: tethers, on-hit passives, buffs with flags and triggers, the damage pipeline. So it goes in parallel.
Their common ground, settled at merge by whichever PR lands second:
- `BotChecks`' occupation checks: that plan's created units rely on "no two units on one tile"; this plan's pair is its
  one exception (step 1).
- `RandomBot`, `CommandContracts`, `BotStatistics`, the gameplay test blueprint, gameplay-systems.md and CLAUDE.md's doc
  table.
- Scenario numbers: that plan's are I18, H26 and H27; this plan's C14, F21, G9, I19 and K6 on (renumbered if they
  clash).
- The Revelators' starting units: the Mummy from that plan's step 4, the Parasite from this plan's step 4.
- In play they meet only in a Revelators mirror game: a possessed Mummy can't spawn (its abilities are disabled,
  decision 5), and an ability research replaces while it is possessed stays disabled (`Actor.ReplaceAbility` disables a
  replacement on an actor whose abilities are disabled: checked on #187).

## Where things stand

| Piece (data) | State |
|---|---|
| `Parasite` (size 1: 36 health, 1 melee and 1 ranged armour, 12 movement, 14 initiative, 5 vision; Shrivelling Touch 0 melee; Light, Celestial) | Promoted at the Citadel (21 Scraps, 2 Melee, 2 Ranged and 2 Special Weapons, 1 Population, 1 Celestium); its ability is commented out. Drawn with `parasite indexed 1x1.png` |
| `ParalysingGrasp` (`Passive`, `hasButton`; on a melee hit: the tether, then the attack buff, on the unit hit) | Works as a type: on-hit effects are requested before the attack, so the grasp holds before the 0-damage hit lands, and the attack still uses the Parasite's action |
| `ParalysingGraspApplyTetherBehaviour`, `ParalysingGraspApplyAttackBehaviour` (`ApplyBehaviour` on an enemy unit, unless it has that behaviour already) | Work |
| `ParalysingGraspTether` (`Tether` on the possessed unit: its source the Parasite, who applied it; leash 0; shared damage; calculated for the source's pathfinding; no extended selection) | Two gaps. Shared damage reaches an actor only from an entity that isn't one (Pyre's cargo, `Entity.TakesDamageAs`): two actors each keep their own. A follower that occupies space keeps its source from ending a move on it (`Follower.MayEndAt`), so on a leash of 0 the Parasite could never move again. Nothing in the data brings the two together (decision 1) |
| `ParalysingGraspBuff` (`Buff` on the possessed unit: `CanAttackAnyTeam`, `MovementDisabled`, `MustExecuteAttack`; its initial effect puts the self-buff on the Parasite; ends when the Parasite is destroyed: `OriginIsDestroyed`) | The buff, its effect and its trigger work; the three flags do nothing (only `AbilitiesDisabled`, `CannotBeHealed` and `MovesThroughEnemyUnits` have rules). Gets `AbilitiesDisabled` and `BlocksEveryone` (decisions 2, 5) |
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
- **`AbilitiesDisabled`** disables every ability of its actor, passives included: a passive's periodic search is reset
  and its on-hit and other triggers stop (`Passive.SetDisabled`, `Passive.CanBeTriggered`), while what it applied at
  birth stays (the Parasite's population cost); an active ability's activations are cancelled and refunded
  (`ActiveAbility.SetDisabled`). The grasp itself is disabled while it holds, so there is no second grasp.
- **Who can be seized:** any enemy unit. The UEE's Cannon and Vessel are 2×2; in a mirror game the Leader, Gorger and
  Mummy are 2×2 and the Big Bad Bull 3×3.
- **The turn flow** has no way to skip an action or refuse its end: a player ends their actor's action whenever they
  like (`LocalPlayer.CanEndTurn`), and `TurnFlow.RequestEnd` sends one request however often it is asked. The
  initiative order is rolled once, when the action phase starts; only units act in it (no structure has initiative). The
  bot checks expect every actor whose action starts to have an action, and no two units on a tile.
- **`FullyDisabled`** ("Action turn is always skipped") has no rules and is used only by the UEE's machines, whose
  passives are commented out.
- **The bots:** `RandomBot` attacks enemies and sometimes its own units (to check the refusal), maybe moves, then ends; it
  would be refused ending a forced attack. `CommandContracts` treats an attack on an own unit like any attack (it takes
  effect, or the refusal says why).

## Decisions (the user, 2026-12-24)

1. **The grasp brings them together** (agreed): the Parasite leaps onto the unit it seized, onto the tile of its
   footprint closest to where it stood (on that tile's level), spending nothing; the unit stays where it was.
2. **Together, they move and stand as one body** (agreed; rule 8, the pathfinding first): the possessed unit's footprint
   with the Parasite on its spot, kept while they move. On the Parasite's turn the body moves along a path searched for
   its size, at the costs of a unit of its size, passing only where both of them may pass, and ending where it can stand
   (the two aside). Nobody stops on them. Pushed, the two go together whichever was hit, stopped as the body would be;
   when their high ground goes, both drop. The user asked how much of this could be data: only who may pass through them
   (design 1). To confirm: a new flag, `BlocksEveryone` (no unit passes through it, its allies included), on both buffs,
   so no unit passes through any tile of the pair, also a larger possessed unit's tiles the Parasite isn't on.
3. **Shared damage** (agreed): what hurts one hurts the other, each taking it as if hit itself (its armour, its
   attributes for a bonus, its interceptions, its shields), once per hit or damage effect even when both were hit by it
   (an area over their tile, a fall, a doodad's collision). Other on-hit effects stay on the one hit; a kill by it is the
   attacker's. The user asked who is hurt first and how an area hurting both resolves (design 2). To confirm: the one
   the hit reached first, then the other, both decided when the hit lands, so the first one's death doesn't spare the
   second; an area finding both hurts each once, as much as it would without the grasp, and one finding only one of them
   hurts the other through it.
4. **"Considered enemy to all players"** (agreed): what the data gives, with decision 2's flag. No unit passes through
   or stops on them, every player hurts both through whichever of the two is their enemy (decision 3), and the possessed
   unit attacks any team (decision 5); otherwise each stays its own player's (filters, auras, vision, panels).
5. **The possessed unit** (agreed, with the user's additions): its buff also gets `AbilitiesDisabled`, so it uses no
   ability in the planning or the action phase. In its action it may only attack, and only units, of any team, with its
   melee or its ranged attack (never the Parasite on it). While it sees one in either attack's reach and has an attack
   left, its action can't end ("This unit must attack."); with none, its action is skipped. The user asked for the skip
   to be as generic as possible, as it rests on several flags together. To confirm (design 3): any actor whose action
   starts with nothing it may do is skipped, its player's peer ending the action at once; each flag counts through what
   it forbids, so no code looks for a combination of flags.
6. **The Parasite's action** (agreed): it may only move, carrying the possessed unit. Its maximum movement is the
   possessed unit's, copied when the grasp takes hold and given back when it ends; the possessed unit's later changes
   aren't followed (a buff's initial modifications apply once).
7. **The descriptions stay unless a decision changes what they say** (the user). Decisions 3 and 5 do, and the buffs'
   texts left their restrictions unsaid. To confirm (in step 4's data):
   - Paralysing Grasp: "Instead of attacking, Parasite leaps onto the target and attaches to it. Both units occupy the
     same space, block every unit's way and are considered enemy to all players. Parasite can only detach when the
     target is killed. Any damage done to either of them is also done to the other. On its turn, Parasite can only move
     the target, using target's Movement. The target cannot use abilities or move; on its turn, it must attack (melee or
     ranged) any friendly or enemy unit in range, otherwise its turn is skipped."
   - Its tether: "This unit is possessed by Parasite. On Parasite's turn, it moves both units using the movement speed
     that the possessed unit has. Any damage either of them receives is also done to the other."
   - Its buff on the possessed unit: "This unit is possessed by Parasite: it cannot move or use abilities. On its turn,
     it must attack (melee or ranged) a unit in range, friendly or enemy, otherwise its turn is skipped."
   - Its buff on the Parasite: "Parasite has possessed the unit it clings to, gaining its movement speed and the
     ability to move both units on Parasite's turn. It cannot attack or use abilities."
8. **Visuals** (agreed; the user: the Parasite's look must change while it clings, the health bars must read, and each
   unit must be hovered and selected on its own to see its health): to confirm (design 5): where the clinging unit sits
   and its clinging look are visual data; both health bars show while either is hovered or selected; each is hovered by
   its own visible pixels. Icons for the ability and its three behaviours from the concept art's icon sheets, as for
   Unleash the Rage. Screenshots before committing.
9. **The Parasite among the Revelators' starting units** (agreed), from step 4, so the bot games play the grasp.

## Design

### 1. Pathfinding and core: two units on the same tiles (decisions 1, 2, 4)

- **Pathfinding** (rule 8): a follower on a leash of 0 that occupies space stands with its source as one body: the
  larger footprint, the other at its offset on it. `Follower` gains the case: the offset kept at every step (`Follow`),
  both footprints passable at every step for both teams (the source's team's graphs at the body's size, with steps of
  its own as for a passage, `MoverSteps`, keeping those the follower's team could take too), ending where the body can
  stand (`CanStandOn` for its size, both ids aside; `MayEndAt`). `GetAvailablePoints`, `FindPath`, `GetFollowerPoints`
  and `GetPushPath` take it (whichever is pushed, the body goes); reach (`GetPointsInReach`) stays each unit's own.
  Tests in `FollowerTests` and `PushTests`; the complex scenarios drawn with the sheet's legend and given to the user as
  CSV blocks.
- **What of it is data** (explored at the user's request): the body (one footprint, the spot kept, each step passable
  for both, ending where it can stand, pushed and dropped together) is what a leash of 0 between two units that occupy
  space means, so no content would want it otherwise: the type's rule. Who may pass through the pair is a content
  choice. Today it follows from each unit's own rule (it lets only its allies through), so together they block both
  teams, but a larger possessed unit's tiles the Parasite isn't on would still let its allies through. To confirm: a
  modification flag, `BlocksEveryone`, on both grasp buffs. A unit's pass rule reads its own flags
  (`Unit.CanBeMovedThroughAt`, as `Unit.Passage` reads `MovesThroughEnemyUnits` for the mover), and its pathfinding
  entity is updated when its flags change. A unit passing units (Pyre with Phantom Menace) still passes it: a passage
  only adds (architecture.md, "Passages"). The opposite, "every unit passes through it", would be one more flag by the
  same rule, added when content needs it. Not chosen: a tether property for who passes the pair, which would make a
  unit's pass rule depend on the tethers it is in, and wouldn't serve a unit outside a pair.
- **The join** (decision 1): a tether starting farther from its source than its leash brings them within it at once,
  spending nothing, the one coming moving as when dragged. Who comes is the data's: a new `Tether` field (its owner by
  default, as a follower comes to its source; for the grasp its source, onto the owner's tile closest to it). No content
  starts a tether out of its leash today (Pyre's cargo is born on Pyre's tile, the drover hitches next to it). When the
  one coming can't stand there, the tether ends at once.
- **Core:** `TileGrid` lists both on their tiles. `Movement` asks for the body's moves on the Parasite's turn (its path
  shown as the body's), `GameMap.MoveUnit` drags the possessed unit by its offset, `Movement.Push` moves the body, and
  `Destruction` drops both from a high ground that goes, each taking its own fall damage once (decision 3).
- **No chain of followers** (a source drags one follower): a tether calculated for its source's pathfinding doesn't
  take hold of an entity that already follows a source or drags a follower itself (e.g. Pyre with its cargo, in a mirror
  game); the effect applying it is refused. To confirm (open question).
- **`BotChecks`:** "two units on one tile" and "a follower out of its leash" accept exactly a unit and its follower on a
  leash of 0.
- No new game event and no save version bump: the join is part of the effect's execution, the moves are the Parasite's
  `UnitMovedAlongPathEvent`s. The new `Tether` field and flag change `data.json` only.

### 2. Core: shared damage, the stat copy and the flags (decisions 3, 4, 5, 6)

- **Shared damage:** `Tether.SharedDamage` between two actors. `Entity.TakesDamageAs` becomes the actors a hit on an
  entity reaches: itself if it is an actor, and the actors its tethers share damage with, both ways (a doodad's as
  today). Every way damage comes goes through it: attacks (`Combat.Apply`), damage effects (`Damage`, `EffectHost`),
  falls (`Actor.TakeFallDamage`) and collisions (`Collisions`), each actor once per hit or effect (`Damage.Execute`'s
  set, `Collisions`' per move). The attack preview (`Actor.ReceiveAttack` simulated) and an ability's dry run (`DryRun`)
  count both.
- **Who is hurt first** (explored at the user's request; to confirm): a hit reaching the pair hurts the one it reached
  (aimed at, found, fallen on) first, then the other, each through its whole pipeline (resolved against its attributes,
  its interceptions, its armour, its shields, then its health). Both are decided when the hit lands, so the first one's
  death doesn't spare the second: the grasp ending with it (the tether goes with its source, a buff with its origin)
  changes nothing for that hit. When both die, they are destroyed in that order, and what dying sets off follows it (the
  possessed unit dying first, the Parasite's self-buff ends before the Parasite dies too), the same on every peer.
  Nothing is split, and neither shields the other.
- **Areas** (explored at the user's request; to confirm): a search finding both hurts each once. The first found is
  hurt, its share reaches the other, and when the search comes to the other it was hurt by that effect already
  (`Damage.Execute`'s set). So an area hurts each of them exactly as much as it would without the grasp. A search finding
  only one of them by its filters (the Parasite's player's enemy-only blast finds only the possessed unit) hurts the
  other through it (decision 4). An amount scaled by the target's stats (e.g. its missing health) is resolved for each
  against itself; damage over time on one of them (a decaying Roach possessed in a mirror game) is shared like any.
- **The stat copy:** `StatCopyModification` resolves `CopyFrom` from the buff's chain (`Source`: who applied it;
  `Origin`; `Self`) and applies its `Change` with that entity's stat (its maximum for `SetMax`) plus
  `AdditionalAmount`, restored when the buff ends (`RestoreChangesOnEnd`). The applier and restorer get the entity to
  copy from.
- **The flags,** re-evaluated on every flag change as `AbilitiesDisabled` is, their meaning in their data summaries:
  `CannotAttack`: no attack actions; `MovementDisabled`: no move (`ActionEconomy.Config.MovementAllowed`);
  `CanAttackAnyTeam`: its attacks may target any team (`Combat.ValidateAttack`, as if same-team combat were allowed for
  it); `BlocksEveryone`: design 1. `AbilitiesDisabled` has its rules already (see "Where things stand").

### 3. Core: the forced attack and the skipped action (decision 5)

- **The forced attack** (`MustExecuteAttack`): while the actor in action has the flag, it may attack only units, and
  `LocalPlayer.CanEndTurn` refuses while it has a legal attack: with its melee or its ranged attack (whichever it has
  and its action economy still allows), on a unit in that attack's reach (melee along paths, ranged by distance:
  `Unit.GetAttackTargetTiles`), one its rules let it target (`Combat.ValidateAttack`: any team with
  `CanAttackAnyTeam`, none with `CannotAttack`), that its player sees. Its moves and abilities are refused by their own
  flags (`MovementDisabled`, `AbilitiesDisabled`), not by this one.
- **The skip, generic** (to confirm): when an action starts (`WhenInitiativeActionStarted`), the core asks what the
  actor may do: a move (its action economy allows one, and it has somewhere to go), an attack (a legal target for its
  melee or its ranged attack, as above, for any actor), an ability (an action-phase ability it may use now: not
  disabled, off cooldown, researched; whether a target exists isn't searched). With nothing, its player's peer ends the
  action at once, as "Next" does (`TurnFlow.RequestEnd`; never while a save loads, whose events hold the request; AI
  seats in their own games). Each flag counts through what it forbids, so no code looks for a combination: the possessed
  unit is skipped because it has no move, no ability and no legal attack. The same skips any unit that can do nothing
  when its action starts (boxed in, nothing in reach, no ability ready), which waits for "Next" today. The UEE's
  machines would get `FullyDisabled`'s "always skipped" from it once that flag's rules exist. Alternative: the same
  question after every command too, ending any action once nothing is left in it (less clicking for every unit, but
  every unit's action would end by itself once spent).
- No new game event and no save version bump: the end is an `ActionEndedRequestEvent` as today.

### 4. Bots and checks

- `RandomBot.Act`: an actor that must attack attacks one of its legal targets (melee or ranged, any team), then ends; an
  actor whose action the core skipped isn't acted for. No new ability type, command or weight.
- `CommandContracts`: the grasp (an accepted melee attack whose on-hit effects seized: the two on the prey's tiles,
  tethered); ending an action that must attack is refused with its reason; a skipped action ends on every peer; a
  possessed unit's attack on its own player's unit takes effect.
- `BotChecks`: the pair (design 1); "the actor whose action starts has no actions" becomes: such an action is skipped.
- `BotStatistics`: grasps and skipped actions counted per game, so the report shows the bots meet them.

### 5. Engine and visual data (decision 8)

- **Where the clinging unit sits** (to confirm): visual data on the tether's `BehaviourVisual`, as a `Link`'s ends are:
  a pixel of the one that came onto the other, placed on a pixel of the other's sprite, each mirrored with its sprite.
  The one that came is drawn in front of the other.
- **Its look while it clings** (to confirm): a `Mark` may also replace its entity's look while the behaviour lasts (a
  new field beside its tint and overlay), so the Parasite's self-buff gives it a clinging look: a new sprite from the
  concept art (visual-identity.md), shown before committing.
- **Health bars:** each actor's bars stay over its own sprite, so the clinging one's sit above the other's. While either
  of the two is hovered or selected, both show their bars (today an actor shows its bars only while it is outlined), so
  the pair's health reads at a glance.
- **Hovering and selecting each one:** hovering takes the top sprite under the cursor by its opaque pixels
  (`EntityRenderer.ContainsSpriteAt`), so the clinging look and its place must leave enough of the other unit to point
  at. The hovering panel shows the one hovered, with its health and buffs; a click selects it. If a look leaves too
  little: clicking the selected one again selects the other on its tiles.
- **The possessed unit's action:** only its attack offered, "Next" refused with the reason
  (`ClientState.RaiseValidationError`), a skipped action shown starting and ending.
- Each looked at in the game (`/look-at-the-game`), screenshots shown before committing.

### What still works when only the data changes (rule 6)

Any unit seizing any unit of any size, larger or smaller than itself, on either level, through any effect applying a
tether on a leash of 0; any tether starting out of its leash, by its data's choice of who comes; shared damage on any
tether between two actors (and between an actor and a doodad, as now); any stat copied from the source, the origin or
itself, by any change; the five flags on any buff of any actor; the skip for any actor that has nothing it may do,
whatever its flags or its place; any behaviour's look and any tether's clinging place. No code names content or uses its
numbers. Not implemented, with no content needing it: chains of followers, a stat copy following its source's later
changes, letting go (the data has no way to), a flag letting every unit pass through.

Considered and not chosen:
- **A team of its own for the pair** (enemy to all for movement and targeting alike): a team needs graphs of its own
  (memory and start-up time per team), and the flag and the shared damage give what the data asks.
- **The possessed unit moving the pair on its own turn:** the data gives the moves to the Parasite (its copied
  movement, the tether calculated for its pathfinding).
- **A teleport effect for the leap:** a teleport lands on a tile, which an on-hit effect's chain doesn't carry, and
  never onto a unit; the tether, which knows both, brings them together.
- **Skipping by the grasp's flags** (`MustExecuteAttack` without a legal target): code reading a combination of flags;
  asking what the actor may do covers it and every other way of having nothing to do.

## Steps (one PR each)

1. **Two units on the same tiles** (pathfinding, data types, core, runner, bots, engine, visual data types). Design 1
   and design 5's looks; decisions 1, 2, 8.
   - Pathfinding: the leash-0 follower that occupies space, with its tests; the new scenarios' grids as CSV blocks for
     the user's sheet.
   - Data types: the tether's field for who comes and the `BlocksEveryone` flag; visual data types: the clinging place
     on a tether's visual and a `Mark`'s look; `data.json` and `visual.json` regenerated (no content uses them yet).
   - Gameplay test blueprint: the leech (1×1, faction A), whose melee touch seizes an enemy unit through a passive's
     on-hit tether (leash 0, shared damage, the leech coming) and buffs blocking everyone; a 2×2 unit for faction B to
     be seized.
   - Scenarios (F, from F21): the leech on its prey's tile next to where it stood, the same on every peer, its attack
     used; the body moving on the leech's turn (a 1×1 and a 2×2 prey, the leech keeping its spot), past no unit, ending
     only where it can stand; no unit passing or stopping on any of its tiles, its allies' neither, while a unit passing
     units still passes; pushed together whichever is hit; onto high ground and dropped together; a prey already
     seized not seized again; a save continued with a pair.
   - Core tests: the join onto a larger prey's closest tile and onto another level; a tether refused on an entity that
     follows or drags.
   - Engine: the pair drawn (the clinging place and look), both health bars, each one hovered and selected on its own,
     moving together (looked at with throwaway data: a Parasite with its grasp among the starting units).

   *Verify:* the pathfinding tests, pure .NET tests, the bot report (no pair in the real content yet), the smoke test.
2. **Shared damage, the copied movement and the flags** (core, runner, engine). Design 2; decisions 3 to 6.
   - Gameplay test blueprint: the leech's buffs as the grasp's (on the prey `CanAttackAnyTeam`, `MovementDisabled`,
     `AbilitiesDisabled` and `MustExecuteAttack`, the last inert until step 3; on the leech `AbilitiesDisabled`,
     `CannotAttack` and its prey's movement), ending as theirs do.
   - Scenarios (G from G9, I from I19): a hit on either hurts both, the one hit first, each through its own armour,
     once (an attack, an area over both, a fall, a collision), as previewed; the second still hurt when the first dies
     of it, both dying in that order; an enemy-only area finding only the prey hurting the leech through it; a kill by
     shared damage; the leech can't attack or use abilities and moves with its prey's movement, given back when the prey
     dies; the prey can't move or use abilities in either phase (what it was working on cancelled and refunded) and
     attacks its own player's units; each free when the other dies, the leech where it stands.
   - Core tests: the stat copy's changes and locations; a flag set by two buffs stays until both end.
   - Engine: both health bars falling, the previews, the panels (looked at).

   *Verify:* pure .NET tests, the bot report, the smoke test.
3. **The forced attack and the skipped action** (core, runner, bots, engine). Designs 3 and 4; decision 5.
   - Scenarios (C from C14, K from K6): the prey's action can't end while it sees a unit in the reach of its melee or of
     its ranged attack (a melee prey and a ranged one), and ends after its attack; skipped at once without one, on every
     peer (what happens at its action's start happens); any unit with nothing it may do skipped the same way (boxed in,
     nothing in reach), one with an ability ready not skipped; an AI seat's prey skipped; a save continued past a
     skipped action (the end not requested twice).
   - Bots: `RandomBot`'s forced attack, the contracts, the checks and the statistics (design 4).
   - Engine: the prey's action in the game (looked at).

   *Verify:* pure .NET tests, the bot report, the smoke test.
4. **The Parasite playable** (data, visual data, smoke save, bots). Decisions 7 to 9.
   - Data: Paralysing Grasp on the Parasite; `AbilitiesDisabled` joining the possessed unit's buff, `BlocksEveryone` on
     both buffs, the tether's field set to the Parasite coming; the four descriptions (decision 7); the Parasite among
     the Revelators' starting units; `data.json` regenerated.
   - Visual data: the four icons, the clinging look and place; `visual.json` regenerated; seen in the game.
   - Smoke save `parasite.save`, scripted on the real content so that the ability and its three behaviours are in it: a
     Parasite seizing a UEE unit and moving it, the possessed unit forced to attack (its own player's unit too) and
     skipped, shared damage, the possessed unit killed and the Parasite free.
   - Bots: the grasp in play (its contract, the forced attacks, the skipped actions).

   *Verify:* the bot report, the smoke test.
   *Verify in game:* written with the step: the Revelators against a second client (UEE), the grasp, both turns, shared
   damage, hovering and selecting each, both ends, save and load.
5. **Clean-up** (always last, `/implementation-plan`): what lasts into gameplay-systems.md (shared damage and its order,
   the join, the flags, the stat copy, the decided rules), architecture.md (two units on the same tiles under "Movement
   and occupation", the skipped action under "Turn and phase flow", the clinging look under "Client composition") and
   testing.md (the blueprint's leech); delete this plan and its references; trim the context files.

The steps go in order: step 2's buffs ride on step 1's pair, step 3 needs step 2's flags, step 4 needs all three; step
5 is last.

## Open questions

- **A unit that drags something, or is dragged** (Pyre and its cargo, in a mirror game): proposed: not seized (design
  1: chains of followers aren't searched). Alternative: chains of followers, a pathfinding design of its own.

## Later (not in this plan)

- Letting go before the possessed unit dies (the data has no way to).
- A stat copy that follows its source's later changes.
- A flag letting every unit pass through a unit, when content needs one.
