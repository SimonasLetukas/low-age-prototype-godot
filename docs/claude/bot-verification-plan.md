# Bot plan: verification and an AI player

What the headless runner's bot games (`runner/LowAgeRunner/BotGame.cs`, played by the AI player of `ai/LowAgeAI`, see
testing.md "Bot games") verify in each game and how they report the problems they find. Agreed with the user on
2026-12-15: problems are logged into a report and the game goes on (it doesn't stop at the first one); start simple,
extend in the order below.

## Done

- **Logging instead of stopping:** a problem found in a game is recorded with its context and the game continues. Two
  exceptions: an exception thrown by the game ends that game (its state can't be trusted), and once a game's peers
  diverged, only the first divergence is described (later ones are counted). The other games still run.
- **Rule invariants, checked on every peer after every event it applies:**
  - resources: no stockpile below 0; a limited resource not above the storage it is stored as;
  - vitals: health and shields between 0 and their maximum; a complete entity that isn't being destroyed has
    health above 0;
  - action economy: no action count below 0;
  - occupation and position: placed entities inside the map; every tile an entity occupies lists it as an occupant
    and every occupant of a tile occupies it; no two units on the same tile; a unit on a structure's tile only where
    the structure lets it stand (walkable areas, high ground); a unit marked as on high ground stands on high ground;
  - references (2026-12-15): nothing in the game points to an entity that is gone: the initiative queue (after the
    actor in action, which stays at its front until its owner ends the action, also once destroyed), "targeted by"
    marks on entities and tiles (the marking ability's owner is in the game and has a queued focus on the target),
    queued ability foci (the entity built or targeted), build helpers;
  - abilities and behaviours (2026-12-15): an actor works only on its own abilities and only while they have a queued
    focus; cooldowns and behaviour durations not below 0; a behaviour listed on an entity is that entity's and not
    being destroyed; a behaviour that doesn't stack is on an entity once at most, and a stacking one's stack is
    exactly its instances on the entity;
  - defeat (2026-12-15): a defeated player has no entities in the game.
- **Invariants that depend on what came before or on the event just applied** (2026-12-15, `BotChecks.After`, one
  instance per peer): turns and phases only move forward; the actor whose action starts (right after
  `ActionPhaseStartedEvent` or `ActionEndedResponseEvent`) is in the game, complete, has health and has an action
  left; at those sync points (vision is updated when an action phase starts and after each action) every tile a
  player's complete actor with vision stands on is visible to the player; once the game is over, its shared state
  (`GameSnapshot`) no longer changes. Each is broken on purpose in `BotChecksTests`.
- **Command contracts** (2026-12-15, `CommandContracts`): the bot reports each command it gives (`RandomBot.Issuing`
  and `Issued`, with what it is about: `AiCommand`), and the runner checks that a command the game accepts takes effect
  on every peer once the session settled, and that a refused one says why:
  - a move ends on its target on every peer, each spending the same movement as the path cost when it moved the unit;
  - an attack is relayed, lands on every peer (the target takes damage from the attacker, possibly intercepted) and
    uses one of the attacker's attack actions;
  - an accepted ability is queued (or already executed), and a queued activation leaves its queue only for a reason:
    executed, its owner gone, the entity it builds or targets gone, or its player stopping it; a build's activation
    only once its building is complete, gone or stopped by its player, or while others keep building it (2026-12-16:
    being executed is no reason for a build, which executes every turn until its building is complete);
  - a placement is a candidate where it stood, then (when the planning phase ends, on every peer) placed there or
    cancelled for a conflict (and then gone);
  - cancelling a candidate refunds what placing it paid and gives the builder its ability action back; stopping a
    build empties the ability's queue, costs nothing and gives the action back.

  Each contract is broken on purpose in `CommandContractsTests`. The report lists how often each contract was checked
  ("Checks run"): in 300 games none was broken. A placement first ran into a conflict once UEE built (2026-12-16: 12
  in 300 games; before, only the Revelators placed, near their own start area); no activation leaves its queue
  because its target was gone (the looping target bug below kept them queued until fixed).
- **Liveness and runaways** (2026-12-15, `Liveness`, on the first peer's game and the session's log): once the
  session settled, every ability execution was acknowledged by every player (the server waits for that); an action
  phase takes at most as many actions as its initiative queue had actors; a turn with more than 1000 events (the
  busiest of 300 games had 65) is a runaway: the game is stopped (`RunawayException`) and reported with the three
  event types that dominate the turn. A game that stops progressing was already reported ("The bot game made no
  progress", and a session that doesn't settle). Each check is triggered on purpose in `LivenessTests`. Every turn is
  measured (events, dominant event types, time): the report lists the five slowest and the five busiest turns,
  reported rather than checked, since games run in parallel and times vary with the machine's load (the same 300
  games took between about 5 and over 10 minutes on different runs of the same code). In 300 games nothing was found.
- **Determinism and saves** (2026-12-15):
  - the same seed played twice gives the same event log: 2 games of every 20 (one in order, one with shuffled
    delivery, 30 of 300) are played again and their logs compared with every GUID (entity, event and game ids are
    random) renamed in the order it first appears (`BotGame.FirstDifference`), so ids alone never change how a game
    plays; the first differing event is reported;
  - the save is replayed and compared with the live game at checkpoints, not only at the end: the first peer's shared
    snapshot every 5 turns (when an action phase starts) and at the end; the save is replayed once per perspective, in
    steps (`SaveReplay.ReplayInSteps`), and the first checkpoint that differs is reported with the last one that
    still matched;
  - every relayed event survives a serialization round trip (`Session.Relaying`: serialized, read and serialized
    again gives the same JSON).

  `DeterminismTests` covers the log comparison, a seed played twice and the stepwise replay. In 300 games the 30
  replayed games played identically and every checkpoint matched; the round trip found a bug below (a targeted
  tile's point lost its terrain index, fixed).
- **Richer reports** (2026-12-15):
  - severity per kind of problem (crash, desync, replay mismatch, stall, rule violation, suspicious;
    `BotReport.Severity`), worst first in the summary;
  - problems across games: grouped by kind and what they point to (the subject's blueprint, an exception's first
    frame in the game, or an event type), with the number of games, the smallest seed and whether it is known; with
    the content hash in the header, a data-only regression points to its content item;
  - what led there, for each new problem when first seen (and one example of each known issue): each peer's last 8
    events and each bot's last 8 commands with their results, and the session's last 8 events about the subject's
    entity, in readable form (ids as blueprint and short id);
  - divergences and replay mismatches as entity and field differences (`SnapshotDiff`, e.g.
    `test-leader 3ed3de4c / Stats[StatType.Health].Current: 15.0 ≠ 13.0`), with the two snapshots and their full
    diff written next to the report;
  - a game's save (`game-<seed>.save`, loadable in the game: current game version and the content's hash) next to
    the report for every game with new problems, and for every game played with `LOWAGE_BOT_SEEDS`;
  - a one-line reproduction per problem: `$env:LOWAGE_BOT_SEEDS="<seed>"` plays just those games, as in the full run
    (same group weights and delivery), and writes their saves.

  `RicherReportTests` covers the snapshot differences, the report's order, groups, context and files, and a bot
  game's context and save.
- **Soak and signals** (2026-12-15): `tools/bot-soak/Invoke-BotSoak.ps1 [-Groups 10] [-GamesPerGroup 50]
  [-Minutes 0]` runs the bot games test with every game of its list (no time budget unless given): every game's seed
  is drawn at random for that run (`Random.Shared`, never the same games twice), and each group's bot weights too (the
  first group plays the defaults), with every check of the bot games; with a time budget, games not started by then
  are skipped. Since 2026-12-16 the regular run draws random games too (the user: the bot games are for finding new
  bugs, the scenario tests are the baselines): 10 groups × 50 games in a random order, started for 2.5 minutes (about
  3 minutes a run); `LOWAGE_BOT_FIXED=1` plays the earlier fixed games. It prints
  the report's summary and path, exit code 1 on new problems. A game is identified by its seed and its weights seed,
  and its reproduction line (`LOWAGE_BOT_SEEDS="<seed>:<weights seed>"`) plays it again exactly, writing its save;
  the regular run keeps its fixed seeds (group g's seeds g × 10000 + 1…, weights seed g). Every report (soak or not)
  ends with signals (`BotStatistics`, reported, not checked): game length, win rates per faction, abilities the bots
  use that were never accepted (with their refusal reasons), entities their builders offer that were never built,
  and the refusal reasons that dominate. `BotStatisticsTests` covers them. What the first soaks showed (2026-12-15,
  two soaks of 30 games, and the same in the regular 300 games; to look at with the AI work):
  - UEE never built: its Build (Battery Core) was never even tried, so 21 of the 32 entities the factions' builders
    offer were never built. First explained as "its structures need powered tiles", which was wrong (power isn't
    implemented; corrected by the user, 2026-12-16). The real causes, both fixed 2026-12-16: a build that can go
    anywhere on the map has no placement area (`PlacementPreview.PlacementArea` is empty), and the bot only tried tiles
    of the placement area, so it had none (it now picks among the ground tiles its player sees); and the runner's
    standard map had its scraps and celestium as single tiles, while a 2×2 collector or extractor needs two of its
    resource's tiles under it (they are pairs now). Since then UEE builds: 5 of the 32 are never built (the
    Revelators' Camou, Mummy, Parasite, Pyre and Shaman), 137 of 300 games end (74 before), and placements run into
    conflicts (12 in 300 games);
  - the Leader's One For All was never accepted (refused for range, or no targets found);
  - UEE won every game that ended; a third of all refusals is "Ability action is not available" (the bot tries
    abilities after its action is spent).

  While it runs, the script shows its progress (building, games played with the new problems so far, shrinking), as
  a progress bar and as a line every 10 seconds, so it is also seen when started from cmd
  (`powershell -File tools\bot-soak\Invoke-BotSoak.ps1 …`); the test writes it to a file
  (`LOWAGE_BOT_PROGRESS`).
- **Shrinking** (2026-12-15, off by default: `-Shrink` on the soak script, `LOWAGE_BOT_SHRINK=1` on the test, for when
  a problem needs focusing on). The game is event-sourced, so shrinking leaves out the bots' commands, never events:
  its events follow from its seed, its delivery and its commands, and each attempt replays the whole game from the
  start with the remaining commands. The bots' commands are recorded with references that survive a replay
  (`CommandScript`: an entity as the n-th of its owner and blueprint by creation token, or as the candidate a command
  placed) and given again at the same moments (`ScriptedBot`, through the AI's `IAiDecisions`, so the replay is
  checked like a bot game; a command whose entity isn't there is skipped). `Shrinker` keeps a cut when the same
  problem (kind and what it points to) still shows: delta debugging, the cuts of a round tried in parallel, the turn
  limit moving to the turn after the problem first shows. A full replay of the recorded commands plays the same game.
  After the run it shrinks, one game per kind of problem and what it points to (its smallest seed), the new problems,
  or with `-Seeds` every problem of those games (known issues too); `-ShrinkKind` keeps only kinds containing it.
  Each result goes next to the report: `shrunk-<seed>-<kind>.md` (the commands left, each with what became of it in
  the shrunk game) and its save. The result reproduces the problem; it doesn't explain it (leaving out a command also
  changes later random rolls, so some commands are only there to keep them), and becomes a handwritten scenario on the
  gameplay test blueprint once understood. Measured: game 68's unit inside a structure, 450 commands to 12 within 28
  turns (463 replays, 8.5 minutes); the turn-flow problem below, 385 commands to 17 within 14 turns (618 replays,
  6.5 minutes). `ShrinkingTests` covers the replay of every recorded command and a made-up problem shrinking to the
  two commands it needs.
- **Not checked, on purpose:** a behaviour's origin (the entity whose effect chain applied it) may be gone, since a
  behaviour can outlive its source (e.g. damage over time); action counts above their maximum can't happen (each is
  the maximum minus the actions done); "a player sees their own entities" holds by definition (`Vision.IsVisibleTo`
  is true for one's own entities), so the vision check looks at the tiles they stand on instead.
- **Game-level checks:** peers consistent at every sync point, the game progresses (it ends or reaches the turn
  limit), it reaches combat, its save replays to the same shared state from every perspective, and some games end.
- **Report:** one `report.md` per run (written under the temp folder, its path in the test output and the failure
  message): a summary, the groups (games, ended, average turns, games with new problems, weights), the games with
  problems and the problems grouped by kind, each with its count, the games it appeared in, and its first occurrence
  (game, turn, phase, peer, the event that was just applied, the entity by blueprint, owner, id and position, the
  values found and expected). Problems matching a known issue (`BotGames.KnownIssues`, each pointing to its entry
  below) are listed apart; the run fails on new ones. Every implementation task reads the report after its tests
  (CLAUDE.md, definition of done, step 2). Next to it, `games.md` lists every game's result and accepted commands
  (no durations), to compare two runs that should play alike.
- **Many bots** (2026-12-15): groups of games, each with its own varied weights (group 0 the defaults), of up to 30
  turns, all in parallel within `dotnet test` (~1.2 games/s on a 12-thread machine with the server GC, which the test
  project uses: the workstation GC halved it). The user asked for hundreds of groups × hundreds of games; the regular
  run is time-boxed instead (random games for about 3 minutes, see "Soak and signals"); longer runs: the soak script. A parallel game plays exactly like a
  sequential one (checked once, comparing their end states without entity ids).
- **Tests of the checks:** `BotChecksTests` breaks each invariant on purpose and expects its finding; a correct game
  has none.

## Found so far

- **Fixed (2026-12-16): a size 2 unit on high ground overlapped a structure without high ground** (soak of 48 games, game 117 with varied
  weights): the Revelators' Leader (2×2) stood on an Outpost's high ground (1×1) at (0, 3); its other three tiles were
  low ground, one of them inside the UEE Battery Core. Standing partly on an *ascendable* high ground (the Outpost has
  one) is intended: otherwise larger units would be at a big disadvantage, since enemies could easily hold such
  positions; standing partly on a pure high ground (without an ascendable) is not allowed (the user, 2026-12-15). The
  bug is the overlap with the Battery Core, a low ground entity providing no high ground: the pathfinding offered the
  point, and `Movement.CanStandOn` skipped covered tiles without a high ground tile at a high ground point. Fixed in
  the pathfinding first (the user, 2026-12-16: movement and occupation are the pathfinding's, look there first): its
  occupation step only checked the high ground points around entities with high ground of their own, so a footprint
  from a nearby high ground point never met a structure without any (nor did an enemy's high ground point meet a
  larger unit standing partly on it); it checks them around every entity now
  (`PathfindingPipelineTests`, complex scenario 10, both fail without the fix). In the core, `CanStandOn` checks the
  tiles the unit would occupy (on high ground the highest at each position, so the low ground where there is none),
  for what the pathfinding lets it pass but not stop on: an ally there
  (`MovementTests.ALargerUnit_ShouldNotStandOnHighGround_WhereItsOtherTilesCoverAnAllyOnTheLowGround`); that check
  is now the pathfinding's own (`CanStandOn`, see below).
- **Fixed (2026-12-16): a larger unit stepping off high ground overlapped an ally or a structure on the low ground** (300 bot games,
  2026-12-15: game 10005, the Leader stepped down from an Outpost onto a Slave; game 68, the Leader stepped down and
  kept covering the Outpost's tile). Cause: `Movement.CanStandOn` skips every covered tile the moving unit itself
  occupies at its current position (to ignore its own footprint), but it skips the whole tile, so whatever else stands
  there on the low ground is never checked; coming down from high ground, its footprint there includes low ground tiles
  with other entities. Fixed: it only ignores the moving unit itself among each tile's occupants.
  `MovementTests.ALargerUnit_SteppingOffAnOutpost_…` covers it. With both fixed, 300 bot games found no
  problem at all. Then (the user, 2026-12-16): a larger unit on the low ground may stand partly on an ascendable high
  ground too (an ascendable step connects to both levels), so where a unit can stop moved into the pathfinding
  (`IPathfinding.CanStandOn`, entities give it their `CanBeMovedOnAt`), and a unit occupies its pathfinding footprint
  (`TileGrid.GetOccupiedTiles`); when the high ground goes, such a unit occupies the low tile, without falling.
  Game 68's case (the Leader on the low ground, one tile still on the Outpost) is allowed now.
- **Fixed (2026-12-16): melee never reached an enemy on high ground, nor any enemy from high ground** (found by the
  tests of larger units on an ascendable, not by the bot games). Melee targets on high ground (and every target of a
  unit on high ground) had to be points the attacker could walk to within its melee distance, and an enemy's point is
  never walkable for its enemies, so only allies (with same team combat) could be hit there (`G3` covers an ally).
  Fixed in the pathfinding first: `IPathfinding.GetPointsInReach` follows the connections from each tile of the
  attacker's footprint; `Unit.GetAttackTargetTiles` uses it (and at first still let a unit with a
  tile on the low ground hit low ground tiles). `CombatTests.ALargerUnit_…_ShouldMeleeBothLevels` (both from the low
  ground and from the step) and `PathfindingPipelineTests.GetPointsInReach_…` fail without the fix. Then (the user,
  2026-12-16) melee always needs a path to its target, also for a distance over 1 (only ranged attacks ignore paths):
  the reach goes on only through points the attacker's team can pass, and melee goes by it alone. Before, a melee
  attack of distance 2 on the low ground hit through a structure or an enemy (as on `main`);
  `CombatTests.ALongerMeleeAttack_ShouldReachOnlyThroughWhatItsTeamCanPass` fails without it. Kept as intended (it
  passes with `main`'s rule too): a unit on high ground without a path down can't melee the low ground next to it, nor
  be meleed from there (`CombatTests.…OnHighGroundWithoutAPathDown_…`, for 1×1 and 2×2).
- **Fixed (2026-12-16): a looping targeted ability stayed queued on a target that is gone** (the references
  invariant, 300 bot games, 2026-12-15: 139 games, e.g. game 4, a Slave's Repair queued on a structure destroyed by an attack). Slave's Repair
  and Manual Labour are `Target` abilities that loop; a looping focus is requeued at the end of each action phase
  without cancelling it when its activation no longer validates (`ActiveAbilityLifecycle.HandleRequeuedFocus`:
  `Loops is false && invalid` cancels, a looping one is re-reserved), and `Target` doesn't cancel a focus when its
  target is destroyed (`ActiveAbility.OnEntityDestroyed` only cancels when the owner is destroyed). So the Slave keeps
  working on nothing: its ability action is reserved every planning phase and, since it works on an ability that
  consumes its action, it never gets its actions back, until its player cancels the repair. Fixed: a `Target` cancels
  its foci on an entity when it is destroyed, on every peer holding them, as its player would (refund and action
  included), except the focus whose own effects destroyed it. Scenario `H15_ALoopingTargetedAbilityWhoseTargetIs…`
  (the gameplay test blueprint's builder now tends a structure, healing it every turn) fails without the fix.
- **Fixed (2026-12-16): a targeted tile's pathfinding point lost its terrain index when serialized** (the serialization round trip, 300
  bot games, 2026-12-15: games 10076 and 10089, an `AbilityExecutionRequestedEvent` whose `TargetFocus.TargetTile` is
  a mountain or marsh tile). A focus on a tile carries the whole `MultipurposePathfinding.Point` (with its
  configuration); its `OriginalTerrainIndex` has an internal setter, which Newtonsoft doesn't set, so every other peer
  and every save gets 0 instead (e.g. 1). Points are compared by id, position and height, so play isn't affected
  today, but a rule reading that point's terrain or weight on another peer would see the wrong one, and each such event
  carries the pathfinding configuration. Fixed by making the point serialize faithfully (no change to the JSON, so no
  save version bump): `OriginalTerrainIndex` is read back (`[JsonProperty]`), and so is its configuration's
  `TerrainWeights` in the saved order (it was added to the defaults, another difference the report's first-difference
  excerpt didn't show). `DeterminismTests.ATargetedTilesPoint_ShouldSurviveASerializationRoundTrip_…` fails without
  the fix. Sending only the tile's position would also shrink these events (the configuration is about half of them),
  but changes the events' shape.
- **Fixed (2026-12-16): a build that can't be helped stopped after its first turn** (found by the user in the game: the
  UEE Battery Core's builds; the bot games never reached it, since UEE never built there: see the soak findings
  below, fixed the same day). Requeuing a build at the
  end of the action phase validates it again, and `AbilityValidator.HelpApplicableAndAllowed` took the builder itself,
  still listed among the building's helpers, for someone else helping: with `canHelp: false` that was refused, the
  requeue cancelled, and the building left unbuilt with nobody building it. Whether the builder spends its action
  played no part. The builder no longer counts as its own helper; the scenario `E6_ABuildThatCantBeHelped_…` (the
  gameplay test blueprint's hall producing an archer over turns) fails without the fix, and the command contracts now
  report a build that leaves its building unfinished with nobody building it.
- **Fixed (2026-12-16): an actor destroyed right after the previous action ended still got its action** (a soak, 2026-12-15: game
  1851770994 with the default weights; shrunk to 17 commands: in turn 13 the Citadel promotes a Slave and a Gorger,
  the Gorger's Fanatic Detonation runs when its action ends and destroys the Slave, which is next in the initiative
  queue, and the dead Slave's action starts). `TurnFlow.HandleEvent(ActionEndedRequestEvent)` removes the ended actor
  from the queue before the action's executions run; when one destroys the actor now at the queue's front,
  `OnActorDestroyed` takes it for the actor in action (whose owner ends it) and keeps it, but its action hasn't started
  (and the ended action's end was already requested, so nothing is requested). It needs the destroyed actor to be the
  same player's as the ended one (otherwise its owner's peer requests its end). Fixed: only the actor in action ends
  its action when destroyed (`ActorInAction`, not the queue's front); any other leaves the queue. Scenario
  `C12_AnActorDestroyedWhenTheActionBeforeItsEnds_…` (the gameplay test blueprint's new bomber, whose blast at the end
  of its action hurts its own builder next in the queue) fails without the fix.
- **Fixed (2026-12-16): a bot game's save failed through live delivery in the game** (the Godot smoke test on bot
  saves, 2026-12-15: game 68, `$env:LOWAGE_BOT_SEEDS="68:0"`, then `./tools/save-replay/Invoke-SaveReplay.ps1
  -SavesPath <the report's folder>`). Loading the save was clean, but delivering its events live (in random batches
  per frame) threw in `TurnFlow.HandleEvent(ActionEndedRequestEvent)`: an action end arrived while the client's
  initiative queue was empty. Not a game bug but the smoke test's: the live-delivered client didn't know it replayed a
  save, so its local player placed starting entities of its own, and the save's commands of that player were taken for
  ones made in this client (their focuses, reservations and payments supposedly already made), so from the first build
  on its state drifted from the game (a slave building in the game was not in this client, so it got an action), and in
  game 68 the drift ended in the crash. Fixed: the live delivery tells the game it replays a save
  (`GameEventQueue.ExpectSavedEvents`); the initiative queues of the live and the load replays are now identical, and
  game 68's save is a smoke test save (`bot-game-68.save`).
- **Fixed (2026-12-16): a larger produced unit was placed over a structure** (the first run with random seeds:
  game `842315898:358227729`; it was there before, hidden by the old `CanStandOn` known issue, which matched every
  unit inside a structure). The Citadel promotes units onto its walkable tiles; a Revelators Gorger (2×2) placed there
  covered a Depot next to it with another tile: the general placement rules only keep units off a unit's tiles, and a
  unit had no rule for where it can stand. Fixed with the pathfinding's answer: a unit is placed only where it can
  stand (`GameMap.CanStandWhereItIs`: its point is passable for its team and size, and `IPathfinding.CanStandOn`),
  in the placement preview and in starting placement. Scenario `E10_AStructure_ShouldNotPlaceALargerUnit_…` (the
  test hall trains a 2×2 brute now) fails without the fix.
- **Fixed (2026-12-16): units of a third team couldn't move** (found while fixing the entry above). The map set up
  the pathfinding for 2 teams (`MaxNumberOfTeams = 2 // TODO`), but the lobby gives every player a team of their own:
  with 3 players (e.g. two humans and an AI seat, since AI milestone 3) team 3 had no pathfinding graph, so its units
  had no moves or melee targets. The map now supports up to the players' highest team. Scenario
  `F9_EveryTeam_ShouldMove_AlsoWithMoreThanTwoTeams` fails without the fix.
- **Not a bug (2026-12-16): a player's population below 0** (the first run with random seeds: game
  `503919965:1204001424`). Population has no bank: it is the sum of its incomes every turn (shacks and the Citadel
  give, each Revelators unit takes 1), and the content defines what a deficit does (`negativeIncomeEffects`: every
  unit takes double damage while there are more units than supported population). A shack destroyed under a full
  population makes it -1, as designed. The bot check was wrong: a negative amount of a resource without a bank that
  defines negative income effects is no finding (`BotChecks.CanBeInDeficit`, `BotChecksTests.APopulationDeficit_…`).
- **Fixed (2026-12-16): a defeated player's stockpile differed between the game and its save replay** (a random bot
  run: game `1675148732:1860171831`, also on `main`). A defeat destroys the player's entities, and the outcome
  depends on the order (a unit's population cost updates the stockpile at once, applying the storage limits, the
  storage providers' income doesn't): weapons were lost or kept depending on whether the units went after their
  storage. The order was the entity registry's, which differs between peers and replays (a player's own entities are
  added when placed, the others' when confirmed). Shrinking the game (373 commands to 17) and comparing the live game
  with its replay event by event showed it. Fixed: a defeat destroys the entities by instance id
  (`DefeatTests.GameLost_ShouldDestroyThePlayersEntities_InTheSameOrderOnEveryPeer_ByInstanceId` fails without it).
- Loading a bot save in the game first found that map visuals never finished initializing on a map whose outside
  area isn't a multiple of 2000 tiles (`Tiles.IterateOutsideVisualInitialization` removed a whole chunk from a shorter
  list): fixed (2026-12-15).
- The bot games' findings are registered as known issues in `BotGames` (reported, not counted as new) until fixed;
  remove the entry then. Since 2026-12-16 every finding above is fixed and the list is empty: 300 bot games find no
  problem.
- Not a problem: a defeated player's stockpile can exceed their storage, which went with their entities; the
  resource check skips defeated players. Open question for later: when a storage structure is destroyed in a running
  game, should the stockpile above the remaining storage be lost? (Today it stays.)

## Later

The verification steps agreed on 2026-12-15 are all done (see "Done"), and so are the fixes of the bugs they found (see
"Found so far", 2026-12-16), the AI player's milestones (below) and the bugs found along the way (2026-12-16). Next:
a real opponent (a later implementation plan).

## AI player (investigation and plan, 2026-12-15)

Question (the user): how hard is it to turn the random bot into an AI a real player can play against, now that it lives
in the test runner? What would it take to make it a player in the game?

### Where things stood (before milestone 1)

- **The design already expects it.** The core entity model's agreed design ("Perspectives" in
  `core-entity-model.md`): an AI opponent is a core `Game` for its own perspective plus a controller issuing events like
  a human client, and the engine renders only the human's `Game`. So an AI sees only what a player in its seat sees
  (its own fog of war), and saves and replays need nothing special: its commands are ordinary events.
- **The bot is mostly that controller already.** `Bot` decides only through its peer's `LocalPlayer` (commands and
  queries a human has) and the core `Game` (what it sees). Its ties to the runner are small:
  - after each command it called `Session.Run()` to let the requests travel through the relay and come back applied
    (9 calls); in a real game that round trip is asynchronous (the network, the server, frames);
  - `BotGame` drives whose turn it is by inspecting the session; in a game, the AI reacts to its own `Game`'s turn
    flow instead;
  - a `Game` needs an `IGameHost`/`IMapView` (`RecordingHost` in the runner); an AI needs a no-op one.
- **How a client takes part today:** `ClientGame` holds one core `Game` (the local player's), receives every event the
  server records and relays (`OnNewGameEventRegistered`, through `GameNode`'s ordered queue), and sends its requests to
  the server (`OnRegisterNewGameEvent`); the server's core `SessionCoordinator` coordinates all players' stable ids
  (`Players.Instance.GetAllStableIds()`): it waits for every player's planning phase end, action ends and execution
  acknowledgements. Local play starts a local server process and connects to it.
- **What the engine side lacks:** players are network peers (`Players.Instance` entries have a peer id, the lobby adds
  them when they connect, the server waits for each one's `OnClientLoaded`); saves don't know which players were AIs
  (`SavePlayer`: faction, team, name).
- **The AI's play:** the random bot is legal but aimless (it ended 74 of 300 games within 30 turns, mostly by chance).
  It is enough for a first, weak opponent; a real one (strategy, economy, targeting, difficulty) is a later plan.

Estimate: a few PRs, mostly engine-side (lobby, the host client, saves); the AI itself is today's bot.

### Decisions (the user, 2026-12-15)

1. **AI seats run on the host's client**: the client of the player who starts the game (the one whose gameplay
   options the session already uses) runs a core `Game` and a controller per AI seat, besides its own `Game`, and sends
   the AIs' requests to the server like its own. The server treats an AI seat like any player: it waits for its phase
   ends and acknowledgements, which come from the host's client.
2. **First goal: a playable but weak opponent**, the current random bot; no strategy work in this plan (a proper AI is
   a later implementation plan).
3. **Saves remember AI seats**, and when continuing a save, the lobby lets a human take an AI's seat instead (deselect
   the AI for that saved player and continue from where the AI left off).
4. **Setups:** one human against AIs, and mixed games of several humans and AIs. Not AI-only games watched by a human.

### Milestones

1. ✔ **AI project** (done 2026-12-15). `ai/LowAgeAI` (pure .NET, on the core only): `RandomBot` holds the bot's
   decisions (unchanged, `BotWeights` with them), written as sequences of steps; `AiController` takes one step per
   tick, only once its game applied every event it requested (`GameEventQueue.Executed`), and reacts to its own turn
   flow (plans once per planning phase, acts once per action of its player's actors); `AiPlayer` is a seat (its own
   `Game`, a `NullGameHost`/`NullMapView`, its controller; fed events with `Receive`, ticked with `Tick`). The runner's
   `BotGame` ticks each peer's controller and runs the session after each step (`Bot.cs` is gone); `AiPlayerTests`
   play two seats asynchronously through a slow relay. One behaviour change, on purpose: a decision ends with the
   phase or action it was made for. Before, when an actor was destroyed during its own action (which ends the action
   by itself), the bot's remaining commands ran on, and its closing "end turn" ended the next planning phase, so the
   player skipped planning that turn; a real AI must not do that. This changed 39 of the 300 bot games; with the same
   fix applied to the old bot, all 300 games played identically (same events, turns, results and accepted commands),
   so nothing else changed. Results stayed alike (74 games ended, no new problems), and so did the duration (about
   4.6 minutes).
2. ✔ **AI seats in the lobby** (done 2026-12-15). The players list holds AI seats (`Player.IsAi`): an id no network
   peer has (`AiSeats`: -1, -2, …; peers' ids are positive), a name ("AI 1", …), a faction (one no human plays, if
   any) and the next team, always ready. Any player adds one ("Add AI player", while the lobby has room,
   `AiSeats.MaxSeats` = 4, and no save is loaded), removes one (its row's "Remove") or changes its faction and team;
   each goes through the server (`Server.RequestAddAiSeat` / `RequestRemoveAiSeat`, the usual lobby RPCs for faction
   and team), which tells every peer (`Client.OnRegisterPlayer` with `isAi`, `Client.OnAiSeatRemoved`). The server
   never targets an AI seat by id: registrations go to the humans only (`Players.GetHumans`), and a lobby with only AI
   seats left resets. Until milestone 3 an AI can't play, so a lobby with AI seats can't start (Start is disabled and
   says why); AI seats with a loaded save are milestone 4. `AiSeatsTests` covers ids and names; the lobby itself is
   verified manually (two clients).
3. ✔ **AI seats in the game, on the host's client** (done 2026-12-16). The host is the player who starts the game:
   `Client.StartGame` sends its peer id with the session's options (`Client.HostId`, `IsHost`). Its `ClientGame`
   creates an `AiSeatHost` (`ai/LowAgeAI`): an `AiPlayer` per AI seat, each given its own copy of every event the
   client receives, as it travelled (no seat shares an object with another game), its requests sent to the server
   like the host's own, ticked every frame; each seat confirms its map ready and plays its turns like the random bot.
   The server doesn't wait for AI seats to load (`ServerGame`: only the humans), treats them like any player
   otherwise, and ends the game when the host leaves while AI seats remain, when only AI seats remain, or when fewer
   than 2 players remain (`AiSeats.GameEndsWhenPlayerLeft`, `AiSeatsTests`). The lobby starts with AI seats (not with
   a loaded save: milestone 4). The runner's sessions can have AI seats hosted by one human peer
   (`ScenarioBuilder.WithAiSeatsHostedBy`, `Session.AiSeats`), ticked (`TickAiSeats`, `RunWithAiSeats`), not run,
   their games compared with the peers' at every sync point (`AiSeatDivergedException`); scenarios K1 (one human
   against an AI, and a seat whose game differs is found) and K2 (two humans and an AI, shuffled delivery). Checked in
   the engine too: a headless local server and quick-start client with an AI seat (a temporary change to quick start,
   not kept) created the map, the AI seat initialized, placed its starting entities, ended turn 0 and planned turn 1
   on its own.
4. ✔ **Saves with AI seats** (done 2026-12-16). `SavePlayer.IsAi` records whether a seat was an AI seat (an optional
   field: older saves read as all human; no game version bump, since no event's shape changed and the version tracks
   what replays). With a save loaded in the lobby, the server keeps the AI seats in step with it
   (`Server.SyncSaveAiSeats`, whenever the save, an original player or the players change): each of the save's AI
   players no human chose as their original player is an AI seat (its saved stable id, name, faction and team); a
   human who chooses it takes it over (the AI seat goes), and choosing another brings it back. A save's AI seat can't
   be removed, and new ones can't be added. The host's client loads the save's events into its AI seats too
   (`AiSeatHost.Load`), so they continue from where the AI left off. The runner continues saved games
   (`ScenarioBuilder.Continuing`: every peer and AI seat loads the save, the coordinator replays it while loading);
   scenarios K3 (continued with the AI seat hosted again) and K4 (a human takes the AI seat over), both saved when a
   planning phase starts, as the game saves.
5. ✔ **Pacing and presentation** (done 2026-12-16). In the action phase an AI seat waits at least
   `AiPlayer.ActionStepDelay` between its steps, and before it starts acting when one of its actors comes into action,
   so the human players can follow it; the host chooses it in the settings ("AI Speed": slow 1.5 s, medium 0.8 s by
   default, fast 0.4 s, instant; `Config.AiSpeed`), and its `ClientGame` ticks the seats with the frame's time. In the
   planning phase it never waits, and one tick takes up to `AiPlayer.PlanningStepsPerTick` steps while they request
   nothing to wait for (e.g. refused commands), so its planning doesn't take a frame per step. AI players' names are
   marked " (AI)" in the lobby, the initiative panel's tooltips and the entity panel (`AiSeats.DisplayName`). AI
   seats can be given any decision maker (`AiPlayer`, `AiSeatHost`, `ScenarioBuilder.WithAiSeatsHostedBy`; the random
   bot by default). Scenarios K5 (it plans at once but waits before each action step; a decision maker of 30 empty
   steps plans within 2 ticks).

Order (the user, 2026-12-15): the verification steps above first (done), then milestones 2–5 (done 2026-12-16). A
later implementation plan: a real opponent (strategy layer, difficulty levels measured by bot games).

### Open points for the milestones

- Which player is the host when nobody explicitly starts the game (e.g. after loading a save): the player who presses
  start, as for the gameplay options.
- A host with several AI seats runs several full `Game`s: fine for a turn-based game (each bot game today plays both
  sides plus replays in about 2 s per game), to be watched on large maps.
- An AI seat applies the events it received at once when ticked (no time budget per frame), e.g. its map's
  initialization: a hitch on the host when the game starts, to be watched on large maps.
- A human who leaves a game that goes on (2 or more players remain, e.g. the host and an AI) leaves a seat the session
  still waits for (its phase ends): as before AI seats, for any player who leaves; to decide (end the game, or let an
  AI take the seat over).
