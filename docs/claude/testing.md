# Testing

Two test projects (xUnit 2, FluentAssertions 7, Moq, AutoFixture):
- `tests/core-tests/LowAgeCoreTests.csproj`, pure .NET: references `LowAgeCommon`, `LowAgeData`, `LowAgeVisualData`,
  `LowAgeCore` and `LowAgeRunner`, not the game, so it builds without Godot, can't depend on the engine layer, and runs
  its test classes in parallel (xUnit's default). The core and data tests (`Core/`), the runner scenarios and bot games
  (`Runner/`) and other pure tests live here. The core and the pathfinding library grant it their internals.
- `tests/LowAgeTests.csproj`, the engine layer: references the game (`LowAge.csproj`) for tests of app/ code (game
  context, equality of nodes, Godot vector extensions, event serialization of app types). It links `TestContent` and
  `CoreTestData` from the pure project. Output goes to `C:\Repos\.mono\xUnitTests\bin\Debug` (outside the repo); it can
  also run inside Godot ("Godot-hosted tests").

## Verifying a change: one command

```powershell
./tools/verify/Invoke-Verify.ps1 [-Fast] [-Godot] [-Smoke] [-All] [-Data] [-BotMinutes <n>] [-BotSeeds "<seed>:<weights seed>,…"]
```

It builds `LowAge.csproj` and both test projects once, then runs the stages below with `--no-build`: the core tests
without the bot games, the engine-layer tests, the Godot-hosted tests (`-Godot`) and the smoke test (`-Smoke`) at the
same time, the `dotnet test` ones at below-normal priority (the smoke test's Godot processes are mostly one thread
each and run about four times slower on a busy machine); then the bot games on their own (not with `-Fast`), as they
play as many games as fit in their time on every processor. `-All` is `-Godot -Smoke` with the bot games; `-Data`
regenerates `data.json` and `visual.json` first and shows their diff stat; `-BotMinutes` and `-BotSeeds` pass
`LOWAGE_BOT_MINUTES` and `LOWAGE_BOT_SEEDS`. It prints each stage's counts and time, the failing tests with the first
line of their message, the bot games' report path and summary, and every smoke replay that isn't clean; the full logs
(and each `dotnet test` stage's `.trx`) stay under `%TEMP%\lowage-verify\<time>`, and the exit code is 1 on any
failure. Stages share no output once built: the engine tests under `dotnet test` and inside Godot read the same
`LowAgeTests.dll` at the same time without trouble. A whole `-All` run takes about 4.5 minutes on a quiet machine,
3.5 of them the bot games (the same stages one after another took about 6).

**On macOS** the same commands work in zsh, with these differences:
- The `.ps1` scripts need PowerShell: `pwsh ./tools/bot-soak/Invoke-BotSoak.ps1` (and the same for
  `Invoke-SaveReplay.ps1`).
- Godot (.NET edition) is expected at `~/Applications/Godot_mono.app`; its executable is `Contents/MacOS/Godot` inside it.
- The engine test project's output is `.mono/xUnitTests/bin/Debug` next to the repository folder.
- `%TEMP%` is `$TMPDIR` (`/var/folders/…/T/`), where the reports and logs are written.
- The bot report's reproduction lines are PowerShell: run them in `pwsh`, or in zsh write
  `LOWAGE_BOT_SEEDS="…" dotnet test …`.

Pathfinding libraries have their own test projects under `pathfinding/` (not part of the two above; run them whenever
`pathfinding/` changes, and add or update their tests with the change; see architecture.md "Movement and
occupation"):

```powershell
dotnet test pathfinding/multipurpose/MultipurposePathfindingTests/MultipurposePathfindingTests.csproj
dotnet test pathfinding/dijkstra/DijkstraMapTests/DijkstraMapTests.csproj
```

`PathfindingPipelineTests` holds the simple occupation scenarios and the complex scenarios (long stairs, gates,
enclosed base, diagonals, complex stairs, changes over time, entities on high ground, movement near terrain, larger
footprints partly on high ground), each drawn as 10×10 grids in a Google Sheet (link and legend at the top of the
complex scenarios). The user keeps the sheet: Claude reads it (CSV export of the values) and, for a new or changed
scenario, draws the grids in the test's comments and hands the user a CSV block in the sheet's layout.
`FollowerTests` (a mover dragging a `Follower`) is a class of its own, not in the sheet: each test has its scenario
drawn above it (legend in the class summary). So is `PassageTests` (a mover with a `Passage`), whose parity test
checks on generated maps that a mover passing units reaches what a mover without the passage reaches on the same map
without those units, at the same costs.

## Pure .NET tests (default, fast)

Core rules (`core/`) are tested here directly, without Godot — prefer this for new rule logic. Tests build the
content they need instead of reading the real content: `tests/core-tests/Core/TestContent` assembles a data `Blueprint` from what
a test declares (plus default tiles, scraps/celestium and the test players' factions), `TestBlueprints` creates units
and structures with neutral defaults (a test states the values it relies on), and `CoreTestData` provides the sample
players; see `ResourceLedgerTests` or `GameApplyTests` for the style. Only `RealContentTests` reads `data/data.json`
(located via the test's source path because the test output is outside the repository), to check that the real
content loads, its references exist and every definition creates its core object, and `RealVisualsTests`, to check that
the real visuals (`data/visual.json`) fit it and their images exist. `RecordedSavesTests` replays the smoke test's
saves headlessly with the real content (from the first player's view): a save from before an event type existed must
still replay to its end. Server-side rules are only
covered here (the save replay runs the client path): e.g. `TurnCoordinatorTests` for the server's phase coordination.

```powershell
dotnet test tests/core-tests/LowAgeCoreTests.csproj
dotnet test tests/LowAgeTests.csproj --filter "FullyQualifiedName!~MyTest"   # engine-layer tests
```

In the engine-layer project, without the filter, `UnitTest1.cs` (`MyTest.Test1`) calls `GD.Print` and **crashes the
test host** (no Godot runtime), aborting the run. All its other tests pass under plain `dotnet test`.

## Headless runner scenarios (pure .NET)

`runner/LowAgeRunner` plays whole games without Godot: a `Session` holds the relay (ordered event log plus the core
`SessionCoordinator`, like the server) and one `Peer` per player (a core `Game` from that player's perspective with
its event queue, a `RecordingHost` and `RecordingMapView`). Peers' requests are relayed in order; with
`WithShuffledDelivery(seed)` requests of several peers are interleaved and events applied in random batches (like
network timing varies). At every sync point (right after `ActionPhaseStartedEvent` and each
`ActionEndedResponseEvent`) all peers' shared `GameSnapshot`s must be equal, otherwise `PeersDivergedException`
names the differing line. Like the network, the relay serializes each event once and every peer gets its own copy.
Scenarios are built with `ScenarioBuilder` (content, players, a text-grid map — the standard 20×20 one by default —,
gameplay options, seed), drive each peer's `LocalPlayer` and `session.Run()` until settled; `Play` holds common steps
(`Turn`, `UntilInAction`, `EndTurnOf`, `Stockpile`, …). See `TurnFlowScenarios` and `BlueprintSmokeScenarios` for the
style. They run with the pure .NET tests.

**Scenario sections and names.** Scenarios live in `tests/core-tests/Runner`, one class per section, each test named
after its section letter and number (e.g. `E6_Helpers_ShouldSpeedUpTheBuild_…`, several tests may share an ID):
C turn flow and multiplayer coordination (`TurnFlowScenarios`), D resources and research
(`ResourceAndResearchScenarios`), E entities, placement and building (`PlacementAndBuildingScenarios`), F movement,
map, vision and high ground (`MovementAndVisionScenarios`), G combat and damage (`CombatScenarios`), H abilities
(`AbilityScenarios`), I behaviours (`BehaviourScenarios`), J game end (`GameEndScenarios`), K AI seats
(`AiSeatScenarios`: AI seats one human peer hosts, `ScenarioBuilder.WithAiSeatsHostedBy`, ticked by
`Session.RunWithAiSeats` and compared with the peers at every sync point; `ScenarioBuilder.Continuing` continues a
save). A (session, tooling) and B (saves) have no classes: the session itself, `SaveTests` and the bot games' save
replays cover them. A new manual verification step of a feature becomes a test in its section, with the next free number or the ID of the step
it extends (CLAUDE.md, definition of done, step 5).

**Gameplay test blueprint** (`GameplayTestBlueprint`): scenarios don't read the real content but test content with
the gameplay concepts the real content uses, so they prove mechanics without depending on the real numbers.
- Faction A (the Revelators' id): a leader whose death loses the game (aura, heal, silence, resources, a spreading
  plague), builder (it also tends an entity: a looping heal, like a repair), fighter, material and weapons stored in
  the leader's stash.
- Faction B (the UEE's id): a core whose destruction loses the game (research), builder, fighter, material and a
  faith-like morale (+1 initiative).
- Further entities: an archer (targeted damage: flat with a bonus against armoured, health-scaled, a special damage
  type, a crippling debuff), a brute (size 2, armoured and shielded, interception, a quake hurting everything around a
  targeted tile, doodads too), a hall (multi-tile, walkable area, production without an action or helpers: a fighter at
  once, an archer over turns, a brute that never fits on its one-column walkable area), a tower (high ground with a
  closing ascendable path), a mound (high ground anyone can climb from its walkable side, like a Citadel), a mine (on a
  material tile, 3 turns, helper limit, income with a cost and diminishing return), a shrine (morale income, one per
  player), a marker (no build time, carries the dread aura), a bomber (its action ends with a blast hurting every unit
  next to it, its own player's too), a puddle (a doodad, one per tile, which the archer spills on low ground; it grows
  at the end of the action phase, is gone at the end of the next one, and muddies units in it: less vision and distance
  until the end of their next action, hurt when that starts) and a scout (with rope, from the core's study: a
  research-gated passive whose buff lets it climb down from any high ground at 1 extra movement per tile, and a vault: a
  targeted teleport onto adjacent high ground that waits until the end of the action phase) and an armoured hauler (its
  passive creates a cart on its tile at birth: an occupying doodad tethered to it on a leash of 1, which it drags and
  which stands for it when aimed at or damaged, gone with it, leaving an ember on every tile it moves off: embers hurt
  whoever comes onto or over them or starts an action on them, never when they appear, and go at the start of the
  hauler's next action or with the hauler, like Pyre's flames), and its 2×2 kind, the ox, born under a 2×2 wagon
  hitched and trailing embers the same way (a larger follower: created over its hauler, embers on its whole footprint),
  and a drover, whose hitch tethers an adjacent unit of its own to it, which it then drags (a tethered unit).
- `Scenario(startingEntities)` starts both factions with other entities; `GameplayTestBlueprintTests` checks that
  every referenced id exists and every definition creates its core object. When a feature brings a concept the
  blueprint lacks, add a generalized version of it (not a copy of the real numbers).

**Maps** are text grids, one character per tile: `.` grass, `^` mountains, `~` marsh, `s` scraps, `c` celestium; a
digit reserves a start area for that player (the bounding box of its tiles), `*` tiles form free square start areas
assigned with the session's seed (the standard 20×20 map, `StandardMaps.TwentyByTwenty`, used by the bot games). Start
tiles are grass. Starting entities grow around their start area (they may reach past it); keep two players' start
areas apart, or their starting entities can claim the same tiles and both be cancelled. Scenario maps keep start areas
off the map's edges when a structure's path must not face the edge.

## Bot games

`BotGames`: the AI player (`ai/LowAgeAI`: `RandomBot` decides random legal commands through each
peer's `LocalPlayer`, every decision a probability in `BotWeights`; `AiController` takes its steps as its game's turn
flow calls for them) plays every player of the real content on the standard map; `BotGame` ticks each peer's
controller and runs the session after each step, so the bot games test exactly the AI that plays in the game.
- **Which games:** groups run in parallel (group 0 with the default weights, the others with randomly varied ones;
  half of each group's games with shuffled delivery). By default every run draws new seeds and weights (the scenarios
  are the baselines): 10 groups × 50 games in a random order, played within 3.5 minutes (about 55 games), one per
  processor at a time (more at a time only make each game slower; the test project uses the server GC). A game is
  started only while it is expected to end within the time (the median time of the last games played, one per
  processor; twice that for a game played twice), so the run keeps to it, also on a busy machine, and every game
  started is checked to its end. Each game is played to its end or 30 turns (`LOWAGE_BOT_TURNS`). The games play the
  real content without research needs (`RealContent.BlueprintWithoutResearchNeeds`: every `researchNeeded` emptied,
  as if every player had all research), so the bots reach what research gates, e.g. a new ability needing research;
  `LOWAGE_BOT_RESEARCH=1` plays research as the content has it (the report's first line says which; a save of a game
  without research needs carries that content's hash, so the game takes it for another version). `LOWAGE_BOT_MINUTES`
  sets the time (0: every game), `LOWAGE_BOT_GROUPS` and `LOWAGE_BOT_GAMES_PER_GROUP` the list;
  `LOWAGE_BOT_FIXED=1` plays the same games every run (group g's seeds
  g × 10000 + 1, 2, …), to compare a change's signals on equal games; `LOWAGE_BOT_SEEDS="<seed>:<weights seed>,…"`
  plays just those games and writes their saves (`game-<seed>.save`, loadable in the game). Quick run without them:
  `dotnet test tests/core-tests/LowAgeCoreTests.csproj --filter "FullyQualifiedName!~BotGames"`.
- **What is checked**, on every peer after every event: rule invariants (`BotChecks`: resources, vitals, action
  economy, occupation and position, reservations, references to entities that are gone, abilities and behaviours, defeat; with what
  came before: turn flow, vision at sync points, nothing changing once the game is over); the bots' commands against
  their contracts (`CommandContracts`: an accepted move, attack, ability, placement or cancel takes effect on every
  peer; a refusal says why); liveness (`Liveness`: every ability execution acknowledged by every player, an action
  phase within its actors, at most 1000 events per turn); every relayed event surviving a serialization round trip;
  per game: consistent peers, progress, combat, and its save replaying to the same state every 5 turns and at the
  end; 2 of every 20 games are played twice and must give the same events (ids aside). Each check is broken on purpose
  in its tests (`BotChecksTests`, `CommandContractsTests`, `LivenessTests`, `DeterminismTests`, `RicherReportTests`,
  `BotStatisticsTests`, `ShrinkingTests`).
- **Not checked, on purpose:** a behaviour's origin may be gone (it can outlive its source, e.g. damage over time); a
  resource without a bank that defines what a negative amount does may be in deficit (population: unsupported units
  take double damage); a defeated player's stockpile (its storage went with its entities); a player sees their own
  entities by definition, so the vision check looks at the tiles they stand on.
- **The report** (`report.md`, path in the test output, under `%TEMP%\lowage-bot`; **read it after every run**: it is
  where data-only changes that break the game show up): problems ordered by severity and grouped across games (by
  kind and what they point to, with the smallest seed), each with what led there (the last events and commands, the
  events about its entity) and its reproduction line; how often each check ran (one that never runs checks nothing);
  the slowest and busiest turns (reported, not checked: times vary with the load); signals: game length, win rates
  per faction, abilities never accepted, entities never built, dominant refusal reasons. `games.md` next to it lists
  every game's result and accepted commands, to compare two runs that should play alike.
- **Known issues** (`BotGames.KnownIssues`): problems matching one are listed apart; the test fails on new ones. A
  new problem may be an old bug a new random game found: replay it with its reproduction line before blaming the
  change. A bug the change at hand doesn't fix is registered there, matched as narrowly as it can be (its kind and
  what its detail says), with a line here, and removed when fixed. Currently: none.
- **Bot soak** (on demand, the repository has no CI): `./tools/bot-soak/Invoke-BotSoak.ps1 [-Groups 10]
  [-GamesPerGroup 50] [-Minutes 60] [-Turns 30] [-Research]` (also from cmd through `powershell -File`) plays random
  games with every check, shows progress and prints the report's summary and path (exit code 1 on new problems).
  `-Turns` is each game's turn limit, `-Research` plays research (by default without research needs, as above);
  `-Seeds "<seed>:<weights seed>,…"` plays just those games.
- **Shrinking:** `-Shrink` (off by default, minutes per problem; with `-Seeds` every problem of those games, otherwise
  the new ones; `-ShrinkKind` keeps only kinds containing it) cuts a game down to the fewest bot commands that still
  show the problem and writes `shrunk-<seed>-<kind>.md` and its save next to the report. Commands are recorded with
  references that survive a replay (`CommandScript`), given again at the same moments (`ScriptedBot`), and `Shrinker`
  keeps a cut while the same problem shows. The result reproduces the problem but doesn't explain it (leaving out a
  command changes later random rolls); once understood, it becomes a scenario on the gameplay test blueprint. For a
  save replay mismatch, `SaveReplay.ReplayInSteps` compares the live game with its replay event by event and shows
  the first event where they part.

**AI player tests** (`AiPlayerTests`): AI seats (`AiPlayer`: a seat's own core game with no views, and its
controller) play against each other through a slow relay (one request per frame, each seat ticked once a frame), as a
host would run them in the game: they keep the game going, stay consistent at every sync point, and an AI waits until
its game applied what it requested before it goes on.

## Godot-hosted tests (tests that create nodes / call `GD.*`)

Only the engine-layer project (`tests/LowAgeTests.csproj`) runs inside Godot; the pure .NET tests never need it.
`tests/GodotTestEntryPoint.cs` gives the test assembly a `Main` that runs xUnit in-process **sequentially**
(`xunit.runner.utility` `AssemblyRunner`, no parallelism — Godot APIs don't tolerate parallel test threads, which is
what breaks parallel runs from Rider). `RiderTestRunner/NetCoreRunner.tscn` executes it inside a headless Godot:

```powershell
dotnet build tests/LowAgeTests.csproj
& "C:\Program Files\Godot_v4.5.1 Mono\Godot_v4.5.1-stable_mono_win64_console.exe" --headless --path . `
  res://RiderTestRunner/NetCoreRunner.tscn -- "C:/Repos/.mono/xUnitTests/bin/Debug/LowAgeTests.dll" [display-name substrings...]
```

- Prints `[FAIL]` blocks and a final `GODOT TEST RESULT: passed X, failed Y, skipped Z`; process exit code is 0/1.
- Optional substrings filter by test display name (e.g. `SaveTests`).
- A test which needs Godot is a `[GodotFact]`: skipped under plain `dotnet test` (e.g. `MapTileSetTests`).
- Ignore the RID/ObjectDB "leaked at exit" errors at shutdown.
- Rider integration still works (Rider passes its own runner via positional args; the `--` user-args path is ours).
- The test project's `Godot.NET.Sdk` version must match the game's (4.5.1); a mismatch shows up as
  `MissingMethodException` on Godot APIs.

Creating entity nodes initializes their renderer, which needs a running game (`Players.Current`). Test entity rules
through their core objects (`ActorStats`, `EntityLifecycle`, `StructureFootprint`, ...) instead of adding more Godot
setup.

## Godot smoke test (save replay inside the game)

The only check that runs the Godot side end to end: the game host and map view, `ClientGame`'s event dispatch and the
per-frame event pipeline. Game rules are checked by the pure .NET tests (runner scenarios and bot games); this only
answers "does the game still load and play these saves without errors?". Each save is replayed twice, one Godot
process each: through the normal `ClientGame` save-loading path, and through the live receive path
(`ClientGame.OnNewGameEventRegistered`, as if its events arrived over the network, in random batches of 1-8 per
frame). Both replay a save: the game knows it is loading (live: `GameEventQueue.ExpectSavedEvents`), so its local player
doesn't act on its own, and the save's commands of that player aren't taken for ones made in this client.
Input: `tests/save-replay/saves/*.save` (`.gitattributes` keeps them byte for byte): 5 recorded games covering every
event type, ability and entity id (except Camou's Infiltration and climbing down, which no recorded game uses yet),
`bot-game-68.save` (a whole bot game, Revelators against UEE), `human-vs-ai-uee-game-end.save` (a human against an AI
seat until the AI's battery core fell), `wondrous-goo.save` (the first turns of a bot game: a goo growing onto a
unit and one cut at the map's edge) and `wall-of-flames.save` (the first 5 turns of a bot game: Pyre dragging its
cargo, leaving flames).

```powershell
dotnet build LowAge.csproj
./tools/save-replay/Invoke-SaveReplay.ps1                    # every save loaded and live-delivered (exit 1 unless all clean)
# options: -NoLiveDelivery, -SavesPath <dir>, -Filter "name*.save", -Parallel <n>, -TimeoutSeconds <n>, -HangSeconds <n>
```

Run it before opening a PR that touches the engine layer, the event pipeline or loading (expected: every replay
`clean`). Replays run several at a time (`-Parallel`, by default half the processors on Windows), the longest saves
first, so a run takes about as long as the longest replay (about a minute on a quiet machine). On Windows each replay
has its own user data folder (Godot finds `user://` through `APPDATA`, set per process under the logs folder): every
Godot start loads and saves `user://config.json`, which replays running at the same time would otherwise race on,
and the player's own config, logs and saves stay untouched (replays play with the default config).

- `tools/save-replay/SaveReplayRunner.tscn` (main scene override) registers the save's players locally (the
  perspective player gets offline peer ID 1 → `Players.Current`), sets the save (or, with `--live-delivery`, feeds its
  events through the live receive path) and switches to `ClientGame`; `SaveReplayMonitor` waits for the replay to
  finish, prints `SAVE REPLAY RESULT: {json}` and quits (exit 0 finished, 2 timed out, 3 setup failed).
- The script classifies each replay: **clean** (finished, nothing suspicious), **degraded** (finished, but C#
  exceptions / `Log.Error` / "Could not apply ..." were logged), **broken** (empty file, setup failed, timed out,
  crashed). Logs + `summary.json` go to `%TEMP%\lowage-save-replay`. Known engine noise (shader `custom_samplers`, leak
  reports at exit) is filtered out.
- **Fresh checkout / worktree**: run `godot --headless --path . --import` until `.godot/imported` is populated (the
  first run can stop after a few files; run it again). With missing imports every save is `broken`
  (`timed-out-while-loading`) and the `.err.log` files show `Unable to open file: res://.godot/imported/...`.
- **Replays must never write to the saves folder**: `SaveReplayRunner` sets `ClientGame.SavingEnabled = false`
  (a replay continues into the next planning phase, which would otherwise auto-save over `<GameId>.save`), and the
  script fails loudly if the folder's files change during a run.

### Looking at the game (screenshots)

For what only shows on the screen (a look, a transition, where an overlay sits), replay a save in a throwaway worktree
(`git stash create` after `git add -A`, then `git reset`; copy `.godot/` from the checkout so imports exist) with a
probe in `SaveReplayMonitor`'s finishing step: it finds nodes (`ClientMap`, `DoodadNode`, …), moves the camera, drives
what it needs (private members by reflection) and saves `GetViewport().GetTexture().GetImage()` as PNGs. Run the
runner windowed but off screen (`--position 6000,6000 --resolution 1280x720`), one save at a time. The finishing step
can run more than once: guard it. Mouse input doesn't reach an off-screen window, so set the focused tile directly.
Never change settings from a probe (`Config` writes to `user://`); lengthen a look in memory instead (`with`).
To see what moves (animations, transitions), deliver live (`--live-delivery one`) and probe every few frames, not only
at the end: create the worktree with an absolute path under the main checkout's `.claude/worktrees/`, and send the
output to a file (cutting the output short stops the game). A replay counts as loading a save to the end, which
skips transitions and appearance holds: to see them, set `GameEventQueue.LoadingSavedGame` (private setter) to false
before each delivered event past the game's setup. Frames there are irregular (one is long while an action starts), so
judge a transition's length by the step length (`Config.AnimationStepSeconds`), not by the frames it spans. Nodes moved
under a parent that already has a child of that name are renamed: find them by type or parent, not by name.
Remove the worktree afterwards (`git worktree remove --force <path>`).
