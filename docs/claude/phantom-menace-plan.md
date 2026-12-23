# Plan: Pyre's Phantom Menace (`AbilityId.Pyre.PhantomMenace`): moving through units

Status: **decided (the user, 2026-12-23), except how the pathfinding searches a mover that passes units (the open
question below).** Step 1 can start once that is answered, since it doesn't need the Wall of Flames PRs; step 2 waits
for them (#163 to #167).

## Goal

Once the Revelators research Questionable Cargo, Pyre moves through units, as the passive's description says: "Can
move through enemy units (but not buildings)." Built generic: any unit carrying a buff with `MovesThroughEnemyUnits`
moves this way, whatever its size, faction, the buff's source or duration. The pathfinding gains what it lacks for
this: a mover that passes more than its team does.

Done when, on every peer, in saves and replays, played by the bots, covered by pathfinding tests and runner scenarios:
- before the research Pyre is blocked by enemy units like any unit; once its player has it (a Pyre born earlier too),
  its move targets, path, reach, melee reach and move cost take every unit of every team as passable;
- it never ends a move on a unit (nor, as today, on its cargo), and structures still block it as they block its team;
- its cargo follows by its leash, dragged through the units Pyre passes, and lands as in Wall of Flames: only on a tile
  it can stand on, so destinations leaving it anywhere else aren't offered and are refused;
- a path through units costs what the same path costs a unit when they aren't there.

## Where things stand

| Piece (data) | State |
|---|---|
| `PhantomMenace` (`Passive`, `hasButton`, research `QuestionableCargo`, on-birth effect `PhantomMenaceApplyBehaviour`) | Commented out on Pyre. Research-gated passives work: an owner born before the research gets its on-birth effects when its player gains it (`ResearchState.ResearchGained`) |
| `QuestionableCargo` (a selection of the Workshop's `Research`: 4 Scraps, 75 Celestium) | Works |
| `PhantomMenaceApplyBehaviour` (`ApplyBehaviour` of `PhantomMenaceBuff` on `Self`) | Works |
| `PhantomMenaceBuff` (`Buff` with the modification flag `MovesThroughEnemyUnits`) | `Buff.Start` puts the flag on its owner, but nothing reads it, so it silently does nothing (gameplay-systems.md, "Logic") |
| Visuals | The ability's icon exists (`icon_ability_phantom_menace.png`); the buff and the research use it too |
| Pathfinding | One graph per connector × team × size; a team's graph lets through what lets that team through (`PathfindingEntity.CanBeMovedThroughAt(point, team)`: allied units and occupying doodads, structures' walkable areas, passable reservations). No mover can pass more than its team does |

- The design document has nothing on Pyre (read 2026-12-23): the data's description and the decisions below are the
  rule.
- The Wall of Flames plan foresaw it: through enemy units, the cargo dragged after Pyre, its stop still a free tile.
- Pyre: 11 movement, a melee Kick reaching 1, ranged Fire Arrows reaching 2 to 5.
- Team-dependent rules in the content: the Revelators' Outpost and the UEE's Gate have closing ascendables (only their
  owner's allies enter from the low ground). The only reservation made today, a waiting `Teleport`'s (Camou's
  Infiltration), is held for a unit and passable by everyone.

## Decisions (the user, 2026-12-23)

1. **What Pyre passes:** every unit of every team, and occupying doodads of every team unless they act as structures
   (one standing for a structure blocks like it; Pyre's cargo stands for Pyre, so another Pyre's cargo is passed). A
   reservation held for a unit is passed too, also one that blocks. Structures (their walkable areas aside) and
   closing gates judge Pyre by its team, like any unit of its team.
2. **Melee reaches past units:** a melee distance over 1 goes where the unit can pass. It changes nothing for Pyre,
   whose Kick reaches 1.
3. **No extra cost:** passing costs the terrain's movement, like passing an ally.
4. **Pathfinding tests in a class of their own** (`PassageTests`, each scenario drawn above its test, like
   `FollowerTests`); the user's sheet and `PathfindingPipelineTests` are left alone.
5. **The descriptions stay** as they are ("never stopping" is implied).
6. **The cargo lands as in Wall of Flames:** it is dragged through units as over anything else and ends only where
   it can stand, and Pyre never ends on it nor where it stood. A destination leaving it on a unit (e.g. right past a
   line of units Pyre went through) isn't offered and is refused; one far enough beyond is.

## Open question: how the pathfinding searches a mover that passes units

**B** (recommended), passage-aware steps over the team's graphs: no new graphs. **C** (the user's question), a neutral
team: one more team's graphs, so 192 → 288 MB on a 100×100 map. **A**, a set of graphs per passage: a copy of every
team's graphs, so 192 → 384 MB. All three are described in design 1. The figures are per game; each AI seat runs a game
of its own.

## Design

### 1. Pathfinding: a mover's passage (`pathfinding/multipurpose` first, rule 8)

A mover gets a **passage** (a library value, none by default): `ThroughUnits` asks to pass more than its team does,
and each entity decides whether it lets such a mover through, since its pass rule gets the passage. In the game,
units, occupying doodads not acting as structures and reservations held for units let it through; structures and
closing gates judge it by its team (decision 1). An entity never blocks a mover for having a passage, so a passage
only adds to what a mover passes. Standing doesn't change: an entity's `CanBeMovedOnAt` keeps a passing mover off it
as it keeps everyone else off it. An entity given a rule without a passage (today's constructor stays) lets such a
mover through only as it would its team.

Options for searching a mover with a passage (measured 2026-12-23 on a 100×100 map, sizes 1 to 3: one graph takes
about 16 MB and 0.075 s to initialize, a quarter of that on 50×50; the content's two connectors (default, climbing
down) and two teams make 12 graphs, about 192 MB and 1.6 s per game instance, the player's game and each AI seat's):
- **A. Graphs per passage**, like the climbing connectors: `Configuration.SupportedPassages` comes from the content
  (every passage a buff in the content gives, like `MovementRules.ClimbingConnectors`), there are graphs per connector ×
  passage × team × size, and every query takes the passage as it takes the connector. Every rule of the graphs (sizes,
  high ground, ascendables, diagonals) applies at once. It doubles the graphs: 24, about 384 MB and 2.5 s. Every
  further passage or climbing combination multiplies them again.
- **B. Passage-aware steps over the team's graphs (recommended).** A mover with a passage is searched on its team's
  graphs, with steps of its own:
  - a point its team's graph has impassable is decided again for the passage (only those, since a passage only adds);
  - a diagonal step next to such a point is decided again (its corner rule reads the four points' passability for the
    mover);
  - each step costs what the graph would charge with the points' own terrain.

  One decision serves both the graphs (the pipeline, with no passage) and these steps: `PointShouldBeImpassable`
  without its accumulation, over the entities that block the mover, and `PointsShouldBeDiagonallyConnected` over a
  passability function. B has no memory or start-up cost. Per query, only the impassable points within range are
  decided again: for Pyre's 11 movement about 350 points are reached and a few dozen decided again, where a plain query
  takes about 1.8 ms today. B's risk is two paths deciding passability; the shared decision and the parity test below
  address it. Other kinds of movers would be further passages judged by the same decision: a flier's steps would also
  decide terrain again (a design of its own, with its climbing between levels).
- **C. A neutral team** (the user's question, 2026-12-23): one more team, whose graphs every unit that passes units
  is searched on, whatever its own team (all units passable, structures blocking). It costs one team's graphs rather
  than a copy of every team's: 18 graphs, about 288 MB and 2.05 s, half of A's extra with two teams and less with more.
  Other movers of the same kind could use it. But a team decides more than what blocks: the neutral graphs can't judge
  rules that depend on the mover's own team. The Outpost and the Gate close their paths to all but their owner's
  allies, so a neutral Pyre would either be kept out of its own Outpost's path or let into the UEE's Gate. The follow
  would also need Pyre's real team (its own cargo is an ally) apart from the graph's. A flier couldn't share it either:
  terrain is the same in every team's graph, so ignoring it needs a rule of its own anyway.
- D. Virtual teams (a twin team for each team's passing movers): A's cost, and a team would no longer mean a side.
  Rejected.
- E. Taking the passed entities off the team's graphs for the query and putting them back: no memory, but a query
  would change the shared graphs and run the occupation pipeline over every graph twice per entity taken off.
  Rejected.

With B, `GetAvailablePoints`, `FindPath`, `GetStepWeight` and `GetPointsInReach` take an optional passage. The
follower search takes the source's steps from it: the cargo is dragged through whatever its source passes (Wall of
Flames, decision 4) and still ends only where it can stand (decision 6). A mover with a passage and no follower gets
the same search over its own points (sharing the follower search's Dijkstra), cached like it. Searching stays as
today: only the requesting peer searches, and the others apply the path. With A or C, the same queries take the
passage, or are given the neutral team for the graph and the mover's team for its rules.

Tests (`PassageTests`, decision 4):
- through a line of enemy units, and not without the passage; through allies as before; through a third team's unit;
- not through a structure (only through its walkable area, as for everyone);
- the units' tiles available but not standable;
- through an entity that lets a passage through whatever its team (a reservation held for a unit), not through one
  that doesn't;
- the diagonal between two units open, the one between two structures still cut;
- up an ascendable through a unit on its steps; a closed enemy gate still closed, the mover's own team's open;
- a 2×2 mover through units; around high ground;
- melee reach past a unit (decision 2);
- with a follower: dragged through units; a destination right past a line of units not offered (the follower would
  land on one), one point further offered, the follower landing right past the line; a destination not offered when
  every path leaves the follower on a unit (decision 6);
- step weights equal to a plain mover's on the same steps (decision 3);
- the **parity property**: with the passage among units, the available points, paths and step weights are those of a
  mover without it on the same map with those units taken away (over the pipeline scenarios' maps and generated
  layouts, sizes 1 to 3, high ground and ascendables).

With A or C, the same tests apart from the parity one.

### 2. Core: a unit's passage

- `Unit.Passage`: through units while the unit has the modification flag `MovesThroughEnemyUnits` (which a buff puts
  on it for as long as the buff lasts), read at each query like `Unit.Climbing`.
- The pass rules take the mover's passage (decision 1):
  - `Unit` lets a mover through units pass, whatever its team;
  - an occupying `Doodad` too, unless it acts as a structure: it stands for one (`Entity.AimedAt` is a `Structure`;
    later e.g. the Omen's rendition of a structure, once `StatsCopiedFromSource` exists);
  - a reservation held for a unit (`Reservation.For` is a `Unit`) too, also one that blocks;
  - `Structure` and `Ascendable` judge it by its team.
- `Movement` (`GetAvailableMoves`, `FindPath`, `GetReach`, so also `GetMoveTargets` and `RequestMove`),
  `GameMap.MoveUnit`'s step weights and melee reach (`Unit.GetAttackTargetTiles`, decision 2) pass the unit's
  passage. Standing, the follow, the cargo's landing, the move's parts and collisions don't change.
- No new event and no save version bump. With A, `GameMap` also configures the passages from the content; with C, the
  neutral team.

### 3. What follows from rules already decided (nothing to build; scenarios check it)

- The cargo is dragged through the units Pyre passes and lands on a free tile (the follower search, decision 6). A
  flame is left on each unit's tile it moves off; it hurts that unit at the start of its action, never as it appears.
- A move is made in parts, so a part may end on a unit's tile where a doodad acts on entering (Pyre passing a unit
  standing in flames). As with allies today, Pyre is hurt there and goes on, or dies there with its cargo.
- A Pyre born before the research gets the buff when the research comes. Vision along the path, ranged attacks and the
  attack preview don't change.

### 4. Bots and checks

- No new ability type or command (it is a passive): no `RandomBot` case; the bots move to `GetMoveTargets`.
- `CommandContracts`: an accepted move whose path crosses an enemy unit's tile is a finding unless the unit has the
  passage.
- `BotChecks`: "two units on one tile" and "a unit on an occupying doodad" already catch a stop on a unit and a cargo
  left on one.
- `BotStatistics`: a signal counting moves that pass enemy units. The report then shows the bots use it (they play
  without research needs, so Pyre has it from birth) and points to a seed for the smoke save.

### 5. Engine and visuals

Nothing new is expected: the client shows the move targets, path and reach the core gives (`ClientMap` draws
`GetMoveTargets`, so units' tiles aren't highlighted). To look at in game: Pyre walking through enemy sprites and the
path drawn through them. The icons exist.

### What still works when only the data changes (rule 6)

The flag on any buff, so on any unit (any size, faction or number of teams), from any source (on birth, gated by
research or not, a temporary buff from an ability, gone when the buff ends), combined with climbing (another
connector) and with a tether (any leash, occupying or not, any size). Not implemented, with no content needing it:
other passages (e.g. flying, or through structures) and the other movement flags (`MovementDisabled`,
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
     - through enemy units, allies and a third team's unit; never stopping on one (its tile not a target, a move there
       refused);
     - an enemy hall's wall and a closed enemy tower path still block;
     - through an enemy cart (decision 1);
     - the cart dragged through units: right past a line of them the hauler can't stop (its cart would land on one),
       one tile further it can, its cart landing right past the line; a destination leaving the cart on a unit is not
       offered and is refused (decision 6);
     - the ox (2×2) through units;
     - a path through units costs what it costs once they are gone (the diagonal between two of them included);
     - an ember on an enemy's tile killing the hauler mid-move: it dies there, its cart goes with it, nothing is left
       on the enemy's tile;
     - melee reach past a unit (decision 2: a unit with the passage and a melee reach of 2);
     - a continued save (`ScenarioBuilder.Continuing`).
   - Core tests: the passage from the flag; each entity's pass rule (a doodad standing for a structure blocks; a
     blocking reservation held for a unit doesn't, one held for a structure does), since no content makes those.
   - Bots: the contract and the signal (design 4).
   - Data: `PhantomMenace` on Pyre (the descriptions stay, decision 5); `data.json` regenerated.
   - Smoke save: a bot game in which Pyre passes enemy units (`LOWAGE_BOT_SEEDS`, a seed the signal shows), since the
     smoke saves cover every ability id.

   *Verify:* pure .NET tests, the bot report (the signal, the new contract), the smoke test.
   *Verify in game:* Revelators (Pyre is among their starting units) against a second client (UEE), whose units stand
   in a line in front of Pyre: Pyre's move targets stop at them. Build a Workshop and research Questionable Cargo.
   Once it completes, Pyre shows the Phantom Menace buff and its targets reach past the line, never onto a unit. The
   tile right past the line isn't a target (the cargo would land on a unit); the one beyond is. Move Pyre there: its
   cargo is dragged through and lands right past the line, with flames left on the units' tiles, which hurt those
   units (5 melee damage) at the start of their actions. Pyre passes its own units as before, and can't pass a UEE
   structure. The second client sees the same moves. Save, load: Pyre still passes units.
3. **Clean-up** (always last, `/implementation-plan`): passages into architecture.md ("Movement and occupation"),
   gameplay-systems.md (the flag, the decided rules) and testing.md (`PassageTests`, the blueprint's passive); delete
   this plan and its references; trim the context files. If it falls due with Wall of Flames' clean-up (its step 7),
   one PR can do both.

Step 1 needs the open question answered; step 2 needs step 1 and the Wall of Flames PRs merged.

## Overlap with the Wall of Flames work

- Step 1 changes only `pathfinding/`, which none of the open Wall of Flames PRs (#163 to #167) touches.
- Step 2 builds on them: the tether's following, occupying doodads, the move in parts, Pyre's data, the hauler and the
  ox. Further Wall of Flames changes affect it only if they change how the cargo follows or lands, how a move is made
  in parts or what occupying doodads block (step 2's scenarios then adapt). Changes to looks, the flames' rules or docs
  don't.
