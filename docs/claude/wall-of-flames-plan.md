# Plan: Pyre's Wall of Flames (`AbilityId.Pyre.WallOfFlames`): the cargo and its flames

Status: **decisions recorded (the user, 2026-12-22); four questions left before step 1. Nothing is implemented.**

## Goal

The Revelators' Pyre gets Wall of Flames as its description says: "The cargo leaves a path of flames when moved, which
stay until the start of the next Pyre's action or until death. Any unit which starts its turn or moves onto the flames
receives 5 Melee Damage." Pyre drags its cargo, a doodad tethered to it: the cargo follows Pyre onto the second-to-last
tile of each move, so Pyre only moves where the cargo has a tile to stand on afterwards, and the cargo stands for Pyre
in everything that targets or affects it. It is the second doodad content after the goo, and brings doodads on high
ground, occupying and moving doodads, the first tether and followers in the pathfinding, built generic for the other
doodads and Parasite's tether to extend.

Done when, on every peer, in saves and replays, played by the bots, covered by pathfinding tests and runner scenarios,
and drawn:
- Pyre is born with its cargo on its tile; each move drags the cargo onto Pyre's second-to-last tile, high ground
  included, and Pyre is offered only the moves that leave the cargo a tile to stand on;
- the cargo stands for Pyre: attacks and abilities can target it, whatever reaches it reaches Pyre (once), it goes with
  Pyre, and selecting it selects Pyre;
- once Pyre's move is done, flames appear on the tiles the cargo left; a unit, Pyre included, moving onto or over them
  or starting its action on them takes 5 Melee Damage, credited to Pyre; the flames go at the start of Pyre's next
  action or when Pyre dies.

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
| `WallOfFlamesBuff` (`Buff`: ends `StartOf.Next.Action` with final effect `WallOfFlamesDestroy`; trigger `OriginIsDestroyed` → `WallOfFlamesDestroy`, removed then) | A duration in actions counts its owner's actions (`EndsAt`), and a doodad never acts, so it would never end. The Vessel's fortification and the Cannon's danger zone count actions on a doodad too |
| `WallOfFlamesDestroy` (`Destroy`), `WallOfFlamesDamage` (`Damage`, 5 Melee) | Work; damage from a doodad's chain is credited to the closest actor before it (Pyre) |
| Visuals | Pyre's look is already the hauler alone (`pyre hauler_part indexed 1x1.png`); the cargo and the chain exist as sprites; both doodads are `Patch.Placeholder`; the ability's icon exists (the behaviours reuse it) |

- Pyre's other ability, Phantom Menace (moving through enemy units, research Questionable Cargo), isn't in this plan.
- The other tether in data is Parasite's `ParalysingGraspTether` (leash 0, on a unit, both with health): not in this
  plan, but nothing here may block it.

## Decisions (the user, 2026-12-22)

1. **The cargo stands for Pyre, "for all purposes".** Attacks and abilities can target it, and whatever reaches it (an
   attack, an ability, an effect, an area, a collision) reaches Pyre instead, once even when it reaches both. Attacks
   on it use Pyre's armour (and its attributes, shields and interceptions: the cargo has no stats of its own). It is
   destroyed with Pyre. Read from this: hovering or clicking the cargo hovers or selects Pyre, both outlined; the cargo
   is no ground cover (doodad stacking stays between the other doodads: goo can land on its tile, it can be created on
   goo); Pyre still sees, acts and moves from its own tile.
2. **The cargo starts on Pyre's tile**, until Pyre first moves.
3. **The cargo follows Pyre onto high ground.** Flames are left wherever the cargo goes, and their search (data: its
   height and trigger flags) decides whom they hurt and when. So doodads get a level.
4. **Flames hurt every unit, Pyre included, and appear once Pyre's move is done** (Pyre's and its cargo's), so the cargo
   starting on Pyre's tile doesn't burn Pyre when it moves. Their search's flags, from the description: moving onto or
   over flames (`AppliedOnEnter`) and starting an action on them (a new flag, planned actions included).
5. **Durations counted in actions on a doodad count the actions of the closest source actor in its effect chain** (back
   through the chain's sources to the first actor): the flames end at the start of Pyre's next action, their data as
   it is.

## Open questions (with the recommendation)

1. **A flame appearing under a unit.** (a) It doesn't hurt the unit: flames hurt whoever moves onto or over them or
   starts its action on them, as their description says; the goo keeps hurting what it lands or grows on through a flag
   of its own (`AppliedOnLanding`, added to its search). (b) It hurts the unit (`AppliedOnEnter` counts landing today):
   Pyre burns when it steps onto its cargo's tile (the cargo leaves a flame there), and allies Pyre passes through burn
   when the trail is laid under them. *Recommended: (a).*
2. **Leash length:** any `MaximumLeashRange` of 1 or more (tested with 1 and 2), or 1 only, a shortcut (other values
   refused by `RealContentTests`). Leash 0 (Parasite: two entities on one tile) is later either way.
   *Recommended: any.*
3. **The flames' look:** from the low flames (#4) of the concept art `doodads/fire 1.jpg`, orange as there, as flat
   single tiles; or its taller wall (#3); or the pink glow of the cargo's smoke in the Pyre concept.
   *Recommended: #4, orange.*
4. **The chain between Pyre and its cargo:** drawn as a link from `pyre tether_part` (a new kind of visual), or not
   drawn for now. *Recommended: drawn, in the visuals step.*

## Design

### 1. Pathfinding: a unit dragging a follower (`pathfinding/multipurpose` first, rule 8)

A move's destination needs today only that the mover can stand there. With a follower (an entity dragged `StepsBehind`
points behind the mover along its path; the cargo: 1) it also needs a path whose point `StepsBehind` before its end is
one the follower can stand on: the cargo can't stop where Pyre may only pass (an ally, a reservation), and may stop on
high ground (decision 3).

- **Library:** an optional `Follower(Guid Id, PathfindingSize Size, int StepsBehind)` for `GetAvailablePoints` and
  `FindPath`, and `CanStandOn` ignoring several entities (the mover and its follower both leave their tiles, so they
  swap places when the mover steps onto the follower's tile). A point is available when a path to it within range has,
  `StepsBehind` before its end, a point the follower can stand on; `FindPath` returns the cheapest such path, which may
  not be the shortest path to the point. Its cost: over the points m the follower can stand on, the cheapest cost to m
  (the mover's Dijkstra map) plus the cheapest way of exactly `StepsBehind` steps from m to the destination through
  points the team can pass, a bounded search backwards from each destination, so any leash of 1 or more works.
- **Tests** (`PathfindingPipelineTests`, region "Followers", drawn as grids, with CSV blocks for the user's sheet): open
  ground (the same destinations, plus the follower's tile: the swap); the step before a destination held by an ally or
  a reservation (another route if there is one, else not available); a dead end one tile wide; walled in (only the
  swap); up an ascendable (the follower stops on a step); a range only the blocked shortest path fits; leash 2; a path
  doesn't pass its destination twice.
- **Core:** `Movement` gives the library the unit's follower (its tether calculated for its pathfinding, design 3) in
  `GetAvailableMoves`, `GetMoveTargets`, `GetReach` and `RequestMove`; a core `Movement.FindPath(unit, to)` replaces
  the client's own call to the library for the path it shows (`ClientMap`), so the path shown is the path sent.

### 2. Doodads on high ground, occupying doodads

- **Levels** (decision 3): a doodad is on the level of the tile it is created on and covers that level's tiles at its
  positions (the goo stays on low ground by its validator); the cargo changes level as it moves. `CreateEntity`'s
  stacking is checked on that level. When the high ground under doodads goes, they drop to the low ground with the
  units there; the cargo's fall is Pyre's (decision 1: Pyre takes the fall damage once, even when both fall). Seen like
  the other doodads (a high ground tile is seen when the ground below it is).
- **Occupying (`OccupiesSpace`):** the data says it "imposes the same pathfinding rules as a Unit: no other Actor can
  end up on top of this Doodad, friendly Units can pass through but enemy Units cannot". An occupying doodad stands on
  its tile like a 1×1 unit: an occupant of the tile (not one of its doodads) and a pathfinding entity of its player's
  team (allies pass, enemies don't, nobody stops there). Moving, placing, teleporting and `TargetIsUnoccupied` treat
  its tile as occupied without a change of theirs.
- `BotChecks`: an occupying doodad occupies its tile and is in the pathfinding (others still never occupy); a tethered
  doodad may share its source's tile (decision 2); a doodad covers the tiles of its level.

### 3. The tether (core `Tether`)

- Core `Tether : Behaviour` (`Behaviour.Create`); its source is found from its `Source` location in its chain when it
  starts (`Location.Origin`: Pyre). It ends when its source is destroyed (the data's summary).
- **Following:** when its source moves along a path, its owner is moved along its trail (its own tile, then the
  source's path) to the point `MaximumLeashRange` steps behind the source's last one, never back past its own tile: the
  cargo ends on Pyre's second-to-last tile, on its level. This runs on every peer while the move's
  `UnitMovedAlongPathEvent` applies: no new event, no save version bump. A doodad moving is new: the core doodad leaves
  its tiles, moves, occupies its new tile and is reported as moved (relayed by the registry; the view shown through
  `IMapView`). The move's collisions run once both moved (design 5).
- **`CalculatedForSourcePathfinding`:** the source's moves take its owner as their follower (design 1). False is not
  implemented (no content has it).
- **Treated as its source** (decision 1): a new data field, `Tether.TreatedAsSource` (true on the cargo's tether), for
  design 4; the tethered entity is destroyed with its source. `SharedDamage` adds nothing to an entity treated as its
  source and stays for Parasite's tether.
- **`ExtendsSelection`:** design 6.
- A tethered unit (Parasite: leash 0, two healths) needs more: two units on one tile, damage shared between two
  healths. Later.

### 4. The cargo stands for Pyre (`Tether.TreatedAsSource`)

For being targeted and affected, Pyre stands on two tiles, its own and its cargo's; for moving it is a 1×1 unit with a
follower. One core resolution decides it: an entity stands for itself, a tethered entity treated as its source for its
source.
- **Targeting:** attacks and abilities aimed at the cargo aim at Pyre (`Doodad.CanBeTargetedBy`,
  `AbilityValidator.EntityCanBeTargeted`: a doodad standing for an actor is targeted like that actor, by enemies unless
  same-team combat is allowed). In range of the cargo's tile is in range of Pyre (`Combat.IsInRange` resolves what
  stands on a tile; melee reaches the cargo like an enemy unit). The attack is resolved against Pyre (armour,
  attributes, shields, interceptions, its triggers), the attack preview the same (`EntityNode.ReceiveAttack`, through
  the core).
- **Effects:** the targets an effect finds (aimed at the cargo, searching an area, colliding) are resolved before its
  filters, each once: an area covering Pyre and its cargo affects Pyre once; the cargo in goo contaminates Pyre; the
  cargo dragged onto flames burns Pyre.
- **Not covered:** vision (Pyre sees from its own tile), initiative, acting and moving.
- Bot: doodads standing for an actor are attack and ability targets (`RandomBot`); `CommandContracts`: targeting them is
  accepted (other doodads still a finding) and the result lands on the actor.

### 5. The flame trail and the flames

- **`EntityIsAboutToMove`** (`TriggerHandler`): for each tile an entity leaves on a move (its own, or dragged by its
  tether's source), in order; its effects aimed at a point land on that tile once the move is done, the mover's and
  what it drags (decision 4). So `CargoWallOfFlamesBuff` leaves a flame on every tile the cargo left.
- **Point effects given only an entity** (an on-birth effect gets its owner) aim at the entity's tile, on its level: the
  cargo is created on Pyre's tile (decision 2).
- **The flames' data:** their collision effect becomes a search, `WallOfFlamesSearch`: radius 0, `SearchHeight.All`
  (the flame's position on both levels; below a high ground tile is normally a structure), units of every player, on
  `AppliedOnEnter` and `AppliedOnActionStart`, dealing `WallOfFlamesDamage`. `WallOfFlamesCreateEntity` applies
  `WallOfFlamesBuff` to the flame; no level restriction (decision 3).
- **Collision flags** (`Collisions`): `AppliedOnActionStart` (new): when an actor starts an action (planned ones too),
  every doodad with this flag that it stands on, itself or through what stands for it, runs its search's effects on it.
  `AppliedOnLanding` (new, open question 1 (a)): on what a doodad is created or grows on, split from `AppliedOnEnter`
  and added to the goo's search, so the goo keeps its decided rule.
- **Durations counted in actions on a doodad** count the actions of the closest source actor in its chain (decision 5):
  the flames end at the start of Pyre's next action, before that start's other effects. "Until death" is already data
  (`OriginIsDestroyed`).
- **Within one move:** Pyre moves and its cargo follows; the move's collisions run once (Pyre entering a flame through
  itself or its cargo is hurt once); then the flames appear.
- The descriptions of the ability, the buffs and the doodads state the decided rules (e.g. "starts its action").

### 6. Seeing, hovering and selecting the cargo (engine)

- The cargo is drawn as a sprite (a doodad with a `Sprite` look already works through `EntityNode.Show`): hovered by
  its sprite like the actors (`Entities.GetTopEntity` takes occupying doodads), sorted with the units, raised on high
  ground like a unit, animated along its trail together with Pyre's move (one step behind; `Entities.EntityMoving`
  until both finished).
- Hovering or clicking the cargo hovers or selects Pyre, both outlined (`ExtendsSelection`; decision 1), also while an
  attack or an ability is aimed (no doodad can be hovered then today); the attack preview over it shows Pyre's damage.
- A doodad's patch on high ground is drawn raised to its tile's height (the flames).

### 7. Visuals (what exists, what to create)

Exist: Pyre's sprite cut in three layers of one 20×16 canvas, the cargo up-left of the hauler: `pyre hauler_part`
(Pyre's look today), `pyre cargo_part` (the cargo box, about 11×9 px) and `pyre tether_part` (a short chain); the uncut
`pyre indexed 1x1.png`; the ability's icon. Fire concept art: `doodads/fire 1.jpg` (four flames: 1 a swirl, 2 a burst,
3 a wall, 4 low flames). Only references, never sources: `fire 2.jpg` (a watermarked stock image), `fire 3.jpg`
(stock), `goo and fire.jpg` (a sprite sheet ripped from another game).

To create:
1. **The cargo's look:** `pyre cargo_part` as the cargo's `Sprite` with its own anchor (cropped to the box, or anchored
   in the canvas), replacing `Patch.Placeholder`; usable from step 5.
2. **The flames' look** (an image and visual data): a `Patch` of single tiles (the `Single` layout, variants side by
   side, chosen at random) derived from `fire 1` (open question 3), palette-indexed, flat on the ground so it never
   hides a unit, raised on high ground; `Appear` and `Disappear` transitions (e.g. `Scale` in, `Fade` out). Possible:
   each flame appearing as the cargo's sprite passes it (a delay along the trail: a new transition field).
3. **The chain** (open question 4): a tether's visual gets a link drawn between its entity and its source, from
   `pyre tether_part` (or a line in a palette colour), following both while they move: a new visual kind.
4. Optional: icons of their own for the tether and the flames' buff (they reuse the ability's icon).

No mark (the flames leave no lasting status) and no preview (a passive isn't aimed; the move's path already shows the
tile where the cargo stops).

### What still works when only the data changes (rule 6)

Another leash length (open question 2), another source location, another tether treated as its source, another trail
effect on `EntityIsAboutToMove` (a unit's too), other flame damage, durations, filters, height or collision flags,
another doodad occupying space (the Omen's rendition gets it for free), the passive on another unit, and every look
(visual data). Not implemented, with no content in play needing it: tethered units, `CalculatedForSourcePathfinding:
false`, attackable doodads with health of their own (buffs, `StatsCopiedFromSource`).

## Steps (one PR each)

1. **Pathfinding: followers** (`pathfinding/` only). Design 1's library part and its tests. *Verify:* both pathfinding
   test projects; the game doesn't use followers yet.
2. **Doodad levels, occupying doodads and the tether's following** (core, runner, engine plumbing). Designs 2 and 3
   (but `TreatedAsSource`), design 1's core part, point effects given an entity (design 5). Gameplay test blueprint: a
   hauler, a unit whose passive creates a cart on its tile at birth (an occupying doodad tethered to it, leash 1).
   Scenarios (F, new numbers): the cart created on the hauler's tile on every peer, with the same id; it follows to the
   second-to-last tile of each move (several moves in one action, the swap, up an ascendable); moves that would leave
   it no tile aren't offered and are refused; enemies can't pass it, allies can, nobody stops on it; no building placed
   and no teleport landing on it; a doodad created on high ground covers that tile and drops when the high ground goes;
   a save continued with a cart (`ScenarioBuilder.Continuing`). `BotChecks` and `CommandContracts` as in designs 2 and
   3 (a tethered entity ends `MaximumLeashRange` behind its source). Engine: the doodad's move shown, so nothing throws
   (the cart's view snaps to its tile). *Verify:* pure .NET tests, bot report.
3. **A doodad standing for its source** (data type, core, runner, bot). Design 4 and `Tether.TreatedAsSource`; the
   blueprint's cart gets it. Scenarios (G and H, new numbers): an enemy attacks the cart in melee and at range, the
   hauler takes it with its armour and bonus damage, the preview agrees; an ability aimed at the cart affects the
   hauler; an area covering both hurts the hauler once; the puddle under the cart muddies the hauler; an ally can't
   attack it unless same-team combat is allowed; the cart goes with the hauler. Bot upkeep as in design 4.
   *Verify:* pure .NET tests, bot report.
4. **The flame trail and flames** (core, runner, the goo's data). Design 5 but Pyre's data; the goo's search gets
   `AppliedOnLanding` (`data.json` regenerated, its scenarios unchanged). Gameplay test blueprint: the cart leaves
   embers (a doodad hurting units that move onto or over it or start their action on it, gone at the start of the
   hauler's next action or with the hauler). Scenarios (I, new numbers): embers on every tile the cart left, appearing
   once the move is done (the hauler moving off its shared start tile isn't hurt); a unit walking onto or over them, or
   starting its action on them, is hurt (credited to the hauler), the hauler too; a unit embers appear under isn't
   (open question 1); embers on high ground; gone at the start of the hauler's next action, not of anyone else's, and
   with the hauler. The step landing after the other of 3 and 4 adds the scenarios needing both (the hauler hurt once
   through its cart, the cart on embers when the hauler's action starts after another hauler's embers). *Verify:* pure
   .NET tests, bot report.
5. **Wall of Flames on Pyre, playable** (data, engine, bot, smoke save). Pyre's data (design 5, `TreatedAsSource` on
   `CargoTether`, the descriptions); `WallOfFlames` on Pyre and Pyre among the Revelators' starting units, for testing;
   design 6 with the cargo's sprite (design 7, item 1) and the placeholder flames; `data.json` and `visual.json`
   regenerated. Bot: the report shows the cargo following, targeted and attacked (the contracts of steps 2 and 3).
   Smoke test: a save with Pyre dragging its cargo (a bot game, `LOWAGE_BOT_SEEDS`), since the smoke saves cover every
   ability id.
   *Verify in game:* Revelators with Pyre against a second client (UEE). Pyre starts with its cargo on its tile;
   hovering or clicking the cargo hovers or selects Pyre, both outlined. Move Pyre three tiles: the cargo follows a step
   behind and stops on Pyre's second-to-last tile; once the move is done, flames appear on the tiles the cargo left,
   and Pyre isn't hurt. A tile reachable only past an allied unit standing right before it isn't offered; moving onto
   the cargo's tile swaps them; Pyre takes its cargo up stairs. Moving Pyre back over its flames hurts it, 5 for each
   flame. On the second client, a unit moving onto or over the flames, or starting its action on them, loses 5 health.
   At the start of Pyre's next action the flames vanish. The second client attacks the cargo in melee and at range and
   aims an ability at it: Pyre takes them, with its armour, as the preview said. Killing Pyre removes its cargo and its
   flames. Save, load: the same.
6. **The flames' look and the chain** (assets, visual data, engine). Design 7, items 2 to 4, and design 6's raised
   patches (visual-identity.md, "From an image to what the game draws"). The smoke test stays clean (step 5's save
   replays the flames).
   *Verify in game:* on both clients, flames appearing behind the cargo and vanishing at Pyre's next action, on low and
   high ground, the chain following Pyre and its cargo; once at each animation speed setting.
7. **Clean-up** (always last, `/implementation-plan`): what lasts into gameplay-systems.md (doodads on high ground,
   occupying and moving doodads, the tether and doodads standing for their source, `EntityIsAboutToMove`, the new
   collision flags, durations on doodads, the decided rules), architecture.md ("Movement and occupation": followers,
   occupying doodads), data-pipeline.md (the link, raised patches), testing.md (the hauler, its cart and embers);
   delete this plan and its references; trim the context files.

Step 1 comes first, then 2; steps 3 and 4 both need 2 but not each other; 5 needs 2 to 4; 6 needs 5.

## Later (not in this plan)

- Pyre's Phantom Menace (through enemy units; the cargo dragged after it, its stop still a free tile).
- Parasite's tether: a unit tethered on its source's tile, damage shared between two healths.
- Pyre facing away from its cargo (units don't flip by direction yet).
- The other doodads' needs (gameplay-systems.md, "Known gaps"): stats copied from their source (the Cannon, the Omen's
  rendition with its own health), periodic effects (the Vessel), revealing tiles (the Radar).
