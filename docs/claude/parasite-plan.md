# Plan: the Parasite's Paralysing Grasp (`AbilityId.Parasite`): a unit possessing another

Status: **proposed (2026-12-24), waiting for the user's decisions. Independent of the Mummy and Roach plan (see
"Dependencies"), so it goes in parallel with it.**

## Goal

The Revelators' Parasite (1×1) gets Paralysing Grasp: its melee touch (0 damage) seizes an enemy unit instead of hurting
it. From then on the two stand on the same tiles and share damage. On its turn the Parasite moves them both at the
possessed unit's speed and does nothing else; on its own turn the possessed unit can only attack a unit in its reach, of
any team, and its turn is skipped when there is none. It lasts until one of them dies. It brings the first two units on
the same tiles, the first damage shared by two actors, the first stat copied from another entity and the first rules for
four of the data's flags (`CannotAttack`, `MovementDisabled`, `CanAttackAnyTeam`, `MustExecuteAttack`). Built generic:
any unit seizing any unit of any size (the real content's go up to the Big Bad Bull's 3×3), any tether keeping two units
together or sharing damage between two actors, the flags and the stat copy on any buff.

Done when, on every peer, in saves and replays, played by the bots, covered by runner scenarios:
- **The grasp:** the Parasite's melee attack on an enemy unit (0 damage) seizes it: the Parasite leaps onto it
  (decision 1), spending nothing, and its attack is used. A unit already seized isn't seized again (the attack is made,
  for nothing).
- **Together:** the two stand on the possessed unit's tiles; nobody passes through or stops on them; pushed, they go
  together; when the high ground goes from under them, both drop (decision 2).
- **Shared damage:** a hit on either hurts both, each as if hit itself, once per hit even when both were hit; previews
  show both (decision 3).
- **The Parasite's turn:** it can only move, carrying the possessed unit, with the possessed unit's maximum movement
  (decision 6).
- **The possessed unit's turn:** no move, no ability; while a unit of any team is in its reach (its own included, never
  the Parasite on it), it must attack one before its action can end; with none, its action is skipped at once
  (decision 5).
- **The end:** when the possessed unit dies, the Parasite is free where it stands, its attack, abilities and movement
  back; when the Parasite dies, the unit is free. Neither lets go otherwise.

## Dependencies on the Mummy and Roach plan

None (checked 2026-12-24): the grasp uses nothing that plan builds (a unit an effect creates, an ability replaced, a
planning-phase ability aimed at a tile, the decay). It builds on what `main` has: tethers, on-hit passives, buffs with
flags and triggers, the damage pipeline. So it starts now, in parallel. Their common ground, settled at merge by
whichever PR lands second:
- `BotChecks`' occupation checks: that plan's created units rely on "no two units on one tile"; this plan's pair is its
  one exception (step 1).
- `RandomBot`, `CommandContracts`, `BotStatistics`, the gameplay test blueprint, gameplay-systems.md and CLAUDE.md's doc
  table.
- Scenario numbers: that plan's are I18 and H26 on; this plan's C14, F21, G9, I19 and K6 on (renumbered if they clash).
- The Revelators' starting units: the Mummy from that plan's step 4, the Parasite from this plan's step 4.
- In play they meet only in a Revelators mirror game: a possessed Mummy still plans its spawns (decision 5 keeps
  planning-phase abilities), and spawning, it sits out the action phase as anyone does.

## Where things stand

| Piece (data) | State |
|---|---|
| `Parasite` (size 1: 36 health, 1 melee and 1 ranged armour, 12 movement, 14 initiative, 5 vision; Shrivelling Touch 0 melee; Light, Celestial) | Promoted at the Citadel (21 Scraps, 2 Melee, 2 Ranged and 2 Special Weapons, 1 Population, 1 Celestium); its ability is commented out. Drawn with `parasite indexed 1x1.png` |
| `ParalysingGrasp` (`Passive`, `hasButton`; on a melee hit: the tether, then the attack buff, on the unit hit) | Works as a type: on-hit effects are requested before the attack, so the grasp holds before the 0-damage hit lands, and the attack still uses the Parasite's action |
| `ParalysingGraspApplyTetherBehaviour`, `ParalysingGraspApplyAttackBehaviour` (`ApplyBehaviour` on an enemy unit, unless it has that behaviour already) | Work |
| `ParalysingGraspTether` (`Tether` on the possessed unit: its source the Parasite, who applied it; leash 0; shared damage; calculated for the source's pathfinding; no extended selection) | Two gaps. Shared damage reaches an actor only from an entity that isn't one (Pyre's cargo, `Entity.TakesDamageAs`): two actors each keep their own. A follower that occupies space keeps its source from ending a move on it (`Follower.MayEndAt`), so on a leash of 0 the Parasite could never move again. Nothing in the data brings the two together (decision 1) |
| `ParalysingGraspBuff` (`Buff` on the possessed unit: `CanAttackAnyTeam`, `MovementDisabled`, `MustExecuteAttack`; its initial effect puts the self-buff on the Parasite; ends when the Parasite is destroyed: `OriginIsDestroyed`) | The buff, its effect and its trigger work; the three flags do nothing (only `AbilitiesDisabled`, `CannotBeHealed` and `MovesThroughEnemyUnits` have rules) |
| `ParalysingGraspSelfBuff` (`Buff` on the Parasite: `AbilitiesDisabled`, `CannotAttack`; `StatCopyModification`: its maximum movement set to the possessed unit's; ends when the possessed unit is destroyed: `SourceIsDestroyed`) | `AbilitiesDisabled` and the trigger work; `CannotAttack` does nothing, and the stat copy is skipped (`ModificationApplier.Visit(StatCopyModification)` is empty) |
| Visuals | The ability and its three behaviours are `Icon.Placeholder` |

- The design document has nothing on the Parasite, and the Trello board's "Content: Parasite abilities" card has no
  description (read 2026-12-24): the data's descriptions and the decisions below are the rule. The description says more
  than the data in two places: "considered enemy to all players" (no flag lets a player's units attack their own;
  decision 4) and "Both units occupy the same space" (nothing moves one onto the other; decision 1).
- **The data's chain resolves as intended** (checked against the core): the tether's source and the attack buff's
  origin are the Parasite; a buff's initial effects are initiated by its owner, so the self-buff's source is the
  possessed unit: the movement is copied from it, and the self-buff ends with it.
- **Nearest concepts today:** Pyre's cargo, a doodad on a leash of 1 that stands for Pyre and shares its damage, and the
  blueprint's drover hitching its own unit on a leash of 1 (F17). A follower on a leash of 0 is tested only when it
  doesn't occupy space.
- **Disabling a passive** only resets its periodic search (`Passive.SetDisabled`): the Parasite's population cost (an
  on-birth behaviour) stays while its abilities are disabled. The grasp itself is disabled while it holds, so there is no
  second grasp.
- **Who can be seized:** any enemy unit. The UEE's Cannon and Vessel are 2×2; in a mirror game the Leader, Gorger and
  Mummy are 2×2 and the Big Bad Bull 3×3.
- **The turn flow** has no way to skip an action or refuse its end: a player ends their actor's action whenever they
  like (`LocalPlayer.CanEndTurn`). The initiative order is rolled once, when the action phase starts. The bot checks
  expect every actor whose action starts to have an action, and no two units on a tile.
- **The bots:** `RandomBot` attacks enemies and sometimes its own units (to check the refusal), maybe moves, then ends; it
  would be refused ending a forced attack. `CommandContracts` treats an attack on an own unit like any attack (it takes
  effect, or the refusal says why).

## Decisions (proposed; for the user)

1. **The grasp brings them together:** proposed: the Parasite leaps onto the unit it seized, onto the tile of its
   footprint closest to where it stood (on that tile's level), spending nothing; the unit stays where it was.
   Alternative: the unit is pulled onto the Parasite's tile (as a follower comes to its source), which moves it and
   needs room for a larger one.
2. **Together, they move and stand as one body** (rule 8, the pathfinding first): proposed: the possessed unit's
   footprint with the Parasite on its spot, kept while they move. On the Parasite's turn the body moves along a path
   searched for its size, at the costs of a unit of its size, passing only where both of them may pass (so past no unit:
   each blocks the other's team), and ending where it can stand (the two aside). Nobody passes through or stops on them.
   Pushed, the two go together whichever was hit, stopped as the body would be; when their high ground goes, both drop.
   Alternative: the leash of 0 as `Follower` defines it (the possessed unit stays while it overlaps the Parasite), which
   lets a Parasite walk across a larger unit without moving it.
3. **Shared damage** (the data: "any damage done to either … is also done to the other one"): proposed: what hurts one
   hurts the other, each taking it as if hit itself (its armour, its attributes for a bonus, its interceptions, its
   shields), once per hit or damage effect even when both were hit by it (an area over their tile, a fall, a doodad's
   collision). Other on-hit effects stay on the one hit; a kill by it is the attacker's. Alternative: the other takes
   the damage the one hit took, after that one's armour, as pure damage.
4. **"Considered enemy to all players":** proposed: what the data gives. Nobody passes through or stops on them
   (decision 2), every player hurts both through whichever of the two is their enemy (decision 3), and the possessed unit
   attacks any team (decision 5); otherwise each stays its own player's (filters, auras, vision, panels). Alternative: a
   new flag on both buffs making each a target of its own player's units too.
5. **The possessed unit's action** (`MustExecuteAttack`, `MovementDisabled`, `CanAttackAnyTeam`): proposed: in its
   action it may only attack, and only units, of any team (never the Parasite on it). While it sees one in its reach and
   has an attack left, its action can't end ("This unit must attack."); with none, its action starts as usual (what
   happens at an action's start happens) and its player's peer ends it at once, as "Next" would. Its planning-phase
   abilities stay: it can build or research, and planning an action-taking one, it sits out the action phase like
   anyone. Alternative: left out of the initiative order when the action phase starts without a target (the order is
   rolled once, so a target arriving later would be missed).
6. **The Parasite's action** (`CannotAttack`, `AbilitiesDisabled`, the stat copy): proposed: it may only move, carrying
   the possessed unit. Its maximum movement is the possessed unit's, copied when the grasp takes hold and given back when
   it ends; the possessed unit's later changes aren't followed (a buff's initial modifications apply once).
7. **The descriptions and numbers stay** (proposed): the 0-damage touch, the Parasite's stats and cost.
8. **Visuals:** proposed: the Parasite drawn clinging over the possessed unit at its spot, raised so that both show
   (screenshots before committing); both health bars; whichever sprite is under the cursor is hovered, selected or aimed
   at. Icons for the ability and its three behaviours from the concept art's icon sheets, as for Unleash the Rage, shown
   before committing.
9. **The Parasite among the Revelators' starting units** (proposed), from step 4, so the bot games play the grasp.

## Design

### 1. Pathfinding and core: two units on the same tiles (decisions 1, 2)

- **Pathfinding** (rule 8): a follower on a leash of 0 that occupies space stands with its source as one body: the
  larger footprint, the other at its offset on it. `Follower` gains the case: the offset kept at every step (`Follow`),
  both footprints passable at every step for both teams (the source's team's graphs at the body's size, with steps of
  its own as for a passage, `MoverSteps`, keeping those the follower's team could take too), ending where the body can
  stand (`CanStandOn` for its size, both ids aside; `MayEndAt`). `GetAvailablePoints`, `FindPath`, `GetFollowerPoints`
  and `GetPushPath` take it (whichever is pushed, the body goes); reach (`GetPointsInReach`) stays each unit's own.
  Tests in `FollowerTests` and `PushTests`; the complex scenarios drawn with the sheet's legend and given to the user as
  CSV blocks.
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
  `UnitMovedAlongPathEvent`s. The new `Tether` field changes `data.json` only.

### 2. Core: shared damage, the stat copy and three flags (decisions 3, 4, 6)

- **Shared damage:** `Tether.SharedDamage` between two actors. `Entity.TakesDamageAs` becomes the actors a hit on an
  entity reaches: itself if it is an actor, and the actors its tethers share damage with, both ways (a doodad's as
  today). Every way damage comes goes through it: attacks (`Combat.Apply`), damage effects (`Damage`, `EffectHost`),
  falls (`Actor.TakeFallDamage`) and collisions (`Collisions`), each actor once per hit or effect (`Damage.Execute`'s
  set, `Collisions`' per move). The attack preview (`Actor.ReceiveAttack` simulated) and an ability's dry run (`DryRun`)
  count both.
- **The stat copy:** `StatCopyModification` resolves `CopyFrom` from the buff's chain (`Source`: who applied it;
  `Origin`; `Self`) and applies its `Change` with that entity's stat (its maximum for `SetMax`) plus
  `AdditionalAmount`, restored when the buff ends (`RestoreChangesOnEnd`). The applier and restorer get the entity to
  copy from.
- **The flags,** re-evaluated on every flag change as `AbilitiesDisabled` is, their meaning in their data summaries:
  `CannotAttack`: no attack actions; `MovementDisabled`: no move (`ActionEconomy.Config.MovementAllowed`);
  `CanAttackAnyTeam`: its attacks may target any team (`Combat.ValidateAttack`, as if same-team combat were allowed for
  it).

### 3. Core: the forced attack (`MustExecuteAttack`, decision 5)

- While the actor in action has the flag, its move and action-phase abilities are refused, it may attack only units,
  and `LocalPlayer.CanEndTurn` refuses while it has a legal attack (a unit in its reach that its player sees and it may
  target, with an attack action left).
- **The skip:** when its action starts (`WhenInitiativeActionStarted`) without a legal attack, its player's peer ends it
  at once: the core requests the end as "Next" does, never while a save loads (its events hold the request); AI seats do
  the same in their own games.
- No new game event and no save version bump: the end is an `ActionEndedRequestEvent` as today.

### 4. Bots and checks

- `RandomBot.Act`: an actor that must attack attacks one of its legal targets (any team), then ends; it tries no move or
  ability then. No new ability type, command or weight.
- `CommandContracts`: the grasp (an accepted melee attack whose on-hit effects seized: the two on the prey's tiles,
  tethered); ending an action that must attack is refused with its reason; a skipped action ends on every peer; a
  possessed unit's attack on its own player's unit takes effect.
- `BotChecks`: the pair (design 1); "the actor whose action starts has no actions" accepts a skipped possessed unit.
- `BotStatistics`: grasps and skipped actions counted per game, so the report shows the bots meet them.

### 5. Engine and visuals (decision 8)

- The pair: the Parasite drawn over the possessed unit at its spot, raised and sorted above it, both health bars shown,
  moving in step (a dragged entity already moves in step with what drags it); hovered by sprite, so either can be
  selected or aimed at.
- The possessed unit's action: only its attack offered, "Next" refused with the reason
  (`ClientState.RaiseValidationError`), a skipped action shown starting and ending.
- The panels: each one's buff; the Parasite's copied movement.
- Each looked at in the game (`/look-at-the-game`).

### What still works when only the data changes (rule 6)

Any unit seizing any unit of any size, larger or smaller than itself, on either level, through any effect applying a
tether on a leash of 0; any tether starting out of its leash, by its data's choice of who comes; shared damage on any
tether between two actors (and between an actor and a doodad, as now); any stat copied from the source, the origin or
itself, by any change; the four flags on any buff of any actor. No code names content or uses its numbers. Not
implemented, with no content needing it: chains of followers, a stat copy following its source's later changes, letting
go (the data has no way to).

Considered and not chosen:
- **A team of its own for the pair** (enemy to all for movement and targeting alike): a team needs graphs of its own
  (memory and start-up time per team), and each unit already blocks the other's team.
- **The possessed unit moving the pair on its own turn:** the data gives the moves to the Parasite (its copied
  movement, the tether calculated for its pathfinding).
- **A teleport effect for the leap:** a teleport lands on a tile, which an on-hit effect's chain doesn't carry, and
  never onto a unit; the tether, which knows both, brings them together.

## Steps (one PR each)

1. **Two units on the same tiles** (pathfinding, data type, core, runner, bots, engine). Design 1; decisions 1, 2 and
   8's looks.
   - Pathfinding: the leash-0 follower that occupies space, with its tests; the new scenarios' grids as CSV blocks for
     the user's sheet.
   - Data type: the tether's field for who comes (design 1); `data.json` regenerated (no content uses it yet).
   - Gameplay test blueprint: the leech (1×1, faction A), whose melee touch seizes an enemy unit through a passive's
     on-hit tether (leash 0, shared damage, the leech coming); a 2×2 unit for faction B to be seized.
   - Scenarios (F, from F21): the leech on its prey's tile next to where it stood, the same on every peer, its attack
     used; the body moving on the leech's turn (a 1×1 and a 2×2 prey, the leech keeping its spot), past no unit, ending
     only where it can stand; nobody passing or stopping on it; pushed together whichever is hit; onto high ground and
     dropped together; a prey already seized not seized again; a save continued with a pair.
   - Core tests: the join onto a larger prey's closest tile and onto another level; a tether refused on an entity that
     follows or drags.
   - Engine: the pair drawn, hovered, selected and moving together (looked at with throwaway data: a Parasite with its
     grasp among the starting units).

   *Verify:* the pathfinding tests, pure .NET tests, the bot report (no pair in the real content yet), the smoke test.
2. **Shared damage, the copied movement and the flags** (core, runner, engine). Design 2; decisions 3, 4, 6.
   - Gameplay test blueprint: the leech's buffs as the grasp's (on the prey `CanAttackAnyTeam`, `MovementDisabled` and
     `MustExecuteAttack`, inert until step 3; on the leech `AbilitiesDisabled`, `CannotAttack` and its prey's
     movement), ending as theirs do.
   - Scenarios (G from G9, I from I19): a hit on either hurts both, each through its own armour, once (an attack, an
     area over both, a fall, a collision), as previewed; a kill by shared damage; the leech can't attack or use
     abilities and moves with its prey's movement, given back when the prey dies; the prey can't move and attacks its own
     player's units; each free when the other dies, the leech where it stands.
   - Core tests: the stat copy's changes and locations; a flag set by two buffs stays until both end.
   - Engine: both health bars, the previews, the panels (looked at).

   *Verify:* pure .NET tests, the bot report, the smoke test.
3. **The forced attack** (core, runner, bots, engine). Designs 3 and 4; decision 5.
   - Scenarios (C from C14, K from K6): the prey's action can't end while it sees a unit in its reach, and ends after
     its attack; skipped at once without one, on every peer (what happens at its action's start happens); its
     planning-phase ability still planned and executed; an AI seat's prey skipped the same way; a save continued past a
     skipped action (the end not requested twice).
   - Bots: `RandomBot`'s forced attack, the contracts, the checks and the statistics (design 4).
   - Engine: the prey's action in the game (looked at).

   *Verify:* pure .NET tests, the bot report, the smoke test.
4. **The Parasite playable** (data, visual data, smoke save, bots). Decisions 7 to 9.
   - Data: Paralysing Grasp on the Parasite, its tether's field set to the Parasite coming, the Parasite among the
     Revelators' starting units; `data.json` regenerated.
   - Visual data: the four icons and the clinging look; `visual.json` regenerated; seen in the game.
   - Smoke save `parasite.save`, scripted on the real content so that the ability and its three behaviours are in it: a
     Parasite seizing a UEE unit and moving it, the possessed unit forced to attack (its own player's unit too) and
     skipped, shared damage, the possessed unit killed and the Parasite free.
   - Bots: the grasp in play (its contract, the forced attacks, the skipped actions).

   *Verify:* the bot report, the smoke test.
   *Verify in game:* written with the step: the Revelators against a second client (UEE), the grasp, both turns, shared
   damage, both ends, save and load.
5. **Hard-coded solutions review** (always before the clean-up, `/implementation-plan`): the whole change of steps 1
   to 4 read against rule 6, each finding made data-driven or named as a shortcut with the user.
6. **Clean-up** (always last, `/implementation-plan`): what lasts into gameplay-systems.md (shared damage, the join,
   the flags, the stat copy, the decided rules), architecture.md (two units on the same tiles under "Movement and
   occupation", the forced attack and its skip under "Turn and phase flow") and testing.md (the blueprint's leech);
   delete this plan and its references; trim the context files.

The steps go in order: step 2's buffs ride on step 1's pair, step 3 needs step 2's flags, step 4 needs all three; steps
5 and 6 are last.

## Open questions

- **A unit that drags something, or is dragged** (Pyre and its cargo, in a mirror game): proposed: not seized (design
  1: chains of followers aren't searched). Alternative: chains of followers, a pathfinding design of its own.

## Later (not in this plan)

- Letting go before the possessed unit dies (the data has no way to).
- A stat copy that follows its source's later changes.
