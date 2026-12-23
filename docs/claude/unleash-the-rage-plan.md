# Plan: Big Bad Bull's Unleash the Rage (`AbilityId.BigBadBull.UnleashTheRage`): pushing units

Status: **proposed (2026-12-23), to be agreed with the user (decisions 3, 4, 7 and 8 are open); nothing started.**

## Goal

The Revelators' Big Bad Bull gets Unleash the Rage: its player picks one of the Bull's four sides, every unit next to
that side takes the Bull's melee damage and is pushed one tile farther, and a unit that can't be pushed there takes 5
Melee Damage more. The ability was written for a 2×2 Bull (its data still says "any two adjacent units", and its
target area is the eight tiles along a 2×2's sides); the Bull is 3×3 now, so a side is three tiles wide and the data
is adjusted to that. It brings the first `Force` effect (a push), built generic: any distance, any source of the
direction, pushed units of any size, what they drag, the doodads they enter.

Done when, on every peer, in saves and replays, played by the bots, covered by pathfinding tests and runner scenarios:
- the target area is the twelve tiles along the Bull's sides (three a side, no corners); aiming at any tile of a side
  picks that side, and the preview shows the side and whom it would hit;
- every unit of any player with a tile on that side takes the Bull's melee damage (Hardened Antlers: 8, 14 against a
  Giant) and, when it survives it, is pushed one tile straight away from the Bull, whole whatever its size, spending
  none of its movement;
- a unit that can't be pushed there (decision 2) stays and takes 5 Melee Damage more;
- a pushed unit drags what is tethered to it, enters the doodads on its way (Pyre's flames, Wondrous Goo), sees from
  where it lands, and what it drags leaves its trail.

## Where things stand

| Piece (data) | State |
|---|---|
| `BigBadBull` (size 3: 40 health, 1 melee armour, 9 movement, 25 initiative; Hardened Antlers 8 melee at 1, +6 against Giants; Giant, Biological) | Promoted at the Citadel (Promote Goons); the ability is commented out on it |
| `UnleashTheRage` (`Target`, action phase, cooldown until the end of the next action phase) | Its target area, a `Custom` of four 2-tile areas, is a 2×2's sides: on the 3×3 Bull the top and left areas miss their side's third tile, and the right and bottom ones lie inside the Bull. Its description says "any two adjacent units" |
| `UnleashTheRageSearch` (`Search` at the targeted `Point`, `Line(length: 1)`, low ground only, units of every player; effects: the damage, the force) | A line at a point is laid from the point as from a 1×1 entity in the default rotation (`ShapeExtensions`): it finds the targeted tile and the one right of it, whatever side was aimed at. Laid from an entity, a `Line` goes along the entity's rotation, as wide as the entity, and includes the entity's own tiles unless `IgnoreLength` is 0 (it would find the Bull) |
| `UnleashTheRageDamage` (`Damage`, `OverrideMelee`) | Works: sized by the initiator's melee attack against the target's attributes, then interception and armour once |
| `UnleashTheRageForce` (`Force`: from `Origin`, amount 1, on collision `UnleashTheRageForceDamage`) | No core class: `EffectChain.CreateEffect` has no case for it, so the chain gets a null effect and throws when the search runs it. Enabling the ability as it is would break at its first execution (activation validates only the search) |
| `UnleashTheRageForceDamage` (`Damage`, 5 Melee) | Works |
| Visuals | The Bull's sprite, `big bad bull indexed 2x2.png` (33×28 px), is drawn for a 2×2 footprint (a 3×3 one is 48×24 px); its concept art is `units/rev/big bad bull.png` (468×415). The ability's icon is `Icon.Placeholder`, without a preview |

- The design document has nothing on the Bull (read 2026-12-23): the data's description and the decisions below are the
  rule.
- Nothing else in the content uses `Force` or `Line`.
- The Bull is the only 3×3 unit (the pathfinding has graphs up to size 3); no bot game or scenario has played one yet.
- What a push can reuse: a unit's move is made in parts (`Movement.Apply`: doodads acting on entering act, a unit one
  destroys stops there, what is tethered is dragged, the tiles left are reported after the move); `Teleport` moves a
  unit spending nothing (`GameMap.TeleportUnit`).
- The Phantom Menace plan (decided, being implemented) changes the pathfinding's steps (passages) and `Movement`'s
  queries; this plan touches the same files.

## Decisions (proposed, each with the recommendation)

1. **A side is as wide as the Bull.** "Any two adjacent units" was the 2×2's side; on the 3×3 it is three tiles, and a
   unit with any tile there is hit once (a 2×2 on two of them too). The description names no number, so it stays
   right for another size: "Select one of Big Bad Bull's four sides. Every unit next to that side suffers Bull's Melee
   Damage and is pushed one tile farther. A unit that can't be pushed there, because the tile is occupied or
   impassable, receives 5 more Melee Damage instead."
2. **What stops a push:** a pushed unit moves only onto tiles it could stand on. Any unit (allies too: nobody stands
   on a unit), a structure's footprint (its walkable area aside), mountains, missing tiles, the map's edge, an occupying
   doodad (Pyre's cargo) and a reservation stop it. Only the pushed unit takes the extra damage; what stopped it is
   untouched (the description).
3. **Ledges** (open): (a, recommended) a push takes only a step the unit could take: on its level, up or down an
   ascendable, down a ledge only where its climbing allows it; a ledge it can't climb down stops it like a wall (the
   extra damage). (b) Pushed off a ledge it falls to the low ground, if it can stand there, with fall damage (half its
   maximum vitals, pure, as when its high ground goes) instead of the extra damage. For (a): one rule both ways, the
   one the pathfinding already decides, and no fall hurting more than the ability itself (a 40-health unit loses 20).
   With the Bull's data (low ground only) it never comes up for the Bull: it is a rule of `Force` in general.
4. **Pyre's cargo on the side** (open): filters judge the cargo as Pyre, so the search finds it. (a, recommended) Pyre
   takes the damage (once, also when Pyre is on the side too) and nothing is pushed: by the decided rule, effects
   reaching the cargo without aiming at it stay on it, and a doodad is moved only by its tether. (b) The cargo stands
   for Pyre here too: Pyre is pushed away from the Bull from its own tile, its cargo following by the leash.
5. **A push is a forced move spending nothing:** no movement or action is used and no game event of its own is sent
   (it runs while the ability's execution applies, the same on every peer). What is tethered to the unit follows by
   the leash (a push leaving it where it can't end is stopped, decision 2), doodads acting on entering act (a unit
   they destroy stops there), the unit sees from its new tiles, and the tiles left are reported after the push (Pyre
   pushed far enough to drag its cargo leaves flames). A unit's passage (Phantom Menace) doesn't apply: every tile of a
   push must be one the unit could stand on.
6. **Order:** the damage first, then the push; a unit the damage destroys isn't pushed. The units of a side are pushed
   one by one in the search's order (the same on every peer); pushed the same way out of one row, they can't block one
   another.
7. **The preview** (open; recommended): while aiming, the side's three tiles (where the search looks) and below them
   the tiles of the units it would hit (`SearchArea`, then `SearchArea` with `OnlyFound`). Where each would be pushed
   isn't shown: a new kind of preview, later if wanted.
8. **The Bull's look at 3×3** (open): (a, recommended) a new sprite from the concept art at the 3×3 scale (about 48 px
   wide), `big bad bull indexed 3x3.png`, with its anchor, in a step of its own with the user; (b) the 2×2 sprite
   stays until the art is redone.

## Design

### 1. Pathfinding: pushes (`pathfinding/multipurpose` first, rule 8)

Where a push may take a unit (what it can stand on, high ground, its follower) is the pathfinding's to decide. The
library gains `GetPushPath(from, direction, length, connector, team, size, follower)`: the points a push takes the
entity through, one step at a time towards the direction (one of the eight, to the neighbouring position), stopping
before the first step it can't take, and whether something stopped it. A step is taken when:
- it connects the two points for the entity's connector (a finite `GetStepWeight`: on its level, along an ascendable,
  climbing only as the connector allows, the diagonal corner rule as for moves); where a position has both levels, the
  step enters the one its own level connects to first;
- the entity can stand on the point it enters (`CanStandOn`, ignoring itself and its follower);
- its follower, following by the usual follow, may end where that puts it (`Follower.MayEndAt`).

Tests (`PushTests`, each scenario drawn above its test like `FollowerTests`; not in the user's sheet): one step and
two in each straight direction and a diagonal; stopped by an enemy and by an ally, by a structure but not its walkable
area, by a mountain, the map's edge, an occupying entity, a passable reservation; stopped after the first of two
steps; a 2×2 and a 3×3 pushed whole, and stopped when one tile of the footprint is blocked; up an ascendable's steps;
off a wall's top: stopped with the default connector, down for a climber (decision 3a); into a closed enemy gate
stopped, an allied one open; diagonally between two blocked points stopped; with a follower: dragged once out of its
leash, staying while within it, stopped when it would end on an ally.

### 2. Core: a line at a point, and `Force`

- **A line at a point** (`ShapeExtensions`, `Search`): a `Line` searched at a point, with an initiator entity, is laid
  from the initiator towards the point: along the initiator's side the point lies beyond (the side it is farther
  beyond; at a corner, equally far beyond two, the side along X), as wide as that side, `Length` tiles out
  (`IgnoreLength` as today). So the side of an initiator of any size is one rule, with no rotation. A line without an
  initiator, or at an entity or its initiator, stays as today (along the entity's rotation). `Search.LookAround`, what
  previews show (`Areas.OfSearch`), lays it the same way, and a preview of such a search is drawn where it looks rather
  than anchored on the hovered tile (`PreviewAnchoring` moves an area by its top-most tile, which a side doesn't keep).
  Tests in `IShapeExtensionsTests`.
- **`Force`** (a core class, registered in `EffectChain.CreateEffect`): for each unit it targets (its default,
  `Entity`), the direction is away from `From` (an entity's footprint or a tile): on each axis the sign of the gap
  between them, 0 where they overlap, so straight from a side and diagonal from a corner; none when they overlap
  (nothing happens). It pushes the unit `Amount` steps (`GetPushPath`) as a forced move, then, if something stopped it,
  runs `OnCollisionEffects` once with the unit as their target, after whatever steps it took. Other entities aren't
  moved (decision 4a); nor is a unit being destroyed.
- **The forced move** (`Movement`, through `IEffectHost` like `Teleport`): `Apply`'s move in parts takes a path and
  whether it spends; a push spends nothing (`Entity.MoveAlong` rather than `Unit.Move`), so its parts, collisions,
  drag and tiles left are a move's, and the unit is reported as moved with 0 movement (as after a teleport).
- `IMapView` shows the push as a slide over its steps (`ShowPushed`, or `ShowDragged`'s slide for any entity drawn as a
  sprite); the runner's view records it.
- No new game event and no save version bump.

### 3. Bot and checks

- `RandomBot` already aims target abilities at tiles in reach: nothing new to command, no new weight.
- `CommandContracts`: after an execution with a push, each unit it moved stands where `GetPushPath` put it on every
  peer, and one it stopped has had its collision effects.
- `BotChecks`: pushed units stand where they can stand; the occupation checks should already catch a unit on another
  or off the terrain (add a check if they don't).
- The Bull among the Revelators' starting units for testing (starting units are how the bots reach new content): the
  first 3×3 unit in bot games, so the report may show 3×3 bugs that aren't the push's (placement, movement, high ground
  judged by its primary point, architecture.md's open question): fix them or register them.

### 4. The Bull's data and visuals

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
- Visual data: the ability's preview (decision 7); its icon stays `Icon.Placeholder` unless the user wants one; the
  Bull's sprite (decision 8).

### What still works when only the data changes (rule 6)

The side follows the initiator's size (the line), so a pusher of another size needs only its target area, a list of
tiles in the data. Also: another push distance (tile by tile, stopping where blocked), another source of the direction
(`From`: any location, the push going away from it, diagonally from a corner), other collision effects, filters,
heights and damage, a push in another ability or a passive, pushed units of any size with what they drag, and the
doodads they enter. No code names content or uses its numbers. Not implemented, with no content needing it: pushing
doodads or structures, a push with a passage, falling off a ledge (with decision 3a).

Considered and not chosen:
- **Turning the Bull to the chosen side** (its `Rotation`) and laying the line along its facing: a unit's facing would
  become a rule (today only placement turns an actor), for one ability; a line at a point needs no new state.
- **A shape for an entity's sides** (the tiles along each side, no corners, as wide as the entity), so the target area
  never needs redrawing for another size: no other content needs it, and the `Custom` keeps the area the designer's.
  Worth it if a second side-aimed ability comes.

## Steps (one PR each)

1. **Pathfinding: pushes** (`pathfinding/` only). Design 1 and its tests. *Verify:* both pathfinding test projects;
   nothing in the game pushes yet.
2. **A line at a point and `Force`** (core, runner, bot, engine plumbing). Designs 2 and 3, but the Bull's data.
   Gameplay test blueprint: the ram, a 3×3 unit whose target ability shoves the units along the side of it the
   targeted tile is on (its melee damage, one tile, more damage when one can't be moved; numbers of its own), and the
   brute (2×2) shoving its side the same way. Scenarios (H, from H20):
   - every side of the ram: each unit there (its own, an ally's, an enemy's; a 2×2 whole) takes its melee damage and
     moves a tile away, keeping its movement; nothing on the other sides, no structure, not the ram; the brute's side
     is two tiles;
   - stopped by a unit behind (an ally's and an enemy's), a structure, a mountain, the map's edge, the cart and a
     reservation (the vault's wait): it stays and takes the extra damage, with its armour; the blocker is untouched;
   - high ground (decision 3): pushed up the tower's steps; off its edge stopped, a climber pushed down;
   - doodads: pushed into a puddle (muddied), onto embers (hurt; one they kill dies there); the hauler pushed drags its
     cart once out of its leash; the cart on the side (decision 4a: the hauler hurt once, nothing moved);
   - a unit the damage destroys isn't pushed; a save continued after a shove (`ScenarioBuilder.Continuing`).
   The engine shows the push (the runner's view records it, so nothing throws). *Verify:* pure .NET tests, bot report
   (the push contract runs once the Bull is in play, step 3).
3. **Unleash the Rage on the Bull, playable** (data, visual data, engine, smoke save). Design 4: the target area, the
   search, the description, the ability on the Bull, the Bull among the starting units, the preview; `data.json` and
   `visual.json` regenerated. The push seen in the game (`/look-at-the-game`). Smoke save `unleash-the-rage.save` (a
   bot game with the Bull pushing), since the smoke saves cover every ability id.
   *Verify in game:* the Revelators (the Bull starts with them) against a second client (UEE). Select the Bull, then
   Unleash the Rage: the twelve tiles along its sides light up, three a side, no corners; hovering a side's tile
   previews that side and the units on it. Aim at a side with a UEE unit and free ground behind it: at execution it
   loses the Bull's melee damage (8 less its melee armour, 14 for a Giant) and slides a tile away, keeping its movement.
   A unit with a unit, a structure or a mountain behind it, or the map's edge, stays and loses 5 more (less its melee
   armour). Own and allied units on the side are hit too, units on the other sides aren't. A unit pushed onto Pyre's
   flames is hurt by them. Pyre's cargo on the side: Pyre is hurt, nothing moves (decision 4a). The ability is ready
   again after the next action phase. The second client sees the same; save and load: the same.
4. **The Bull's look at 3×3** (decision 8a; assets and visual data, with the user). From the concept art by the
   pipeline (visual-identity.md), sized and anchored on the 3×3 footprint, the 2×2 image removed. *Verify in game:*
   the Bull standing on its nine tiles, moving and pushing, on both clients.
5. **Clean-up** (always last, `/implementation-plan`): what lasts into gameplay-systems.md (`Force`, a line at a point,
   the decided push rules), architecture.md ("Movement and occupation": pushes), testing.md (the ram, `PushTests`);
   delete this plan and its references; trim the context files.

Steps 1, 2 and 3 go in that order; step 4 needs only step 3's data (or none: it can go alongside). Steps 1 and 2 change
what the Phantom Menace steps change (`MultipurposePathfinding.cs`, `Movement`): they start once those PRs are
merged, or branch from them.

## Later (not in this plan)

- A push preview: where each unit would go, and a look for one that would be stopped.
- Pushing doodads and structures, and falling off a ledge (decision 3b), if content wants them.
- A shape for an entity's sides, when a second side-aimed ability comes.
