# Plan: Pyre's Wall of Flames (`AbilityId.Pyre.WallOfFlames`): the cargo and its flames

Status: **proposed (2026-12-22), waiting for the user's answers to the open questions; nothing is implemented.**

## Goal

The Revelators' Pyre gets Wall of Flames as its description says: "The cargo leaves a path of flames when moved, which
stay until the start of the next Pyre's action or until death. Any unit which starts its turn or moves onto the flames
receives 5 Melee Damage." Pyre drags its cargo, a doodad tethered to it: the cargo follows Pyre onto the second-to-last
tile of each move, so Pyre only moves where the cargo has a tile to stand on afterwards; enemies can attack the cargo,
which hurts Pyre (shared damage); selecting the cargo selects Pyre. It is the second doodad content after the goo, and
brings occupying, attackable and moving doodads, the first tether and followers in the pathfinding, built generic for
the other doodads and Parasite's tether to extend.

Done when, on every peer, in saves and replays, played by the bots, covered by pathfinding tests and runner scenarios,
and drawn:
- Pyre is born with its cargo; each move drags the cargo onto Pyre's second-to-last tile, and Pyre is offered only the
  moves that leave the cargo a tile to stand on;
- the cargo leaves flames on the tiles it leaves; a unit moving onto (or over) flames or starting its action on them
  takes 5 Melee Damage, credited to Pyre; the flames go at the start of Pyre's next action or when Pyre dies;
- enemies can attack the cargo in melee and at range, the damage going to Pyre; the cargo goes with Pyre;
- selecting the cargo selects Pyre.

## Where things stand

| Piece (data) | State |
|---|---|
| `WallOfFlames` (`Passive`, `hasButton`, on-birth effect `CargoCreateEntity`) | Commented out on Pyre. An on-birth effect gets its owner as target, but `CreateEntity` aims at a point and finds no tile ("There is no tile to create it on.") |
| `CargoCreateEntity` (`CreateEntity` of `PyreCargo`, initial behaviours `CargoTether`, `CargoWallOfFlamesBuff`) | `CreateEntity` works for doodads, given a tile |
| Doodad `PyreCargo` (`CanBeAttacked`, `OccupiesSpace`, `OnlyOneCanExist`) | Neither field works: a doodad blocks nothing and can't be targeted (`Doodad.CanBeTargetedBy`); doodads never move |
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

## Open questions (with the recommendation; to agree before step 1)

1. **Where the cargo starts.** (a) On Pyre's tile until Pyre first moves: it needs no free tile (also for a starting
   unit) and can look like the uncut Pyre sprite. (b) On the first free tile next to Pyre, in a fixed order, else (a).
   *Recommended: (a).*
2. **Who takes an attack on the cargo.** (a) Pyre, as if attacked itself: its armour, attributes (bonus damage),
   shields and interceptions; the cargo is more of Pyre to hit. (b) The cargo's own defences (none: no armour, no
   attributes), the damage then done to Pyre's health: the cargo is a weak spot. *Recommended: (a).*
3. **High ground.** (a) The cargo follows Pyre onto high ground (it stands on its level like a unit); flames only on
   low ground (`TargetIsLowGround` on `WallOfFlamesCreateEntity`, as for the goo). (b) Flames on high ground too:
   doodads get a level (patches drawn raised, searches at their level). (c) Pyre with its cargo stays off high ground.
   *Recommended: (a).*
4. **Whom the flames hurt.** "Any unit", own and allied too (like the goo), except Pyre (data: the flames' filters
   exclude the origin); otherwise Pyre burns when it swaps places with its cargo or walks back over its trail in the
   same action. Allies Pyre passes through get a flame under them as the cargo is dragged over their tile, and burn.
   Alternatives: enemies only; or everyone, Pyre too. *Recommended: any unit but Pyre.*
5. **Passing over flames** is moving onto them (as decided for the goo). *Recommended: yes.*
6. **"Starts its turn"** is starting its action, planned actions included (like the goo's damage). *Recommended: yes.*
7. **The cargo is no ground cover:** doodad stacking (`OnlyOneCanExist`, `AlliesCanStack`) stays between the other
   doodads, so goo can be thrown on the cargo's tile, a flame can be left under it and the cargo can be created on goo.
   Otherwise a Pyre born on goo has no cargo, and no flame can be left where the cargo stands. *Recommended: yes.*
8. **Durations counted in actions on a doodad count its creator's actions** (the closest actor before it in its chain,
   the actor its damage is credited to): the flames end at the start of Pyre's next action, the data as it is; the
   Vessel's fortification and the Cannon's danger zone are written the same way. Alternative: a new trigger event
   (the origin starts an action) in the flames' data. *Recommended: the rule.*
9. **Leash length:** any `MaximumLeashRange` of 1 or more (tested with 1 and 2), or 1 only, a shortcut (other values
   refused by `RealContentTests`). Leash 0 (Parasite: two entities on one tile) is later either way.
   *Recommended: any.*
10. **The cargo goes with Pyre** through data: a behaviour on the cargo triggered by `OriginIsDestroyed` destroys it,
    like the flames' buff. Alternative: a tether rule. *Recommended: data.*
11. **Selection:** clicking the cargo selects Pyre (its panel and commands), both outlined; selecting Pyre outlines its
    cargo too. *Recommended: yes.*
12. **The flames' look:** from the low flames (#4) of the concept art `doodads/fire 1.jpg`, orange as there, as flat
    single tiles; or its taller wall (#3); or the pink glow of the cargo's smoke in the Pyre concept.
    *Recommended: #4, orange.*
13. **The chain between Pyre and its cargo:** drawn as a link from `pyre tether_part` (a new kind of visual), or not
    drawn for now. *Recommended: drawn, in the visuals step.*

## Design

### 1. Pathfinding: a unit dragging a follower (`pathfinding/multipurpose` first, rule 8)

A move's destination needs today only that the mover can stand there. With a follower (an entity dragged `StepsBehind`
points behind the mover along its path; the cargo: 1) it also needs a path whose point `StepsBehind` before its end is
one the follower can stand on: the cargo can't stop where Pyre may only pass (an ally, a reservation).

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
  swap); onto an ascendable (the follower stops on a step); a range only the blocked shortest path fits; leash 2; a
  path doesn't pass its destination twice.
- **Core:** `Movement` gives the library the unit's follower (its tether calculated for its pathfinding, design 3) in
  `GetAvailableMoves`, `GetMoveTargets`, `GetReach` and `RequestMove`; a core `Movement.FindPath(unit, to)` replaces
  the client's own call to the library for the path it shows (`ClientMap`), so the path shown is the path sent.

### 2. Occupying doodads (`OccupiesSpace`)

The data: "imposes the same pathfinding rules as a Unit: no other Actor can end up on top of this Doodad, friendly
Units can pass through but enemy Units cannot."
- An occupying doodad stands on its tile like a 1×1 unit: an occupant of the tile (not one of its doodads), on its
  level (high ground when created or moved there), and a pathfinding entity of its player's team (allies pass, enemies
  don't, nobody stops there). Moving, placing, teleporting and `TargetIsUnoccupied` treat its tile as occupied without
  a change of theirs. When its high ground goes, it drops like a unit (no fall damage: no health).
- It is no ground cover (question 7). Seen like the other doodads.
- `BotChecks`: an occupying doodad occupies its tile and is in the pathfinding (others still never occupy); a tethered
  doodad may share its source's tile (question 1).

### 3. The tether (core `Tether`)

- Core `Tether : Behaviour` (`Behaviour.Create`); its source is found from its `Source` location in its chain when it
  starts (`Location.Origin`: Pyre). It ends when its source is destroyed (the data's summary); the cargo itself goes
  through data (question 10).
- **Following:** when its source moves along a path, its owner is moved along its trail (its own tile, then the
  source's path) to the point `MaximumLeashRange` steps behind the source's last one, never back past its own tile: the
  cargo ends on Pyre's second-to-last tile. This runs on every peer while the move's `UnitMovedAlongPathEvent`
  applies, after the source's own collisions: no new event, no save version bump. A doodad moving is new: the core
  doodad leaves its tiles, moves, occupies its new tile and is reported as moved (relayed by the registry; the view
  shown through `IMapView`).
- **`CalculatedForSourcePathfinding`:** the source's moves take its owner as their follower (design 1). False is not
  implemented (no content has it).
- **`SharedDamage`:** design 4. **`ExtendsSelection`:** design 6.
- A tethered unit (Parasite: leash 0, two healths) needs more: two units on one tile, damage shared between two
  healths. Later.

### 4. Attacking a doodad (`CanBeAttacked`) through a shared-damage tether

The data lets an attackable doodad take its health from buffs, `StatsCopiedFromSource` or a shared-damage tether. The
cargo is the third kind, the only one built now.
- `Doodad.CanBeTargetedBy`: an attackable doodad with someone to take its damage (its shared-damage tether's source)
  can be attacked by its enemies like any entity; abilities aimed at an entity keep refusing doodads
  (`AbilityValidator.EntityCanBeTargeted`).
- In range like any occupant (`Combat.IsInRange`); melee reaches it like an enemy unit (an enemy pathfinding entity),
  ranged anywhere within distance.
- Who takes the attack (question 2, recommended (a)): resolved in one core place (an entity's damage taker), used by
  `Combat.Apply`, the attack preview (`EntityNode.ReceiveAttack`, through the core) and damage effects aimed at the
  doodad (e.g. an attacker's on-hit damage). Other effects on it (e.g. Silent Assassin's silence) don't reach Pyre.
- Damage to Pyre "also done to the cargo" changes nothing: the cargo has no health.
- Bot: attackable doodads are attack targets (`RandomBot`); `CommandContracts`: attacking one is accepted (other
  doodads still a finding) and the damage lands on its source.

### 5. The flame trail and the flames

- **`EntityIsAboutToMove`** (`TriggerHandler`): raised for each tile an entity is about to leave on a move (a unit's
  own or a tethered entity dragged along), in that order, before it moves; the conditional effects get that tile as
  their point. So `CargoWallOfFlamesBuff` leaves a flame on every tile the cargo leaves.
- **Point effects given only an entity** (an on-birth effect gets its owner) aim at the entity's tile: the cargo is
  created on Pyre's tile (question 1).
- **The flames** (data): their collision effect becomes a search, `WallOfFlamesSearch` (radius 0, low ground, units
  but Pyre: questions 3 and 4) on `AppliedOnEnter` (moving onto or over them, or a flame left under a unit) and the new
  `AppliedOnActionStart`, dealing `WallOfFlamesDamage`. `WallOfFlamesCreateEntity` applies `WallOfFlamesBuff` to the
  flame and is refused on high ground.
- **`SearchTriggerFlag.AppliedOnActionStart`** (new, `Collisions`): when an actor starts an action (planned ones too),
  every doodad it stands on with this flag runs its search's effects on it.
- **Durations counted in actions on a doodad** count its creator's actions (question 8): the flames end at the start
  of Pyre's next action, before that start's other effects. "Until death" is already data (`OriginIsDestroyed`).
- Within one move Pyre moves first (colliding with the flames already there), then its cargo follows and leaves its
  flames behind Pyre.
- The descriptions of the ability, the buffs and the doodads state the decided rules (e.g. "starts its action").

### 6. Seeing, hovering and selecting the cargo (engine)

- The cargo is drawn as a sprite (a doodad with a `Sprite` look already works through `EntityNode.Show`): hovered by
  its sprite like the actors (`Entities.GetTopEntity` takes occupying doodads), sorted with the units, raised on high
  ground like a unit, animated along its trail together with Pyre's move (one step behind; `Entities.EntityMoving`
  until both finished).
- While an attack is aimed, an attackable doodad can be hovered (no doodad can today), and the attack preview over it
  shows what Pyre would take; never while an ability is aimed.
- `ExtendsSelection` (question 11). The hover panel lists the cargo with the tile's occupants.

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
   side, chosen at random) derived from `fire 1` (question 12), palette-indexed, flat on the ground so it never hides
   a unit; `Appear` and `Disappear` transitions (e.g. `Scale` in, `Fade` out). Possible: each flame appearing as the
   cargo's sprite passes it (a delay along the trail: a new transition field).
3. **The chain** (question 13): a tether's visual gets a link drawn between its entity and its source, from
   `pyre tether_part` (or a line in a palette colour), following both while they move: a new visual kind.
4. Optional: icons of their own for the tether and the flames' buff (they reuse the ability's icon).

No mark (the flames leave no lasting status) and no preview (a passive isn't aimed; the move's path already shows the
tile where the cargo stops).

### What still works when only the data changes (rule 6)

Another leash length (question 9), another source location, another trail effect on `EntityIsAboutToMove` (a unit's
too), other flame damage, durations or filters, another doodad occupying space or attackable through a tether (the
Omen's rendition gets occupying for free), the passive on another unit, and every look (visual data). Not implemented,
with no content in play needing it: tethered units, `CalculatedForSourcePathfinding: false`, attackable doodads with
health of their own (buffs, `StatsCopiedFromSource`).

## Steps (one PR each)

1. **Pathfinding: followers** (`pathfinding/` only). Design 1's library part and its tests. *Verify:* both pathfinding
   test projects; the game doesn't use followers yet.
2. **Occupying doodads and the tether's following** (core, runner, engine plumbing). Designs 2 and 3, design 1's core
   part, point effects given an entity (design 5). Gameplay test blueprint: a hauler, a unit whose passive creates a
   cart on birth (an occupying, attackable doodad tethered to it, leash 1, shared damage, destroyed with it).
   Scenarios (F, new numbers): the cart created on the hauler's tile on every peer, with the same id; it follows to the
   second-to-last tile of each move (several moves in one action, the swap); moves that would leave it no tile aren't
   offered and are refused; enemies can't pass it, allies can, nobody stops on it; no building placed and no teleport
   landing on it; the cart goes with the hauler; a save continued with a cart (`ScenarioBuilder.Continuing`).
   `BotChecks` and `CommandContracts` as in designs 2 and 3 (a tethered entity ends `MaximumLeashRange` behind its
   source). Engine: the doodad's move shown, so nothing throws (the cart's view snaps to its tile). *Verify:* pure .NET
   tests, bot report.
3. **Attacking a doodad through its tether** (core, runner, bot). Design 4. Scenarios (G, new numbers): an enemy
   attacks the cart in melee and at range, the hauler takes it as if attacked (armour, bonus damage), the preview
   agrees, an on-hit damage effect reaches the hauler, an ally can't attack it unless same-team combat is allowed, an
   ability can't target it. Bot upkeep as in design 4. *Verify:* pure .NET tests, bot report.
4. **The flame trail and flames** (core, runner). Design 5 but the data. Gameplay test blueprint: the cart leaves
   embers (a doodad hurting units that move onto or over it or start their action on it, gone at the start of the
   hauler's next action or with the hauler). Scenarios (I, new numbers): embers on every tile the cart leaves; a unit
   walking over them or starting its action on them is hurt (credited to the hauler); an ally the cart is dragged over
   is hurt; the hauler isn't; embers gone at the start of the hauler's next action, not of anyone else's, and with the
   hauler; none on high ground or on goo. *Verify:* pure .NET tests, bot report.
5. **Wall of Flames on Pyre, playable** (data, engine, bot, smoke save). The data of design 5 and questions 3, 4, 10;
   `WallOfFlames` on Pyre and Pyre among the Revelators' starting units, for testing; design 6 with the cargo's sprite
   (design 7, item 1) and the placeholder flames; `data.json` and `visual.json` regenerated. Bot: the report shows the
   cargo following and attacked (the contracts of steps 2 and 3). Smoke test: a save with Pyre dragging its cargo
   (a bot game, `LOWAGE_BOT_SEEDS`), since the smoke saves cover every ability id.
   *Verify in game:* Revelators with Pyre against a second client (UEE). Pyre starts with its cargo on its tile;
   hovering the cargo outlines it, clicking it selects Pyre (both outlined). Move Pyre three tiles: the cargo follows a
   step behind and stops on Pyre's second-to-last tile, leaving flames on the tiles it left. A tile reachable only past
   an allied unit standing right before it isn't offered; moving onto the cargo's tile swaps them. On the second
   client, a unit moving onto or over the flames, or starting its action on them, loses 5 health. At the start of
   Pyre's next action the flames vanish. The second client attacks the cargo in melee and at range: Pyre loses health
   as if attacked, as the preview said. Killing Pyre removes its cargo and its flames. Save, load: the same.
6. **The flames' look and the chain** (assets and visual data). Design 7, items 2 to 4 (visual-identity.md, "From an
   image to what the game draws"). The smoke test stays clean (step 5's save replays the flames).
   *Verify in game:* on both clients, flames appearing behind the cargo and vanishing at Pyre's next action, the chain
   following Pyre and its cargo, on low and high ground; once at each animation speed setting.
7. **Clean-up** (always last, `/implementation-plan`): what lasts into gameplay-systems.md (occupying, attackable and
   moving doodads, the tether, `EntityIsAboutToMove`, `AppliedOnActionStart`, durations on doodads, the decided rules),
   architecture.md ("Movement and occupation": followers, occupying doodads), data-pipeline.md (the link), testing.md
   (the hauler, its cart and embers); delete this plan and its references; trim the context files.

Step 1 comes first, then 2; steps 3 and 4 both need 2 but not each other; 5 needs 2 to 4; 6 needs 5.

## Later (not in this plan)

- Pyre's Phantom Menace (through enemy units; the cargo dragged after it, its stop still a free tile).
- Parasite's tether: a unit tethered on its source's tile, damage shared between two healths.
- Flames on high ground (question 3 (b)); Pyre facing away from its cargo (units don't flip by direction yet).
- The other doodads' needs (gameplay-systems.md, "Known gaps"): stats copied from their source (the Cannon, the Omen's
  rendition with its own health), periodic effects (the Vessel), revealing tiles (the Radar).
