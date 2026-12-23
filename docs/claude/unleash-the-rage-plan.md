# Plan: Big Bad Bull's Unleash the Rage (`AbilityId.BigBadBull.UnleashTheRage`): pushing units

Status: **decided (the user, 2026-12-23: decisions 3, 4, 7, 8 and 9; the others as proposed); steps 1 (#174), 2 (#175),
3 (#176) and 4 in review, built on the Phantom Menace PRs (#171, #172); next is step 5, the clean-up.**

## Goal

The Revelators' Big Bad Bull gets Unleash the Rage: its player picks one of the Bull's four sides, every unit next to
that side takes the Bull's melee damage and is pushed one tile farther, and a unit that can't be pushed there takes 5
Melee Damage more. The ability was written for a 2×2 Bull (its data still says "any two adjacent units", and its
target area is the eight tiles along a 2×2's sides); the Bull is 3×3 now, so a side is three tiles wide and the data
is adjusted to that. It brings the first `Force` effect (a push) and a damage preview for aimed abilities, built
generic: any distance, any source of the direction, pushed units of any size, what they drag, the doodads they enter.

Done when, on every peer, in saves and replays, played by the bots, covered by pathfinding tests and runner scenarios:
- the target area is the twelve tiles along the Bull's sides (three a side, no corners); aiming at any tile of a side
  picks that side, and the preview shows the side and whom it would hit;
- every unit of any player with a tile on that side takes the Bull's melee damage (Hardened Antlers: 8, 14 against a
  Giant) once and, when it survives it, is pushed one tile straight away from the Bull, whole whatever its size,
  spending none of its movement; Pyre's cargo is pushed like a unit, Pyre taking the damage;
- a unit that can't be pushed there (decision 2) stays and takes 5 Melee Damage more, once;
- a pushed unit drags what is tethered to it, enters the doodads on its way (Pyre's flames, Wondrous Goo), sees from
  where it lands, and what moved leaves its trail;
- while aiming, each actor the ability would damage shows the damage it would take, which is what the execution then
  does.

## Where things stand

| Piece (data) | State |
|---|---|
| `BigBadBull` (size 3: 40 health, 1 melee armour, 9 movement, 25 initiative; Hardened Antlers 8 melee at 1, +6 against Giants; Giant, Biological) | Promoted at the Citadel (Promote Goons); the ability is commented out on it |
| `UnleashTheRage` (`Target`, action phase, cooldown until the end of the next action phase) | Its target area, a `Custom` of four 2-tile areas, is a 2×2's sides: on the 3×3 Bull the top and left areas miss their side's third tile, and the right and bottom ones lie inside the Bull. Its description says "any two adjacent units" |
| `UnleashTheRageSearch` (`Search` at the targeted `Point`, `Line(length: 1)`, low ground only, units of every player; effects: the damage, the force) | A line at a point is laid from the point as from a 1×1 entity in the default rotation (`ShapeExtensions`): it finds the targeted tile and the one right of it, whatever side was aimed at. Laid from an entity, a `Line` goes along the entity's rotation, as wide as the entity, and includes the entity's own tiles unless `IgnoreLength` is 0 (it would find the Bull) |
| `UnleashTheRageDamage` (`Damage`, `OverrideMelee`) | Works: sized by the initiator's melee attack against the target's attributes, then interception and armour once |
| `UnleashTheRageForce` (`Force`: from `Origin`, amount 1, on collision `UnleashTheRageForceDamage`) | No core class: `EffectChain.CreateEffect` has no case for it, so the chain gets a null effect and throws when the search runs it. Enabling the ability as it is would break at its first execution (activation validates only the search) |
| `UnleashTheRageForceDamage` (`Damage`, 5 Melee) | Works |
| Damage preview | Only for an attack: `EntityOverlay` shows "-N" over the one entity aimed at (red when lethal), from the core's `Actor.ReceiveAttack` as a simulation. Aimed abilities show none |
| Visuals | The Bull's sprite, `big bad bull indexed 2x2.png` (33×28 px), drawn for a 2×2, stays (decision 8). The ability's icon is `Icon.Placeholder`, without a preview |

- The design document has nothing on the Bull (read 2026-12-23): the data's description and the decisions below are the
  rule.
- Nothing else in the content uses `Force` or `Line`.
- The Bull is the only 3×3 unit (the pathfinding has graphs up to size 3); no bot game or scenario has played one yet.
- What a push can reuse: a unit's move is made in parts (`Movement.Apply`: doodads acting on entering act, a unit one
  destroys stops there, what is tethered is dragged, the tiles left are reported after the move); `Teleport` moves a
  unit spending nothing (`GameMap.TeleportUnit`); `ShowDragged` slides any entity drawn as a sprite.
- A search hurts each actor once per damage effect (`Search.ExecuteOn`), also when it found the actor and a doodad
  sharing its damage, but not through the effects its effects run (a push's collision effects would hurt again).
- The Phantom Menace plan (decided, being implemented) changes the pathfinding's steps (passages) and `Movement`'s
  queries; this plan touches the same files.

## Decisions

1. **A side is as wide as the Bull** (proposed). "Any two adjacent units" was the 2×2's side; on the 3×3 it is three
   tiles. The description names no number, so it stays right for another size: "Select one of Big Bad Bull's four
   sides. Every unit next to that side suffers Bull's Melee Damage and is pushed one tile farther. A unit that can't be
   pushed there, because the tile is occupied or impassable, receives 5 more Melee Damage instead."
2. **What stops a push** (proposed): a pushed unit moves only onto tiles it could stand on. Any unit (allies too:
   nobody stands on a unit), a structure's footprint (its walkable area aside), mountains, missing tiles, the map's
   edge, an occupying doodad (Pyre's cargo) and a reservation stop it. Only the pushed unit takes the extra damage; what
   stopped it is untouched (the description).
3. **Ledges stop a push** (the user, 2026-12-23): a push takes only a step the unit could take: on its level, up or
   down an ascendable, down a ledge only where its climbing allows it; a ledge it can't climb down stops it like a wall
   (the extra damage). No falling. With the Bull's data (low ground only) it never comes up for the Bull: it is a rule
   of `Force` in general.
4. **What stands for a unit is pushed like one, and each actor is hurt once** (the user, 2026-12-23). Pyre's cargo
   stands in as Pyre, so the search finds it and it is pushed like a unit. Damage is registered once per actor: Pyre
   takes the Bull's damage once when both Pyre and its cargo are hit, and the extra damage once when both pushes are
   stopped; a unit with several tiles on the side (a 2×2) is hit and pushed once.
   **The leash stops a push** (the user, 2026-12-23): a tethered entity is pushed only where it stays within its leash
   of its source; otherwise its push is stopped like at a wall (the cargo stays, Pyre takes the extra damage, once).
   So the cargo, pushed alone, moves only while Pyre stays within its leash of it, and a moved cargo leaves a flame on
   the tile it left, as on every move. A pushed source drags its follower by the usual follow.
5. **A push is a forced move spending nothing** (proposed): no movement or action is used and no game event of its own
   is sent (it runs while the ability's execution applies, the same on every peer). What is tethered to the unit
   follows by the leash (a push leaving it where it can't end is stopped, decision 2), doodads acting on entering act (a
   unit they destroy stops there), the unit sees from its new tiles, and the tiles left are reported after the push. A
   unit's passage (Phantom Menace) doesn't apply: every tile of a push must be one the unit could stand on.
6. **Order** (proposed): the damage first, then the push; a unit the damage destroys isn't pushed. The units of a side
   are pushed one by one in the search's order (the same on every peer); pushed the same way out of one row, they can't
   block one another, but a pushed source changes where its follower may still go (decision 4), so the order matters
   there and the preview follows it (decision 9).
7. **The area preview shows the side and its targets** (the user, 2026-12-23): while aiming, the side's three tiles
   (where the search looks) and below them the tiles of the units it would hit (`SearchArea`, then `SearchArea` with
   `OnlyFound`). Where each would be pushed isn't shown (a new kind of preview, later if wanted).
8. **The Bull keeps its sprite** (the user, 2026-12-23): the 2×2 image is big enough for the 3×3 footprint.
9. **The damage preview is right in every such case** (the user, 2026-12-23): Pyre and its cargo both hit, the cargo
   stopped by its leash, a 2×2, a stopped push. Proposed for how: the core previews an aimed ability's damage by running
   its execution as a dry run (design 4), so the preview and the execution are one code path, and every target ability
   gets the preview (it shows damage only).

## Design

### 1. Pathfinding: pushes (`pathfinding/multipurpose` first, rule 8)

Where a push may take a unit (what it can stand on, high ground, what it drags or follows) is the pathfinding's to
decide. The library gains `GetPushPath(from, direction, length, connector, team, size, ...)`: the points a push takes
the entity through, one step at a time towards the direction (one of the eight, to the neighbouring position),
stopping before the first step it can't take, and whether something stopped it. A step is taken when:
- it connects the two points for the entity's connector (a finite `GetStepWeight`: on its level, along an ascendable,
  climbing only as the connector allows, the diagonal corner rule as for moves; decision 3); where a position has both
  levels, the step enters the one its own level connects to first;
- the entity can stand on the point it enters (`CanStandOn`, ignoring itself and its follower);
- its follower (an optional `Follower`), following by the usual follow, may end where that puts it
  (`Follower.MayEndAt`);
- when the entity follows a source (given as its `Follower` and the source's point and size), it stays within its
  leash of the source (decision 4).

It also takes the entities a dry run has moved (design 4): ignored where they stood, keeping it off where they would
stand. Execution passes none (the map already shows earlier pushes).

Tests (`PushTests`, each scenario drawn above its test like `FollowerTests`; not in the user's sheet): one step and two
in each straight direction and a diagonal; stopped by an enemy and by an ally, by a structure but not its walkable
area, by a mountain, the map's edge, an occupying entity, a passable reservation; stopped after the first of two steps;
a 2×2 and a 3×3 pushed whole, and stopped when one tile of the footprint is blocked; up an ascendable's steps; off a
wall's top: stopped with the default connector, down for a climber; into a closed enemy gate stopped, an allied one
open; diagonally between two blocked points stopped; a source with a follower: dragged once out of its leash, staying
while within it, stopped when it would end on an ally; a follower pushed: moved while within its leash of its source,
stopped when it would leave it; an entity a dry run moved: its old point free, its new one blocking.

### 2. Core: a line at a point, and `Force`

- **A line at a point** (`ShapeExtensions`, `Search`): a `Line` searched at a point, with an initiator entity, is laid
  from the initiator towards the point: along the initiator's side the point lies beyond (the side it is farther
  beyond; at a corner, equally far beyond two, the side along X), as wide as that side, `Length` tiles out
  (`IgnoreLength` as today). So the side of an initiator of any size is one rule, with no rotation. A line without an
  initiator, or at an entity or its initiator, stays as today (along the entity's rotation). `Search.LookAround`, what
  area previews show (`Areas.OfSearch`), lays it the same way, and a preview of such a search is drawn where it looks
  rather than anchored on the hovered tile (`PreviewAnchoring` moves an area by its top-most tile, which a side
  doesn't keep). Tests in `IShapeExtensionsTests`.
- **`Force`** (a core class, registered in `EffectChain.CreateEffect`): it pushes the units it targets (its default,
  `Entity`) and the entities standing for a unit (`Entity.AimedAt` is a `Unit`: Pyre's cargo; decision 4); nothing
  else moves, nor anything being destroyed. The direction is away from `From` (an entity's footprint or a tile): on
  each axis the sign of the gap between them, 0 where they overlap, so straight from a side and diagonal from a corner;
  none when they overlap (nothing happens). It pushes `Amount` steps (`GetPushPath`, with the entity's follower, or as
  a follower with its source) as a forced move, then, if something stopped it, runs `OnCollisionEffects` once with the
  entity as their target, after whatever steps it took.
- **Each actor hurt once per damage effect within a search** (decision 4): the search's record of whom each damage
  effect hurt goes down the chain to the effects its effects run, so a push's collision damage hurts Pyre once when
  both Pyre and its cargo are stopped.
- **The forced move** (`Movement`, through `IEffectHost` like `Teleport`): `Apply`'s move in parts takes a path and
  whether it spends; a push spends nothing (`Entity.MoveAlong` rather than `Unit.Move`), so its parts, collisions, drag
  and tiles left are a move's, and the entity is reported as moved with 0 movement (as after a teleport). A pushed
  cargo is moved like a dragged one, leaving its trail.
- `IMapView` shows the push as a slide over its steps (`ShowDragged`'s slide, or a `ShowPushed` of its own); the
  runner's view records it.
- No new game event and no save version bump.

### 3. Bot and checks

- `RandomBot` already aims target abilities at tiles in reach: nothing new to command, no new weight.
- `CommandContracts`: after an execution with a push, each entity it moved stands where `GetPushPath` put it on every
  peer, and one it stopped has had its collision effects; from step 3, the damage the commanding peer previewed is the
  damage the execution did, actor by actor (decision 9).
- `BotChecks`: pushed entities stand where they can stand and followers stay within their leash; the occupation and
  tether checks should already catch it (add a check if they don't).
- The Bull among the Revelators' starting units for testing (starting units are how the bots reach new content): the
  first 3×3 unit in bot games, so the report may show 3×3 bugs that aren't the push's (placement, movement, high ground
  judged by its primary point, architecture.md's open question): fix them or register them.

### 4. The damage preview of an aimed ability (decision 9)

- **Core, a dry run** (`Target.PreviewDamage(tile, entity)`): the ability's effect chains run as at execution, on the
  same targets and in the same order, with nothing changed: `Damage` records what it would do to each actor (the damage
  pipeline's simulation, as the attack preview uses), `Force` records where each entity would end (later pushes of the
  dry run see it there, `GetPushPath`'s moved entities) and runs its collision effects in the dry run, the doodads a
  push would enter run their collision searches in the dry run, and the other effect types do nothing. Each actor is
  hurt once per damage effect (decision 4), an actor the dry run destroys isn't pushed and takes nothing more. The
  result: per actor, the damage it would take and whether that destroys it.
- **One code path:** execution and the dry run share the effects' code; a dry run only swaps what applies a change for
  what records it. So the preview can't drift from the execution, which the scenarios and the bots check.
- **Engine:** while aiming a target ability at a tile or an entity, each actor of the dry run shows "-N" over it, red
  when lethal, as the attack preview does (`EntityOverlay`, one per actor); Pyre's shows over Pyre, its cargo shows
  none.
- Every target ability with a damage effect gets it; it previews damage only (no healing, buffs or created doodads, so
  an ability buffing before it hurts is previewed without the buff: none in the content does).

### 5. The Bull's data and visuals

- The target area for 3×3, with its drawing redrawn:
  ```
  //  ooo
  // oxxxo
  // oxxxo
  // oxxxo
  //  ooo
  new Area(start: new Vector2Int(x: 0, y: -1), size: new Vector2Int(x: 3, y: 1)),
  new Area(start: new Vector2Int(x: 3, y: 0), size: new Vector2Int(x: 1, y: 3)),
  new Area(start: new Vector2Int(x: 0, y: 3), size: new Vector2Int(x: 3, y: 1)),
  new Area(start: new Vector2Int(x: -1, y: 0), size: new Vector2Int(x: 1, y: 3)),
  ```
- `UnleashTheRageSearch`: `Line(length: 1, ignoreLength: 0)` at `Point`, laid from the Bull (design 2); the rest as it
  is.
- The description (decision 1), the ability on the Bull, the Bull among the Revelators' starting units.
- Visual data: the ability's area preview (decision 7); its icon stays `Icon.Placeholder` unless the user wants one;
  the Bull's sprite stays (decision 8).

### What still works when only the data changes (rule 6)

The side and the target area follow the user's size (the line and `SideLines`), so a pusher of another size needs no
other data. Also: another push distance (tile by tile, stopping where blocked), another source of the direction
(`From`: any location, the push going away from it, diagonally from a corner), other collision effects, filters,
heights and damage, a push in another ability or a passive, pushed units of any size, what they drag, what is tethered
on any leash, the doodads they enter, and the damage preview of any target ability. No code names content or uses its
numbers. Not implemented, with no content needing it: pushing structures and doodads that don't stand for a unit, a
push with a passage, falling off a ledge (decision 3), previewing anything but damage.

Considered and not chosen:
- **Turning the Bull to the chosen side** (its `Rotation`) and laying the line along its facing: a unit's facing would
  become a rule (today only placement turns an actor), for one ability; a line at a point needs no new state.
- **A damage preview of its own** (adding up the damage effects' amounts without running the chains): it would have to
  repeat the targets, the pushes and their order, the leash, the once-per-actor rule and the doodads entered, and drift
  from them; the dry run uses them as they are.
- **Previewing on a copy of the game** (replaying its events): exact for every effect type, but far too slow to run
  while hovering.

## Steps (one PR each)

1. **Pathfinding: pushes** (`pathfinding/` only). Design 1 and its tests. *Verify:* both pathfinding test projects;
   nothing in the game pushes yet.
   *Done:* `GetPushPath(from, direction, length, connector, team, size, entityId, follower, leash, moved)` returns a
   `PushPath` (the points, whether it was stopped, the follower's points). Its steps are a passage-less mover's
   (`MoverSteps`), so a point the graph has impassable only because of an entity in `moved` (a `MovedEntity`) is decided
   again without it, and the new footprints of the moved entities keep the pushed entity and its follower off. The
   follower follows by `FollowerSearch.TryFollow` and must end where it can (`FollowerCanEndOn`, which the follower
   search now shares) and as `Follower.MayEndAt` allows; a tethered entity is given its source as a `Leash`
   (`Follower.FootprintDistance`, shared with the follow). Tests: `PushTests` (33, every case of design 1, each
   checked to fail without the rule it covers).
2. **A line at a point and `Force`** (core, runner, bot, engine plumbing). Designs 2 and 3 (but the Bull's data and the
   preview contract). Gameplay test blueprint: the ram, a 3×3 unit whose target ability shoves the units along the
   side of it the targeted tile is on (its melee damage, one tile, more damage when one can't be moved; numbers of its
   own), and the brute (2×2) shoving its side the same way. Scenarios (H, from H20):
   - every side of the ram: each unit there (its own, an ally's, an enemy's; a 2×2 whole, hurt once) takes its melee
     damage and moves a tile away, keeping its movement; nothing on the other sides, no structure, not the ram; the
     brute's side is two tiles;
   - stopped by a unit behind (an ally's and an enemy's), a structure, a mountain, the map's edge, an occupying doodad
     and a reservation (the vault's wait): it stays and takes the extra damage, with its armour; the blocker is
     untouched;
   - high ground: pushed up the tower's steps; off its edge stopped, a climber pushed down;
   - doodads: pushed into a puddle (muddied), onto embers (hurt; one they kill dies there);
   - tethers: the hauler pushed drags its cart once out of its leash; the cart pushed with the hauler, the hauler hurt
     once and both moved; the cart alone moved within its leash, leaving an ember; the cart alone stopped by its leash
     (the hauler takes the extra damage once); both stopped (once);
   - a unit the damage destroys isn't pushed; a save continued after a shove (`ScenarioBuilder.Continuing`).
   The engine shows the push (the runner's view records it, so nothing throws). *Verify:* pure .NET tests, bot report
   (the push contract runs once the Bull is in play, step 4).
   *Done:* a `Line` at a point laid from the initiator (`ShapeExtensions.ToPositionsTowards`, `SideTowards`; `Search`'s
   point targets and `LookAround`); core `Force` (pushes units and what stands for a unit, `Force.CanBePushed`, away
   from `From` by `DirectionOf`; collision effects once, after the steps taken); `Movement.PlanPush` (the unit's
   follower, a tethered entity's `Leash`, moved entities for the preview) and `Movement.Push` (a unit by the move in
   parts, `GameMap.MoveUnit(..., pushed: true)` spending nothing; anything else at once, `GameMap.PushEntity` and
   `Collisions.Pushed`; tiles left reported after), reached through `IEffectHost.Push`; `IMapView.ShowPushed` (the
   client slides it like a dragged entity); `EffectChain.DamagedByEffect`, the search's record that a push's collision
   damage shares. Gameplay test blueprint: the ram (3×3, Shove, acting last) and the brute's Barge. Scenarios H20
   (every side; the brute's two tiles; a 2×2 hit once and pushed whole), H21 (units behind, mountains, the map's edge;
   a unit the damage kills isn't pushed), H22 (pushed onto an ember), H23 (the hauler and its cart: both pushed and hurt
   once, the cart alone moved within its leash or stopped by it, the hauler dragging its cart, both stopped). The
   "stopped by the leash" and "hurt once" scenarios checked to fail without their rules. `BotChecks`: a follower out of
   its leash. Moved to step 3: the push contract (the dry run plans each push, so "previewed equals done" covers where
   each unit ends); the area preview's anchoring for a line laid from its initiator goes with the Bull's preview (step 4).
   Not covered by a scenario (the pathfinding's `PushTests` cover them): structures, reservations, high ground and gates,
   diagonal pushes; a save continued after a push (the bot games' save replays cover replaying pushes once the Bull is
   in play).
3. **The damage preview of an aimed ability** (core, engine, runner, bot). Design 4. Scenarios (H, next numbers): for
   each case of step 2's ram and the hauler's cart, the preview before the execution equals the damage the execution
   does, actor by actor, lethal included; an existing damaging target ability (the gameplay test blueprint's) the same.
   `CommandContracts`: previewed equals done, in every bot game. The labels seen in the game (`/look-at-the-game`).
   *Verify:* pure .NET tests, bot report.
   *Done:* `Target.PreviewDamage(tile, entity)` runs the effect chains as a `DryRun` (`EffectChain.DryRun`, inherited
   by the chains it continues; `EffectChain.ExecuteLast` runs only searches, damage and pushes in one): `Damage` records
   the simulated damage (`DryRun.Damaged`, capped at what is left; a destroyed actor takes nothing more and isn't pushed),
   `Force` plans the push (`IEffectHost.PlanPush`, with `DryRun.Moved`) and runs the collision searches of the doodads
   it would enter (`IEffectHost.CollisionsOnEntering`, one damage record per doodad over the push, the dragged entity's
   too) and its collision effects. Found on the way: a simulated hit uses up damage interceptions (only attack previews
   gave them back), so the dry run remembers and restores them (`DryRun.Hitting`, `Restore`): a preview never changes
   the game, and a second hit is previewed with the interception used. Every push scenario (H20 to H23) now checks that
   each actor loses what the preview said, on every peer; H24: Pierce and Drain (lethal or not), the quake on the hauler
   and its cart (once), interceptions used in turn and given back. `CommandContracts`: an executed target ability does
   the damage its preview said, previewed right before its effects (`AbilityExecution.Executing`, after a planned
   action's start: the first bot run found the start of a planned action destroying its actor inside the same event,
   which the preview rightly leaves out), on every peer; 942 executions checked in the first run. Engine: while aiming a
   target ability at a tile within its area (or at the hovered entity), each actor the local player sees shows "-N"
   above it, red when lethal (`ClientState.AbilityDamagePreviewed`, raised by `ClientMap.UpdateAimedDamage` each time
   the tile, the hovered entity or the game changes, drawn by `EntityOverlay`, which now hides only its attack label);
   while aiming an ability the attack preview no longer shows over the hovered entity. Seen in the game
   (`/look-at-the-game`, with throwaway data giving a Roach its spit at any range).
4. **Unleash the Rage on the Bull, playable** (data, visual data, smoke save). Design 5: the target area, the search,
   the description, the ability on the Bull, the Bull among the starting units, the area preview; `data.json` and
   `visual.json` regenerated. The push and its previews seen in the game (`/look-at-the-game`). Smoke save
   `unleash-the-rage.save` (a bot game with the Bull pushing), since the smoke saves cover every ability id.
   *Verify in game:* the Revelators (the Bull starts with them) against a second client (UEE). Select the Bull, then
   Unleash the Rage: the twelve tiles along its sides light up, three a side, no corners. Hovering a side's tile
   previews that side and the units on it, each showing the damage it would take. Aim at a side with a UEE unit and
   free ground behind it: it loses the previewed damage (the Bull's 8 less its melee armour, 14 for a Giant) and slides
   a tile away, keeping its movement. A unit with a unit, a structure or a mountain behind it, or the map's edge, stays
   and loses 5 more (less its melee armour), as previewed. Own and allied units on the side are hit too; units on the
   other sides aren't. A unit pushed onto Pyre's flames is hurt by them, as previewed. Pyre's cargo on the side: it is
   pushed and leaves a flame, Pyre losing the damage once (also with Pyre on the side too); with Pyre where the push
   would take the cargo out of its leash, the cargo stays and Pyre loses 5 more, as previewed. The ability is ready
   again after the next action phase. The second client sees the same; save and load: the same.
   *Done:* the data (target area for 3×3, `Line(length: 1, ignoreLength: 0)`, the description, the ability on the
   Bull, the Bull among the Revelators' starting units); the area preview (`SearchArea` of the search, then of what it
   finds), drawn where it looks: `Areas.IsLaidFromInitiator`, so `MapPreviews` doesn't anchor a line laid from its
   user (`AreasTests`). The bot games with the Bull found:
   - a bug of step 1: previewing the Bull shoving Pyre and its cargo with the cargo first, the cargo's recorded new
     tile stopped Pyre's push (its own follower), so the preview showed a collision that didn't happen
     (`GetPushPath` no longer lets the pushed entity's or its follower's moved records block it; `PushTests`);
   - what a death during the execution sets off isn't previewed (a killed Gorger exploding; a killed Revelators unit
     ending the population deficit, so the Leader hit next took half): documented, and when something dies during an
     execution the contract checks only that what the preview said would die did;
   - a Gorger placed onto Pyre's flame died there: the game doing what its rules say (a placement destroyed where it
     was placed is no finding). Smoke save
   `unleash-the-rage.save`: scripted on the real content (seed 2), the Bull shoving its Leader a tile in turn 1, then
   another turn. Seen in the game: the aimed preview's labels ("-18", "-13", red, over two of its own units on the
   aimed side), the Leader shown sliding on the push. Found while looking, not this plan's and not investigated: in a
   save replayed live, selecting most actors at its 60th event threw in `AbilityButton.SetAbility`; at its 100th it
   worked.
   *Audited for hard-coded content* at the user's request (2026-12-23), in a PR of its own: no code names content or
   uses its numbers; made generic: the target area is the `SideLines` shape (the four lines out of the user's sides,
   following its size; the ram and the brute share one Shove), a push from a point inside a search goes away from the
   tile the chain was aimed at (`EffectChain.AimedTile`; scenario H25, the ram's Shockwave), each effect type says
   whether it acts in a dry run (`Effect.ActsInDryRun`, no list in the chain), the search alone decides whether it is
   laid from its user (`Search.IsLaidFromInitiator`, which the preview's placement asks), the client asks the core
   whether it is aimed within the target area (`Target.IsWithinTargetArea`), and an entity a preview moved blocks only
   if it occupies space (`MovedEntity.OccupiesSpace`).
5. **Clean-up** (always last, `/implementation-plan`): what lasts into gameplay-systems.md (`Force`, a line at a point,
   the dry run and the damage preview, the decided push rules), architecture.md ("Movement and occupation": pushes),
   testing.md (the ram, `PushTests`); delete this plan and its references; trim the context files.

Steps 1 to 4 go in that order (3 needs 2's `Force`; 4 needs 2 and 3). Steps 1 and 2 change what the Phantom Menace
steps change (`MultipurposePathfinding.cs`, `Movement`): they start once those PRs are merged, or branch from them.

## Later (not in this plan)

- A push preview: where each unit would go, and a look for one that would be stopped.
- Pushing structures and other doodads, and falling off a ledge, if content wants them.
- Previewing more than damage (healing, buffs), if wanted.
