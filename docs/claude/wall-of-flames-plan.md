# Plan: Pyre's Wall of Flames (`AbilityId.Pyre.WallOfFlames`): the cargo and its flames

Status: **decided (the user, 2026-12-22); step 1 done (#162), steps 2 (#163), 3 (#164), 4 (#165), 5 (#166) and 6 in
review; next is step 7.**

## Goal

The Revelators' Pyre gets Wall of Flames as its description says: "The cargo leaves a path of flames when moved, which
stay until the start of the next Pyre's action or until death. Any unit which starts its turn or moves onto the flames
receives 5 Melee Damage." Pyre drags its cargo, a doodad tethered to it: for each tile Pyre moves, the cargo stays while
it is within its leash of Pyre and otherwise moves to the tile Pyre left, leaving a flame on the tile it left. Pyre
only moves where the cargo ends on a tile it can stand on, and the cargo stands for Pyre when targeted or damaged. It
is the second doodad content after the goo, and brings doodads on high ground, occupying and moving doodads, the first
tether and followers in the pathfinding, built generic for the other doodads and Parasite's tether to extend.

Done when, on every peer, in saves and replays, played by the bots, covered by pathfinding tests and runner scenarios,
and drawn:
- Pyre is born with its cargo on its tile; the cargo follows Pyre by the leash, onto high ground too and whatever
  connects them, and Pyre is offered only the moves that leave the cargo on a tile it can stand on;
- the cargo stands for Pyre: selecting it selects Pyre, attacks and abilities aimed at it aim at Pyre, damage done to it
  is done to Pyre, and it goes with Pyre;
- each time the cargo moves, a flame appears on the tile it left; a unit, Pyre included, moving onto or over flames or
  starting its action on them takes 5 Melee Damage, credited to Pyre, never at once when a flame appears; the flames go
  at the start of Pyre's next action or when Pyre dies.

## Where things stand

| Piece (data) | State |
|---|---|
| `WallOfFlames` (`Passive`, `hasButton`, on-birth effect `CargoCreateEntity`) | Commented out on Pyre. An on-birth effect gets its owner as target, but `CreateEntity` aims at a point and finds no tile ("There is no tile to create it on.") |
| `CargoCreateEntity` (`CreateEntity` of `PyreCargo`, initial behaviours `CargoTether`, `CargoWallOfFlamesBuff`) | `CreateEntity` works for doodads, given a tile |
| Doodad `PyreCargo` (`CanBeAttacked`, `OccupiesSpace`, `OnlyOneCanExist`) | Neither field works: a doodad blocks nothing and can't be targeted (`Doodad.CanBeTargetedBy`); doodads never move and are on low ground only |
| `CargoTether` (`Tether`: source `Origin`, `ExtendsSelection`, `SharedDamage`, `MaximumLeashRange: 1`, `CalculatedForSourcePathfinding`) | `Tether` isn't implemented (`Behaviour.Create` skips it) |
| `CargoWallOfFlamesBuff` (`Buff`: trigger `EntityIsAboutToMove`, conditional effect `WallOfFlamesCreateEntity`) | `EntityIsAboutToMove` isn't handled by `TriggerHandler`, so it silently does nothing |
| `WallOfFlamesCreateEntity` (`CreateEntity` of `PyreFlames`) | Gives the flame no behaviour: `WallOfFlamesBuff` is applied by nothing |
| Doodad `PyreFlames` (`OnCollisionEffect: WallOfFlamesDamage`, `CollisionFilters: Unit`, `OnlyOneCanExist`) | `Collisions` runs a collision effect only when it is a `Search`; a `Damage` there does nothing. No collision trigger for "starts its turn" (only `AppliedOnEnter`, `AppliedOnEveryAction`) |
| `WallOfFlamesBuff` (`Buff`: ends `StartOf.Next.Action` with final effect `WallOfFlamesDestroy`; trigger `OriginIsDestroyed` → `WallOfFlamesDestroy`, removed then) | "Until death" is this trigger, but the buff is never applied. A duration in actions counts its owner's actions (`EndsAt`), and a doodad never acts, so it would never end. The Vessel's fortification and the Cannon's danger zone count actions on a doodad too |
| `WallOfFlamesDestroy` (`Destroy`), `WallOfFlamesDamage` (`Damage`, 5 Melee) | Work; damage from a doodad's chain is credited to the closest actor before it (Pyre) |
| `SourceIsDestroyed` (trigger event) | Handled, but a behaviour's source is today the initiator of the effect before the one that applied it: nobody for a behaviour the creating effect applied (the cargo's) |
| Visuals | Pyre's look is already the hauler alone (`pyre hauler_part indexed 1x1.png`); the cargo and the chain exist as sprites; both doodads are `Patch.Placeholder`; the ability's icon exists (the behaviours reuse it) |

- Pyre's other ability, Phantom Menace (moving through enemy units, research Questionable Cargo), isn't in this plan.
- The other tether in data is Parasite's `ParalysingGraspTether` (leash 0, on a unit, both with health): not in this
  plan, but nothing here may block it.

## Decisions (the user, 2026-12-22)

1. **The cargo stands for Pyre through its tether's fields**, without a new one. `ExtendsSelection`: selecting the
   cargo selects Pyre, and an attack or ability aimed at the cargo is aimed at Pyre (Pyre's armour; every effect of the
   ability lands on Pyre). `SharedDamage`: damage done to the cargo (by an area, a collision or a fall) is done to Pyre
   instead, through Pyre's damage pipeline. Read from this: an effect damaging both damages Pyre once; effects other
   than damage that reach the cargo without aiming at it (e.g. the goo's contamination) stay on the cargo and do
   nothing; hovering or clicking the cargo hovers or selects Pyre, both outlined; Pyre sees, acts and moves from its
   own tile.
2. **The cargo goes with Pyre through data:** a new buff on the cargo, triggered by `SourceIsDestroyed`, destroys it.
   **The effect chain carries on through what it creates:** Pyre's passive creates the cargo, the cargo's initial
   behaviours continue that chain, one of them creates a flame through its trigger, and the flame's initial behaviours
   continue it again. A created entity keeps the chain that created it and passes it to every effect it initiates.
   From the cargo's point of view Pyre is its source (and its origin); from a flame's, the cargo is its source and Pyre
   its origin. Abilities to come will use the same logic.
3. **The cargo starts on Pyre's tile**, and is no ground cover (doodad stacking stays between the other doodads).
   **Nothing ends a move on the cargo, Pyre included** (the user, 2026-12-23): it occupies space, so Pyre passes through
   it like an ally (not a follower of another team) but never stops on it, neither where the cargo ends nor where it
   stood before the move; once Pyre moves off their shared tile at birth they never share one again. Whether a
   follower occupies space is its own property (the doodad's `OccupiesSpace`): one that doesn't may end under its
   source (e.g. on a leash of 0) or where other units stand, but never on impassable terrain, a structure's footprint
   included.
4. **The tether always forces the cargo's moves:** it follows Pyre whatever connects them, jumping up or down high
   ground, also when either of them dropped to the low ground or the cargo is cut off.
5. **The follow, tile by tile:** for each tile Pyre moves, the cargo stays while it is within its leash of Pyre (the
   positions a `Circle` of `MaximumLeashRange` covers around Pyre: radius 1 is the 8 neighbours), otherwise it moves to
   the tile Pyre just left (with a leash of 0, onto Pyre's tile). So Pyre may circle its cargo without dragging it.
   Generalised (the user, 2026-12-23): a follower out of its leash takes one step towards the tile its source left,
   onto the neighbouring position within its leash closest to that tile, so on a longer leash it trails at the leash's
   length (leash 2: two tiles behind), and a follower or source larger than 1×1 follows by its footprint.
6. **High ground:** the cargo follows Pyre onto high ground, and flames are left on the level of the tile the cargo
   left; their search (data: its height and trigger flags) decides whom they hurt and when. So doodads get a level.
7. **Flames:** each time the cargo moves, a flame appears on the tile it left. They hurt every unit, Pyre included,
   moving onto or over them (the cargo too, so Pyre) or starting its action on them, never at once when they appear:
   the cargo has just left the tile, Pyre stands within the leash of the cargo's new tile, and a unit a flame appears
   under (e.g. an ally the cargo passed mid-move) is hurt during its turn, at the start of its action, as the flames'
   description says. For this `EntityIsAboutToMove`, its only usage, is renamed `EntityLeftTile`.
8. **Durations counted in actions on a doodad count the actions of the closest source actor in its effect chain**,
   from the effect that created it backwards: the flames' (created by the cargo, no actor) are Pyre's, so they end at
   the start of Pyre's next action.
9. **Visuals:** the flames from `fire 1.jpg` #3 (the wall of flames), made less rectangular and more square, still
   isometric, burning in a loop of 2 or 3 frames and fading in and out (opacity). References ripped from other games
   are fine: downsampled to this size nothing of the original is left, and the prototype's art will be redone. How the
   tether is drawn (its sprite or a generated line) and how the hauler and its cargo mirror and turn is found by
   experimenting.

## Design

### 1. Pathfinding: a unit dragging a follower (`pathfinding/multipurpose` first, rule 8)

With the follow of decision 5, where the cargo ends depends on the whole path, not only its last step: it may stay put
while Pyre circles it and ends on the tile it last moved to. A destination is open to Pyre when some path there leaves
the cargo, at the end, on a point it can stand on: not where Pyre may only pass (an ally, a reservation) and not
under Pyre, nor Pyre on the cargo's tile before the move (decision 3), but high ground is fine (decision 6).

- **Library: a search over pairs.** With a `Follower` (id, source, point, size, team, leash, occupies space),
  `GetAvailablePoints` and `FindPath` search pairs (the mover's point, the follower's point) instead of the mover's
  point alone. Each step of the mover, along its own connections and at its own costs, moves the follower by the rule
  of decision 5, whatever connects their points (decision 4). A Dijkstra over the pairs gives the cheapest way to each
  pair within range; a point is available when one of its pairs ends with the follower on a point it can stand on
  (`CanStandOn` ignoring both) and lets the mover end there (decision 3), and `FindPath` returns that pair's path,
  which may not be the shortest path to the point. After the first step the follower is always within the leash of
  the mover, so a 1×1 pair has at most (2 × leash + 1)² follower positions per level: 9 for the cargo, a few thousand
  pairs for Pyre's movement. Without a follower nothing changes.
- **The rule in one place:** the library also gives the follower's moves along a path (at each step: stays, or from
  which point to which), which the core uses when it applies a move, so the search and the game agree.
- **Tests** (a class of their own, `FollowerTests`, each test with its scenario drawn above it; not in the sheet, the
  user, 2026-12-23):
  slack (the mover circles the follower, which stays); taut (a straight line, the follower a tile behind); a detour
  taken so the follower doesn't end on an ally (where the shortest path would leave it); not available when every path
  leaves an occupying follower on an ally or a reservation, available when it doesn't occupy space; passing (an allied
  follower, not another team's); never stopping on an occupying follower, stopping on one that doesn't occupy space; up
  an ascendable (the follower ends on a step); leash 2 (trailing two behind) and leash 0; a 2×2 follower and a 2×2
  mover; a corridor a 2×2 follower doesn't fit, occupying or not; the same costs as without a follower. And two cut off
  (decision 4):
  - the mover on high ground, free to move to the high ground point on its right, the follower on the low ground on its
    left, isolated: the mover moves right and the follower jumps up onto the mover's first point (both one point to
    the right);
  - the mover on the low ground, the follower on a single high ground point on its left without an ascendable: the
    mover moves right and the follower jumps down onto the mover's first point (both one point to the right).
- **Core:** `Movement` gives the library the unit's follower (its tether with `CalculatedForSourcePathfinding`, design
  3) in `GetAvailableMoves`, `GetMoveTargets`, `GetReach` and `RequestMove`; a core `Movement.FindPath(unit, to)`
  replaces the client's own call to the library for the path it shows (`ClientMap`), so the path shown is the path sent.

### 2. Doodads on high ground, occupying doodads

- **Levels** (decision 6): a doodad is on the level of the tile it is created on and covers that level's tiles at its
  positions (the goo stays on low ground by its validator); the cargo changes level as it moves. `CreateEntity`'s
  stacking is checked on that level. When the high ground under doodads goes, they drop to the low ground with the
  units there; the cargo's fall damage (from the vitals it shares, Pyre's) is done to Pyre, once when both fall
  (decision 1). Seen like the other doodads (a high ground tile is seen when the ground below it is).
- **Occupying (`OccupiesSpace`):** the data says it "imposes the same pathfinding rules as a Unit: no other Actor can
  end up on top of this Doodad, friendly Units can pass through but enemy Units cannot". An occupying doodad stands on
  its tile like a 1×1 unit: an occupant of the tile (not one of its doodads, so no ground cover) and a pathfinding
  entity of its player's team (allies pass, enemies don't, nobody stops there). Moving, placing, teleporting and
  `TargetIsUnoccupied` treat its tile as occupied without a change of theirs.
- `BotChecks`: an occupying doodad occupies its tile and is in the pathfinding (others still never occupy); a tethered
  doodad shares its source's tile only from its creation until the source's first move (decision 3); a doodad covers
  the tiles of its level.

### 3. The tether (core `Tether`)

- Core `Tether : Behaviour` (`Behaviour.Create`); its source is found from its `Source` location in its chain when it
  starts (`Location.Origin`: Pyre). It ends when its source is destroyed (the data's summary); the cargo itself goes
  through its new buff (decision 2).
- **Following** (decisions 4 and 5): when its source moves along a path, the follower's moves along it (design 1) are
  applied in order on every peer while the move's `UnitMovedAlongPathEvent` applies: no new event, no save version
  bump. A doodad moving is new: the core doodad leaves its tile, moves, occupies its new tile and is reported as moved
  (relayed by the registry; the view shown through `IMapView`).
- **`CalculatedForSourcePathfinding`:** the source's moves take its owner as their follower (design 1). False is not
  implemented (no content has it).
- **`ExtendsSelection` and `SharedDamage`:** design 4.
- **The chain carries on through created entities** (decision 2). A doodad keeps the chain that created it
  (`Doodad.CreatedBy`), and the effects its behaviours and collisions initiate continue it, as today. What is missing is
  the entity's own point of view: for its behaviours (their triggers, durations and modifications), its source is the
  initiator of the effect that created it, and its origin the chain's first initiator; today their source is the
  initiator of the effect before that one, nobody for the cargo. The same goes for any behaviour: its source is the
  initiator of the effect that applied it, which is also what Parasite's data expects (its self-buff copies the
  possessed unit's movement through `Location.Source`). Nothing in play relies on the old reading.
- A tethered unit (Parasite: leash 0, two healths) needs more: two units on one tile, damage shared between two
  healths. Later.

### 4. The cargo stands for Pyre (`ExtendsSelection`, `SharedDamage`)

- **`ExtendsSelection`:** selecting the cargo selects Pyre, and aiming at it aims at Pyre. `Doodad.CanBeTargetedBy`
  and `AbilityValidator.EntityCanBeTargeted` accept a doodad whose tether extends selection to an actor, judged as that
  actor (by its enemies, or allies when same-team combat is allowed); in range when the cargo's tile is
  (`Combat.IsInRange`; melee reaches it like an enemy unit). The attack is resolved against Pyre (armour, attributes,
  shields, interceptions, its triggers), the attack preview the same (`EntityNode.ReceiveAttack`, through the core);
  an ability's effects get Pyre as their target.
- **`SharedDamage`:** damage done to the cargo (an area, a collision, a fall) is done to Pyre instead, through Pyre's
  damage pipeline; an effect damaging both damages Pyre once. Damage done to Pyre "also done" to the cargo changes
  nothing: it has no health. Other effects reaching the cargo without aiming at it stay on it and do nothing (decision
  1).
- One core resolution for each (who is aimed at, who takes the damage), used everywhere those happen.
- Bot: doodads that extend selection to an actor are attack and ability targets (`RandomBot`); `CommandContracts`:
  aiming at them is accepted (other doodads still a finding) and the result lands on the actor.

### 5. The flame trail and the flames

- **`EntityLeftTile`** (renamed from `EntityIsAboutToMove`, decision 7, handled by `TriggerHandler`): raised for each
  tile an entity left on a move (its own or a forced follow), in order, once it left it; its effects aimed at a point
  land on that tile, on its level. So `CargoWallOfFlamesBuff` leaves a flame on every tile the cargo moves off.
- **`CreateEntity` creates on its initiator by default** (`Location.Self`; the user, 2026-12-23), `Point` and `Entity`
  being explicit in the data: the cargo is created on Pyre's tile (decision 3), the flames on the tile the trigger
  gives.
- **The flames' data:** their collision effect becomes a search, `WallOfFlamesSearch`: radius 0, `SearchHeight.All`
  (the flame's position on both levels; below a high ground tile is normally a structure), units of every player, on
  `AppliedOnEnter` and `AppliedOnActionStart`, dealing `WallOfFlamesDamage`. `WallOfFlamesCreateEntity` applies
  `WallOfFlamesBuff` to the flame, whose `OriginIsDestroyed` trigger ends it with Pyre; no level restriction.
- **Collision flags** (`Collisions`): `AppliedOnActionStart` (new): when an actor starts an action (planned ones too),
  every doodad with this flag that it stands on runs its search's effects on it. `AppliedOnLanding` (new): on what a
  doodad is created or grows on, split from `AppliedOnEnter` and added to the goo's search, so the goo keeps its decided
  rule while a flame appearing under a unit hurts it only at the start of its action (decision 7).
- **Durations counted in actions on a doodad** count the actions of the closest source actor in its chain (decision 8):
  the flames end at the start of Pyre's next action, before that start's other effects.
- **Within one move:** Pyre moves and its cargo follows; the move's collisions run once (Pyre entering a flame through
  itself or its cargo is hurt once), then the move's flames appear, so a move never burns Pyre with its own flames.
- The descriptions of the ability, the buffs and the doodads state the decided rules (e.g. "starts its action").

### 6. Seeing, hovering and selecting the cargo (engine)

- The cargo is drawn as a sprite (a doodad with a `Sprite` look already works through `EntityNode.Show`): hovered by
  its sprite like the actors (`Entities.GetTopEntity` takes occupying doodads), sorted with the units, raised on high
  ground like a unit. Its moves are animated at the steps of Pyre's move that pull it (it may wait while Pyre circles
  it, or hop between levels); `Entities.EntityMoving` lasts until both finished.
- Hovering or clicking the cargo hovers or selects Pyre, both outlined, also while an attack or an ability is aimed (no
  doodad can be hovered then today); the attack preview over it shows Pyre's damage.
- Doodads on high ground are drawn raised to their tile's height.

### 7. Visuals (what exists, what to create)

Exist: Pyre's sprite cut in three layers of one 20×16 canvas, the cargo up-left of the hauler: `pyre hauler_part`
(Pyre's look today), `pyre cargo_part` (the cargo box, about 11×9 px) and `pyre tether_part` (a short chain); the uncut
`pyre indexed 1x1.png`; the ability's icon. Fire concept art in `doodads/`: `fire 1.jpg` (four flames: 1 a swirl, 2 a
burst, 3 a wall, 4 low flames), `fire 2.jpg`, `fire 3.jpg` and `goo and fire.jpg` (references from elsewhere, usable).

To create:
1. **The cargo's look:** `pyre cargo_part` as the cargo's `Sprite` with its own anchor (cropped to the box, or anchored
   in the canvas), replacing `Patch.Placeholder`; usable from step 5.
2. **The flames' look:** from `fire 1` #3, less rectangular and more square, still isometric, palette-indexed. Its
   flames rise above the tile, so it is a sprite on the tile (sorted with the units, raised on high ground) rather
   than a flat patch. Two new kinds for sprites (decision 9): an **animated sprite**, 2 or 3 frames side by side in one
   image, looping while the flame burns (a frame length in the visual data; the frames stop while a save loads), and
   **fade transitions**: the opacity rises when it appears and falls when it goes (like the patches' transitions:
   never holding the game, at once while a save loads).
3. **The tether** (experiment): `pyre tether_part` as a sprite, or a line generated between the hauler and its cargo,
   in palette colours, following both while they move; with it, how the hauler and its cargo mirror and turn by where
   the other is.
4. A visual for the cargo's new buff (decision 2; the ability's icon) and, optionally, icons of their own for the
   tether and the flames' buff (they reuse the ability's icon).

No mark (the flames leave no lasting status) and no preview (a passive isn't aimed; the move's path already shows where
Pyre goes, and where the cargo stops follows from it).

### What still works when only the data changes (rule 6)

Another leash length (0 included), another source location, another tether extending selection or sharing damage,
another trail effect on `EntityLeftTile` (a unit's too), other flame damage, durations, filters, height or collision
flags, another doodad occupying space (the Omen's rendition gets it for free), the passive on another unit, a larger
cargo or source (it is created over its source, follows by its footprint, collides and leaves its trail by every tile
of it: scenario I17), and every look (visual data). Audited for hard-coded content at the user's request (2026-12-23):
no code names content or uses its numbers; the audit found and fixed size assumptions (what is dragged collided and
left its trail by its primary tile only, a doodad created on an entity went on its corner, the view waited for the
mover's primary tile) and a move in parts skipping a doodad's non-damage effects on an entity whose actor was already
hit. Afterwards (2026-12-23, the user) dragging was generalized from doodads to any entity but a structure
(`Entity.MoveAlong`, `IMapView.ShowDragged(Entity)`, scenario F17). Not implemented, with no content in play needing
it: what a tethered unit needs beyond being dragged (Parasite's grasp is commented out), `CalculatedForSourcePathfinding:
false` (nothing is dragged then), more than one follower per source (the first by
instance id), damage shared between two healths, attackable doodads with health of their own (buffs,
`StatsCopiedFromSource`).

## Steps (one PR each)

1. **Pathfinding: followers** (`pathfinding/` only). Design 1's library part (the search over pairs, the follower's
   moves along a path) and its tests. *Verify:* both pathfinding test projects; the game doesn't use followers yet.
   *Done:* `Follower(Id, SourceId, Point, Size, Team, Leash, OccupiesSpace)` with its follow (`Follower.Follow`, the
   generalised rule of decision 5, by footprints; the level it takes: the source's at that position, otherwise its
   own); `GetAvailablePoints` and `FindPath` take an optional follower and search the pairs (`FollowerSearch`; the
   last one is kept like the plain search, a temporary one isn't); `GetFollowerPoints(path, sourceSize, follower,
   connector)` gives the follower's point at each point of a path; `CanStandOn` also takes several entities to ignore.
   An occupying follower ends only where it can stand and keeps the source off where it ends and where it stood
   (`Follower.MayEndAt`); one that doesn't ends anywhere but on impassable terrain or a structure's footprint; the
   source steps onto its follower only if they are allies (`Follower.LetsPass`). The steps' costs come from the Dijkstra
   (`Dijkstra.GetStepsFrom`, which `Recalculate` uses too), so both searches cost the same. Tests: `FollowerTests`;
   `GettersTests.GetStepsFrom_…`.
2. **Doodad levels, occupying doodads and the tether's following** (core, runner, engine plumbing). Designs 2 and 3 (the
   chain through created entities included), design 1's core part, `CreateEntity` on its initiator (design 5). Gameplay
   test blueprint: a hauler, a unit whose passive creates a cart on its tile at birth (an occupying doodad tethered to
   it, leash 1). Scenarios (F, new numbers): the cart created on the hauler's tile on every peer, with the same id; it
   follows by the leash (slack while the hauler circles it, a tile behind on a straight line, several moves in one
   action, passing the cart but never stopping on it, up an ascendable, jumping up and down when cut off as in design
   1's two cases); moves that would leave it on no tile it can stand on aren't offered and are refused; enemies can't
   pass it, allies can, nobody stops on it; no building placed and no teleport landing on it; a doodad created on high
   ground covers that tile and drops when the high ground goes; a save continued with a cart
   (`ScenarioBuilder.Continuing`). `BotChecks` and `CommandContracts` as in designs 2 and 3 (a tethered doodad ends
   where the follow rule puts it). Engine: the doodad's move shown, so nothing throws (the cart's view snaps to its
   tile). *Verify:* pure .NET tests, bot report.
   *Done:* doodads on a level (`Entity.IsOnHighGround`, moved up from `Unit`; created on the target tile's level,
   stacking checked there, dropped with the high ground), `Entity.OccupiesSpace` (an occupying doodad is an occupant and
   a pathfinding entity: allies pass), core `Tether` (source from the chain, ends with it; `AsFollower`),
   `Movement.FollowerOf`/`FindPath` (the client's path preview uses it), `GameMap.MoveUnit` dragging a doodad
   (`Doodad.MoveAlong`, `Doodad.Moved`, `IMapView.ShowDragged`: the view snaps), `AppliedEffectChain` (a behaviour's and
   a created doodad's view: source = who applied or created it), `CreateEntity` on its initiator by default (`Self`;
   `Point` for the targeted abilities' doodads and the flames, `Entity` for the Radar's dots). Scenarios F12 to F16
   (born with its cart on every peer, tile a behind, slack, several moves, passing but never stopping, allies pass and
   enemies don't, up the tower's path and dropping with it, a continued save); `BotChecks` (occupying doodads,
   sharing only with their tether's source, levels), `CommandContracts` (a dragged doodad ends where the follow puts
   it). Not covered by a scenario: the two cut-off jumps (the pathfinding's `FollowerTests`; a runner game can't stage
   them yet), building or teleporting onto the cart (both go by the tile's occupation, which F12 checks). Follow-ups: a
   teleported source doesn't drag its follower; the bots meet the cart only from step 5 (Pyre's data).
3. **The cart stands for the hauler** (core, runner, bot). Design 4; the blueprint's cart extends selection, shares
   damage and gets a buff destroying it when its source is destroyed. Scenarios (G and H, new numbers): an enemy
   attacks the cart in melee and at range, the hauler takes it with its armour and bonus damage, the preview agrees;
   an ability aimed at the cart lands on the hauler; an area damaging both hurts the hauler once; the cart's fall hurts
   the hauler, once when both fall; the puddle's debuff on the cart does nothing; an ally can't attack it unless
   same-team combat is allowed; the cart goes with the hauler. Bot upkeep as in design 4. *Verify:* pure .NET tests,
   bot report.
   *Done:* `Entity.AimedAt` (a tether extending selection: `Doodad.CanBeTargetedBy` judged as the actor,
   `AbilityValidator.EntityCanBeTargeted`, `Combat.RequestAttack` aiming at the actor with its on-hit effects,
   `Target.GetEffects`, the engine's attack preview) and `Entity.TakesDamageAs` (sharing damage: `Damage` each actor
   once, `Search` sharing that across its targets, `Actor.TakeFallDamage` for a falling doodad unless its actor fell
   too). The blueprint's cart extends selection and shares damage, and a buff triggered by `SourceIsDestroyed` destroys
   it (the chain's applied view of step 2: its source is the hauler); the hauler is armoured. Scenarios G8 (melee and
   ranged on the cart land on the hauler as previewed, with its armour and the attacker's on-hit effects; an ally only
   with same-team combat; the brute's quake aimed at the cart's tile, hitting both, hurts the hauler once), H19
   (Strike's bonus against the armoured hauler through the cart; Smite aimed at the cart destroys the hauler, the cart
   goes with it), F15 (the hauler hurt once when both fall). Bot: `RandomBot` attacks what stands for an enemy;
   `CommandContracts` accepts aiming at it and expects the result on the actor. Not covered: the cart falling alone (it
   follows within a tile of its hauler, so high ground going under the cart only is rare), the puddle's debuff (its
   filter takes units only, so it never reaches the cart).

4. **The flame trail and flames** (core, runner, data types, the goo's data). Design 5 but Pyre's data: the rename to
   `EntityLeftTile`, `AppliedOnActionStart`, `AppliedOnLanding` (added to the goo's search: `data.json` regenerated, its
   scenarios unchanged), durations on doodads. Gameplay test blueprint: the cart leaves embers (a doodad hurting units
   that move onto or over it or start their action on it, gone at the start of the hauler's next action or with the
   hauler). Scenarios (I, new numbers): an ember on every tile the cart moves off, none while it stays; a unit walking
   onto or over them, or starting its action on them, is hurt (credited to the hauler), the hauler too; a unit an ember
   appears under isn't hurt then, but at the start of its action; embers on high ground; gone at the start of the
   hauler's next action, not of anyone else's, and with the hauler. The step landing after the other of 3 and 4 adds
   the scenarios needing both (the hauler hurt once through itself and its cart; the cart dragged onto embers).
   *Verify:* pure .NET tests, bot report.
   *Done:* `EntityLeftTile` (renamed; `Entity.LeftTile`, reported by `GameMap.MoveUnit` for the unit and what it dragged
   once the move and its collisions are done; `TriggerHandler` gives the behaviour the tile, `HandleEffects` aims its
   point effects there), `AppliedOnActionStart` (`Collisions` on `AfterActionStarted`), `AppliedOnLanding` (the goo's
   search and the puddle's have it; `data.json` regenerated), a unit's move and its dragged doodad's are one collision
   pass (`Unit.Dragging`), durations in actions on a doodad count its closest source actor's
   (`Entity.ActionsCountedFor`). Fixed on the way: a dragged doodad was reported as resized, which put an occupying one
   on its tiles' ground cover and kept anything that can't share a tile with it off them (F13 now checks the cart's
   occupation). Gameplay test blueprint: the cart leaves embers (2 pure, no type filter, so the cart's entry hurts the
   hauler); the hauler moves 6. Scenarios I11 (an ember on every tile the cart moves off, none while it stays, the
   hauler not burnt by its own trail), I12 (onto and over, credited to the hauler; the hauler passing over an ember
   while its cart is dragged onto it: hurt once; a unit walking along the trail: hurt by every ember), I13 (an ember
   appearing under an ally the cart was dragged over: not hurt then, hurt at its action start; gone at the hauler's next
   action, not the ally's), I14 (embers on high ground), I15 (gone with the hauler), I16 (a unit the embers kill on its
   move: its action ends at once and the next starts). For step 5: the flames' collision must let the cargo in (no
   unit-only filter), or Pyre isn't hurt through its cargo.

5. **Wall of Flames on Pyre, playable** (data, engine, bot, smoke save). Pyre's data: `WallOfFlamesSearch`,
   `WallOfFlamesCreateEntity` applying `WallOfFlamesBuff`, the cargo's destroying buff and its `Destroy` effect, the
   renamed trigger on `CargoWallOfFlamesBuff`, the descriptions; `WallOfFlames` on Pyre and Pyre among the Revelators'
   starting units, for testing; design 6 with the cargo's sprite (design 7, item 1) and the placeholder flames;
   `data.json` and `visual.json` regenerated. Bot: the report shows the cargo following, targeted and attacked (the
   contracts of steps 2 and 3). Smoke test: a save with Pyre dragging its cargo (a bot game, `LOWAGE_BOT_SEEDS`), since
   the smoke saves cover every ability id.
   *Verify in game:* Revelators with Pyre against a second client (UEE). Pyre starts with its cargo on its tile;
   hovering or clicking the cargo hovers or selects Pyre, both outlined. Move Pyre around its cargo: the cargo stays.
   Move Pyre three tiles in a line: the cargo follows a tile behind, a flame appearing on each tile it moves off, and
   Pyre isn't hurt. A tile Pyre could only reach by leaving the cargo on an allied unit isn't offered; Pyre takes its
   cargo up stairs. Moving Pyre back over its flames hurts it, 5 for each flame it or its cargo enters. On the second
   client, a unit moving onto or over the flames, or starting its action on them, loses 5 health. At the start of
   Pyre's next action the flames vanish. The second client attacks the cargo in melee and at range and aims an ability
   at it: Pyre takes them, with its armour, as the preview said. Killing Pyre removes its cargo and its flames. Save,
   load: the same.
   *Done:* Pyre's data (`WallOfFlamesSearch`: units only, on entering and on action start; `WallOfFlamesCreateEntity`
   applying `WallOfFlamesBuff`; `CargoDestroyBuff` with `CargoDestroy`; the descriptions), `WallOfFlames` on Pyre and
   Pyre among the Revelators' starting units; the cargo's sprite (`pyre cargo_part`, anchored at its box's foot, 5, 8);
   filters judge an entity standing for an actor as that actor (`FilterEvaluator`), so the unit-only flames reach the
   cargo (the bots found structures placed onto flames destroyed by them when the search had no filter); engine:
   `DoodadNode` draws a sprite look like a unit's (renderer, elevation, the drag animated step by step with Pyre's
   move, `Entities.EntityMoving` until every moving view finished), occupying sprite doodads hovered by their sprite,
   hovering the cargo outlines Pyre too and clicking it selects Pyre (`Entities.StandsFor`), the attack preview through
   the core. Smoke save `wall-of-flames.save` (a bot game's first 5 turns). Placeholder flames (a patch) stay flat on
   high ground until step 6 makes them sprites.

6. **The flames' look and the tether** (assets, visual data, engine; experimenting with the user). Design 7, items 2 to
   4, and design 6's raised doodads (visual-identity.md, "From an image to what the game draws"). The smoke test stays
   clean (step 5's save replays the flames).
   *Verify in game:* on both clients, flames fading in behind the cargo, burning in their loop, and fading out at
   Pyre's next action, on low and high ground; the tether following Pyre and its cargo as they mirror and turn; once at
   each animation speed setting.
   *Done:* the flames' look, `pyre flames indexed 1x1.png`: three 16×16 frames cut along `fire 1` #3, straightened onto
   the tile, shrunk to 11×11 and reduced to the 130% palette's fire colours. They are drawn smaller and see-through at
   the user's request (2026-12-23; `Opacity` 0.45), fading in over 1 step and out over 2. Sprites gained frames
   (`SpriteSheet`, `FrameLoop`), `Opacity` and `Fade` transitions (a disappearing one plays on after its entity). An
   entity appearing where moving views have yet to pass appears once the last leaves its tile, so flames show behind
   the cargo, not under it or ahead of it with Pyre. Doodads that don't occupy space lie on the ground: static (drawn
   below whoever stands there) and outlined only when highlighted, since a column of outlined flames read as a mess.
   The tether is a generated line (`Link` on the tether's visual, `TetherNode`), #909aa5 from the cargo's hook (8, 6)
   to the hauler's hand (8, 10), sagging 1; Pyre turns away from its cargo and the cargo towards Pyre while neither
   moves. Seen in the game by screenshots, also with Pyre taking its cargo up onto the Citadel and back down (a save
   scripted on the real content): the flame left on the Citadel's top stands raised there, and in the flattened view
   drops with the high ground onto its tile. Next to each other the two sprites overlap, so the line is only 3–6 pixels
   long and mostly hidden. Whether to keep it, draw it otherwise (the `tether_part` sprite) or drop it is the user's
   call after trying it. The buffs and the tether keep the ability's icon (the user, 2026-12-23).
   Fixed after the user's check in game (2026-12-23): hovering Pyre at its start (its cargo on its tile) or its cargo
   showed no reach (the tile's last entity was the cargo); flames on low ground inside the Citadel's footprint were
   drawn over it (a point compared with a structure's line is a toss-up inside the footprint: now what lies on the
   ground is below whatever stands over its tile, and a doodad on high ground above what provides it); the hovering
   panel named the flames first while showing an actor's stats; and a unit killed by flames on its move died at the
   move's end (the Gorger in the user's save blew up beside its target): moves are now made in parts, stopping where a
   doodad destroys the unit (scenario I16 checks where).
7. **Clean-up** (always last, `/implementation-plan`): what lasts into gameplay-systems.md (doodads on high ground,
   occupying and moving doodads, the tether, the chain through created entities, `EntityLeftTile`, the new collision
   flags, durations on doodads, the decided rules), architecture.md ("Movement and occupation": followers, occupying
   doodads), data-pipeline.md (the tether's look, raised doodads, animated sprites and their fades), testing.md (the
   hauler, its cart and embers); delete this plan and its references; trim the context files.

Step 1 comes first, then 2; steps 3 and 4 both need 2 but not each other; 5 needs 2 to 4; 6 needs 5.

## Later (not in this plan)

- Pyre's Phantom Menace (through enemy units; the cargo dragged after it, its stop still a free tile).
- Parasite's tether: a unit tethered on its source's tile (dragged already), damage shared between two healths, whether
  being dragged counts as a move of its own (for its passives, the metrics) and what it may do on its own.
- The other doodads' needs (gameplay-systems.md, "Known gaps"): stats copied from their source (the Cannon, the Omen's
  rendition with its own health), periodic effects (the Vessel), revealing tiles (the Radar).
