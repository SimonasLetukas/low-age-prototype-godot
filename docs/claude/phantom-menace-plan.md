# Plan: Pyre's Phantom Menace (`AbilityId.Pyre.PhantomMenace`): moving through enemy units

Status: **proposed (2026-12-23), waiting for the user's decisions (open questions below).** Step 1 can start as soon
as the plan is agreed, since it doesn't need the Wall of Flames PRs; step 2 waits for them (#163 to #167).

## Goal

Once the Revelators research Questionable Cargo, Pyre moves through enemy units, as the passive's description says:
"Can move through enemy units (but not buildings)." Built generic: any unit carrying a buff with `MovesThroughEnemyUnits`
moves this way, whatever its size, faction, the buff's source or duration. The pathfinding gains what it lacks for this:
a mover that passes more than its team does.

Done when, on every peer, in saves and replays, played by the bots, covered by pathfinding tests and runner scenarios:
- before the research Pyre is blocked by enemy units like any unit; once its player has it (a Pyre born earlier too),
  its move targets, path, reach and move cost take enemy units as passable;
- it never ends a move on an enemy unit (nor, as today, on an ally or its cargo), and enemy structures still block it;
- its cargo follows by its leash, dragged over the enemies Pyre passes, and ends only on a tile it can stand on:
  destinations leaving it anywhere else aren't offered and are refused;
- a path through enemies costs what the same path costs a unit when they aren't there.

## Where things stand

| Piece (data) | State |
|---|---|
| `PhantomMenace` (`Passive`, `hasButton`, research `QuestionableCargo`, on-birth effect `PhantomMenaceApplyBehaviour`) | Commented out on Pyre. Research-gated passives work: an owner born before the research gets its on-birth effects when its player gains it (`ResearchState.ResearchGained`) |
| `QuestionableCargo` (a selection of the Workshop's `Research`: 4 Scraps, 75 Celestium) | Works |
| `PhantomMenaceApplyBehaviour` (`ApplyBehaviour` of `PhantomMenaceBuff` on `Self`) | Works |
| `PhantomMenaceBuff` (`Buff` with the modification flag `MovesThroughEnemyUnits`) | `Buff.Start` puts the flag on its owner, but nothing reads it, so it silently does nothing (gameplay-systems.md, "Logic") |
| Visuals | The ability's icon exists (`icon_ability_phantom_menace.png`); the buff and the research use it too |
| Pathfinding | One graph per connector × team × size; a team's graph lets through what lets that team through (`PathfindingEntity.CanBeMovedThroughAt(point, team)`: allied units and occupying doodads, structures' walkable areas, passable reservations). No mover can pass more than its team does |

- The design document has nothing on Pyre (read 2026-12-23): the data's description is the rule.
- The Wall of Flames plan foresaw it: through enemy units, the cargo dragged after Pyre, its stop still a free tile.
- Pyre: 11 movement, a melee Kick reaching 1, ranged Fire Arrows reaching 2 to 5.

## Open questions (with recommendations)

1. **How the pathfinding learns what a mover passes** (design 1): **B** (recommended), passage-aware steps over the
   team's graphs, no new graphs; or **A**, a set of graphs per passage like the climbing connectors. A is simpler but
   costs about 96 MB and 0.45 s more per graph set on a 100×100 map (today's two connectors: 192 → 384 MB per game,
   and the same again for each AI seat).
2. **What Pyre passes:** enemy units, yes. An enemy's occupying doodad (another Pyre's cargo): recommended yes, since
   the data says such a doodad "imposes the same pathfinding rules as a Unit" and the cargo is treated as Pyre for all
   purposes (the user, 2026-12-23). A reservation that blocks (a tile held for a unit coming there): recommended no,
   it isn't a unit. Structures (their walkable areas included) and closed gates: as for any unit of its team.
3. **Melee reach past enemies** (a melee distance over 1): recommended yes, reach goes where the unit can pass
   ("melee needs a path"). It changes nothing for Pyre, whose Kick reaches 1.
4. **Cost:** recommended the same as passing an ally: the terrain's movement cost and nothing more (the data says
   nothing).
5. **Pathfinding tests:** recommended a class of their own, `PassageTests`, each scenario drawn above its test, like
   `FollowerTests`, not in the user's sheet.
6. **Descriptions** (passive and buff): recommended "Can move through enemy units, but not structures, never stopping
   on them."

## Design

### 1. Pathfinding: a mover's passage (`pathfinding/multipurpose` first, rule 8)

A mover gets a **passage** (a library value, none by default): `ThroughEnemies` asks to pass entities of other teams,
and each entity decides whether it lets such a mover through. Its pass rule gets the passage: units and occupying
doodads let it through, structures and reservations judge the mover by its team only. An entity never blocks a mover
for having a passage, so a passage only adds to what a mover passes. Standing doesn't change: an entity's
`CanBeMovedOnAt` keeps a passing mover off it as it keeps everyone else off it. An entity given a rule without a
passage (today's constructor stays) lets such a mover through only as it would its team.

Options for searching a mover with a passage:
- **A. Graphs per passage**, like the climbing connectors: `Configuration.SupportedPassages` comes from the content
  (every passage a buff in the content gives, like `MovementRules.ClimbingConnectors`), there are graphs per connector ×
  passage × team × size, and every query takes the passage as it takes the connector. Every rule of the graphs (sizes,
  high ground, ascendables, diagonals) applies at once. Measured (2026-12-23, a 100×100 map, sizes 1 to 3, two teams):
  a graph set takes about 96 MB and 0.45 s to initialize, a quarter of that on 50×50. With the content's two connectors
  (default, climbing down), A doubles 192 MB to 384 MB and about 1.6 s to 2.5 s per game instance (the player's game
  and each AI seat's), and every further passage or climbing combination multiplies it again.
- **B. Passage-aware steps over the team's graphs (recommended).** A mover with a passage is searched on its team's
  graphs, with steps of its own:
  - a point its team's graph has impassable is decided again for the passage (only those, since a passage only adds);
  - a diagonal step next to such a point is decided again (its corner rule reads the four points' passability for the
    mover);
  - each step costs what the graph would charge with the points' own terrain.

  One decision serves both the graphs (the pipeline, with no passage) and these steps: `PointShouldBeImpassable`
  without its accumulation, over the entities that block the mover, and `PointsShouldBeDiagonallyConnected` over a
  passability function. B has no memory or start-up cost. Per query, only the impassable points within range are
  decided again: for Pyre's 11 movement about 350 points are reached and a few dozen decided again, where a plain
  query takes about 1.8 ms on 100×100 today. B's risk is two paths deciding passability; the shared decision and the
  parity test below address it.
- C. Virtual teams (a twin team for each team's passing movers): A's cost, and a team would no longer mean a side.
  Rejected.
- D. Taking the passed entities off the team's graphs for the query and putting them back: no memory, but a query
  would change the shared graphs and run the occupation pipeline over every graph twice per entity taken off.
  Rejected.

With B, `GetAvailablePoints`, `FindPath`, `GetStepWeight` and `GetPointsInReach` take an optional passage. The
follower search takes the source's steps from it: the cargo is dragged over whatever its source passes (Wall of
Flames, decision 4) and still ends only where it can stand. A mover with a passage and no follower gets the same
search over its own points (sharing the follower search's Dijkstra), cached like it. Searching stays as today: only
the requesting peer searches, and the others apply the path.

Tests (`PassageTests`, open question 5):
- through a line of enemy units, and not without the passage;
- not through a structure (only through its walkable area, as for everyone);
- enemy tiles available but not standable;
- the diagonal between two enemy units open, the one between two structures still cut;
- up an ascendable through an enemy on its steps; a closed enemy gate still closed;
- a 2×2 mover through enemies; around high ground;
- with a follower: dragged over enemies and ending on a free point; a destination not offered when every path leaves
  it on an enemy;
- step weights;
- the **parity property**: with the passage among enemy units, the available points, paths and step weights are
  those of a mover without it on the same map with those units taken away (over the pipeline scenarios' maps and
  generated layouts, sizes 1 to 3, high ground and ascendables).

With A, the same tests apart from the parity one.

### 2. Core: a unit's passage

- `Unit.Passage`: through enemies while the unit has the modification flag `MovesThroughEnemyUnits` (which a buff puts
  on it for as long as the buff lasts), read at each query like `Unit.Climbing`.
- The pass rules take the mover's passage: `Unit` and an occupying `Doodad` let a mover with a passage through
  enemies pass, whatever its team (open question 2); `Structure`, reservations and `Ascendable` judge it by its team.
- `Movement` (`GetAvailableMoves`, `FindPath`, `GetReach`, so also `GetMoveTargets` and `RequestMove`),
  `GameMap.MoveUnit`'s step weights and melee reach (`Unit.GetAttackTargetTiles`, open question 3) pass the unit's
  passage. Standing, the follow, the move's parts and collisions don't change.
- No new event and no save version bump. With A only, `GameMap` also configures the passages from the content.

### 3. What follows from rules already decided (nothing to build; scenarios check it)

- The cargo is dragged over the enemies Pyre passes and stops on a free tile (the follower search). A flame is left on
  each enemy's tile it moves off; it hurts that enemy at the start of its action, never as it appears.
- A move is made in parts, so a part may end on an enemy's tile where a doodad acts on entering (Pyre passing an enemy
  standing in flames). As with allies today, Pyre is hurt there and goes on, or dies there with its cargo.
- A Pyre born before the research gets the buff when the research comes. Vision along the path, ranged attacks and the
  attack preview don't change.

### 4. Bots and checks

- No new ability type or command (it is a passive): no `RandomBot` case; the bots move to `GetMoveTargets`.
- `CommandContracts`: an accepted move whose path crosses an enemy unit's tile is a finding unless the unit has the
  passage.
- `BotChecks`: "two units on one tile" and "a unit on an occupying doodad" already catch a stop on an enemy and a cargo
  left on one.
- `BotStatistics`: a signal counting moves that pass enemy units. The report then shows the bots use it (they play
  without research needs, so Pyre has it from birth) and points to a seed for the smoke save.

### 5. Engine and visuals

Nothing new is expected: the client shows the move targets, path and reach the core gives (`ClientMap` draws
`GetMoveTargets`, so enemies' tiles aren't highlighted). To look at in game: Pyre walking through enemy sprites and the
path drawn through them. The icons exist.

### What still works when only the data changes (rule 6)

The flag on any buff, so on any unit (any size, faction or number of teams), from any source (on birth, gated by
research or not, a temporary buff from an ability, gone when the buff ends), combined with climbing (another
connector) and with a tether (any leash, occupying or not, any size). Not implemented, with no content needing it:
other passages (e.g. through structures or through every unit) and the other movement flags (`MovementDisabled`,
`FullyDisabled`).

## Steps (one PR each)

1. **Pathfinding: passages** (`pathfinding/` only). Design 1 in the chosen option, with its tests. The game builds and
   plays as before (no entity has a passage rule yet). *Verify:* both pathfinding test projects; the game builds and
   the fast tests pass unchanged.
2. **Phantom Menace on Pyre, playable** (core, runner, bots, data, smoke save). Designs 2 to 5.
   - Gameplay test blueprint: a research-gated passive whose buff has `MovesThroughEnemyUnits` (like the scout's
     Grapple, with the research studied at the Core), on the hauler and on the ox.
   - Scenarios F (from F17):
     - blocked before the research and passing after it, a hauler born before it too;
     - never stopping on an enemy (its tile not a target, a move there refused);
     - an enemy hall's wall and a closed enemy tower path still block;
     - through an enemy cart (open question 2);
     - the cart dragged over enemies ends on a free tile; a destination leaving it on an enemy is not offered and is
       refused;
     - the ox (2×2) through enemies;
     - a path through enemies costs what it costs once they are gone (the diagonal between two of them included);
     - an ember on an enemy's tile killing the hauler mid-move: it dies there, its cart goes with it, nothing is left
       on the enemy's tile;
     - melee reach past an enemy (open question 3);
     - a continued save (`ScenarioBuilder.Continuing`).
   - Core tests: the passage from the flag, each entity's pass rule.
   - Bots: the contract and the signal (design 4).
   - Data: `PhantomMenace` on Pyre, the descriptions (open question 6); `data.json` regenerated.
   - Smoke save: a bot game in which Pyre passes enemy units (`LOWAGE_BOT_SEEDS`, a seed the signal shows), since the
     smoke saves cover every ability id.

   *Verify:* pure .NET tests, the bot report (the signal, the new contract), the smoke test.
   *Verify in game:* Revelators (Pyre is among their starting units) against a second client (UEE), whose units stand
   in a line in front of Pyre: Pyre's move targets stop at them. Build a Workshop and research Questionable Cargo.
   Once it completes, Pyre shows the Phantom Menace buff and its targets reach past the line, never onto an enemy.
   Move Pyre through: its cargo is dragged through and stops on a free tile, with flames left on the enemies' tiles,
   which hurt those enemies (5 melee damage) at the start of their actions. Pyre can't pass a UEE structure. The second client sees
   the same moves. Save, load: Pyre still passes enemies.
3. **Clean-up** (always last, `/implementation-plan`): passages into architecture.md ("Movement and occupation"),
   gameplay-systems.md (the flag, the decided rules) and testing.md (`PassageTests`, the blueprint's passive); delete
   this plan and its references; trim the context files. If it falls due with Wall of Flames' clean-up (its step 7),
   one PR can do both.

Step 1 needs this plan agreed; step 2 needs step 1 and the Wall of Flames PRs merged.

## Overlap with the Wall of Flames work

- Step 1 changes only `pathfinding/`, which none of the open Wall of Flames PRs (#163 to #167) touches.
- Step 2 builds on them: the tether's following, occupying doodads, the move in parts, Pyre's data, the hauler and the
  ox. Further Wall of Flames changes affect it only if they change how the cargo follows, how a move is made in parts
  or what occupying doodads block (step 2's scenarios then adapt). Changes to looks, the flames' rules or docs don't.
