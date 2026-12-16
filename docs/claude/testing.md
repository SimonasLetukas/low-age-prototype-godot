# Testing

## Today

Two test projects (xUnit 2, FluentAssertions 7, Moq, AutoFixture), split on 2026-12-15:
- `tests/core-tests/LowAgeCoreTests.csproj`, pure .NET: references `LowAgeCommon`, `LowAgeData`, `LowAgeCore` and
  `LowAgeRunner`, not the game, so it builds without Godot, can't depend on the engine layer, and runs its test
  classes in parallel (xUnit's default). The core and data tests (`Core/`), the runner scenarios and bot games
  (`Runner/`) and other pure tests live here. The core and the pathfinding library grant it their internals.
- `tests/LowAgeTests.csproj`, the engine layer: references the game (`LowAge.csproj`) for tests of app/ code (game
  context, equality of nodes, Godot vector extensions, event serialization of app types). It links `TestContent` and
  `CoreTestData` from the pure project. Output goes to `C:\Repos\.mono\xUnitTests\bin\Debug` (outside the repo); it can
  also run inside Godot (section 2).

Pathfinding libraries have their own test projects under `pathfinding/` (not part of the two above; run them whenever
`pathfinding/` changes, and add or update their tests with the change; see architecture.md "Movement and
occupation"):

```powershell
dotnet test pathfinding/multipurpose/MultipurposePathfindingTests/MultipurposePathfindingTests.csproj   # 97 tests (2026-12-16)
dotnet test pathfinding/dijkstra/DijkstraMapTests/DijkstraMapTests.csproj                               # 41 tests
```

`PathfindingPipelineTests` holds the simple occupation scenarios and the complex scenarios (long stairs, gates,
enclosed base, diagonals, complex stairs, changes over time, entities on high ground, movement near terrain, larger
footprints partly on high ground), each drawn as 10×10 grids in a Google Sheet (link and legend at the top of the
complex scenarios). The user keeps the sheet: Claude reads it (CSV export of the values) and, for a new or changed
scenario, draws the grids in the test's comments and hands the user a CSV block in the sheet's layout.

### 1. Pure .NET tests (default, fast)

Core rules (`core/`) are tested here directly, without Godot — prefer this for new rule logic. Tests build the
content they need instead of reading the real content: `tests/core-tests/Core/TestContent` assembles a data `Blueprint` from what
a test declares (plus default tiles, scraps/celestium and the test players' factions), `TestBlueprints` creates units
and structures with neutral defaults (a test states the values it relies on), and `CoreTestData` provides the sample
players; see `ResourceLedgerTests` or `GameApplyTests` for the style. Only `RealContentTests` reads `data/data.json`
(located via the test's source path because the test output is outside the repository), to check that the real
content loads, its references exist and every definition creates its core object. Server-side rules are only
covered here (the save replay runs the client path): e.g. `TurnCoordinatorTests` for the server's phase coordination.

```powershell
dotnet test tests/core-tests/LowAgeCoreTests.csproj
dotnet test tests/LowAgeTests.csproj --filter "FullyQualifiedName!~MyTest"   # engine-layer tests
```

In the engine-layer project, without the filter, `UnitTest1.cs` (`MyTest.Test1`) calls `GD.Print` and **crashes the
test host** (no Godot runtime), aborting the run. All its other tests pass under plain `dotnet test`.

### Headless runner scenarios (pure .NET)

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
(`AiSeatScenarios`: a session whose AI seats one human peer hosts, `ScenarioBuilder.WithAiSeatsHostedBy`; the seats
are ticked, `Session.RunWithAiSeats`, and their games compared with the peers' at every sync point; a session can
continue a save, `ScenarioBuilder.Continuing`). (A session and
tooling and B saves have no scenario classes: covered by the session itself, `SaveTests` and the bot games' save
replays.) A new
manual verification step of a feature becomes a test in its section, with the next free number or the ID of the step
it extends (CLAUDE.md, definition of done, step 5).

**Gameplay test blueprint** (`GameplayTestBlueprint`): scenarios don't read the real content but test content with
the gameplay concepts the real content uses, so they prove mechanics without depending on the real numbers.
- Faction A (the Revelators' id): a leader whose death loses the game (aura, heal, silence, resources, a spreading
  plague), builder (it also tends an entity: a looping heal, like a repair), fighter, material and weapons stored in
  the leader's stash.
- Faction B (the UEE's id): a core whose destruction loses the game (research), builder, fighter, material and a
  faith-like morale (+1 initiative).
- Further entities: an archer (targeted damage: flat with a bonus against armoured, health-scaled, a special damage
  type, a crippling debuff), a brute (size 2, armoured and shielded, interception), a hall (multi-tile, walkable area,
  production without an action or helpers: a fighter at once, an archer over turns, a brute that never fits on its
  one-column walkable area), a tower (high ground with a closing
  ascendable path), a mine (on a material tile, 3 turns, helper limit, income with a cost and diminishing return), a
  shrine (morale income, one per player), a marker (no build time, carries the dread aura) and a bomber (its action
  ends with a blast hurting every unit next to it, its own player's too).
- `Scenario(startingEntities)` starts both factions with other entities; `GameplayTestBlueprintTests` checks that
  every referenced id exists and every definition creates its core object. When a feature brings a concept the
  blueprint lacks, add a generalized version of it (not a copy of the real numbers).

**Maps** are text grids, one character per tile: `.` grass, `^` mountains, `~` marsh, `s` scraps, `c` celestium; a
digit reserves a start area for that player (the bounding box of its tiles), `*` tiles form free square start areas
assigned with the session's seed (the standard 20×20 map, `StandardMaps.TwentyByTwenty`, used by the bot games). Start
tiles are grass. Starting entities grow around their start area (they may reach past it); keep two players' start
areas apart, or their starting entities can claim the same tiles and both be cancelled. Scenario maps keep start areas
off the map's edges when a structure's path must not face the edge.

**Bot games** (`BotGames`): the AI player (`ai/LowAgeAI`: `RandomBot` decides random legal commands through each peer's
`LocalPlayer`, every decision a probability in `BotWeights`; `AiController` takes its steps as its game's turn flow
calls for them) plays every player of the real content on the standard map. `BotGame` ticks each peer's controller and
runs the session after each step, so the bot games test exactly the AI that plays in the game. Groups of games run in
parallel (group 0 with the default weights, every other group with its own randomly varied weights, half of each group's
games with shuffled delivery). By default every run draws its seeds and weights at random (never the same games twice,
to find new bugs; the scenario tests are the baselines): 10 groups × 50 games listed in a random order, started for 2.5
minutes, so a run takes about 3 minutes (about 150 games on a 12-thread machine; the test project uses the server GC
for that). `LOWAGE_BOT_MINUTES` sets the time (0: every game), `LOWAGE_BOT_GROUPS` and `LOWAGE_BOT_GAMES_PER_GROUP` the
list, `LOWAGE_BOT_FIXED=1` plays the same games every run (group g's seeds g × 10000 + 1, 2, …, every game unless a
time is set), e.g. to compare a change's signals on equal games. Rule invariants (`BotChecks`: resources, vitals, action economy,
occupation and position, references to entities that are gone, abilities and behaviours, defeat, and, with what came
before, turn flow, vision at sync points and nothing changing once the game is over) are checked on every peer after
every event; the commands the bots give are checked against their contracts (`CommandContracts`: a move, an attack, an
ability, a placement or a cancel the game accepts takes effect on every peer; a refusal says why); liveness and runaways
(`Liveness`: every ability execution acknowledged by every player, an action phase within its actors, at most 1000
events per turn); every relayed event surviving a serialization round trip; and each game for consistent peers,
progress, combat and its save replaying to the same state at checkpoints (every 5 turns and at the end); 2 of every 20
games are played twice and must give the same events (ids aside). Problems are logged into one `report.md` (path in the
test output, under `%TEMP%\lowage-bot`) without stopping the game; every game's result and accepted commands are listed
in `games.md` next to it, to compare two runs that should play alike; the report's "Checks run" lists how often each
check ran (one that never runs checks nothing), and the five slowest and busiest turns (times vary with the machine's
load, so they are reported, not checked). Problems are ordered by severity and grouped across games (by kind and what
they point to, with the smallest seed); each says what led there (the last events and commands, the events about its
entity) and how to reproduce it: `LOWAGE_BOT_SEEDS` (comma separated `seed:weightsSeed`) plays just those games, as in a
full run, and writes their saves (`game-<seed>.save`, loadable in the game) next to the report, as every game with new
problems gets. Problems that match a known issue (`BotGames.KnownIssues`) are listed apart, and the test fails on new
ones: a bug a run finds that the change at hand doesn't fix is registered there, matched as narrowly as it can be (its
kind and what its detail says), with a line under "Known issues" below, and removed when it is fixed.
**Read the report after every run** (summary, groups, games with
problems): it is where data-only changes that break the game show up. A new problem may be an old bug a new random
game found: replay it with its reproduction line before blaming the change. For a longer run, use
`tools/bot-soak/Invoke-BotSoak.ps1`; each `RandomBot`'s `Accepted` and `Refused` (by kind and message) show what it ran
into.
To skip them in a quick run:
`dotnet test tests/core-tests/LowAgeCoreTests.csproj --filter "FullyQualifiedName!~BotGames"`. Not checked, on purpose:
a behaviour's origin may be gone (a behaviour can outlive its source, e.g. damage over time); a resource without a
bank that defines what a negative amount does may be in deficit (population: more units than supported population,
which makes them take double damage); a defeated player's stockpile (its storage went with its entities); "a player
sees their own entities" holds by definition, so the vision check looks at the tiles they stand on. Each check is
broken on purpose in its tests (`BotChecksTests`, `CommandContractsTests`, `LivenessTests`, `DeterminismTests`,
`RicherReportTests`, `BotStatisticsTests`, `ShrinkingTests`).

**Known issues** (`BotGames.KnownIssues`): none (2026-12-16).

**Bot soak** (on demand, the repository has no CI): `./tools/bot-soak/Invoke-BotSoak.ps1 [-Groups 10] [-GamesPerGroup
50] [-Minutes 60]` plays the bot games with seeds and bot weights drawn at random for that run (never the same games
twice), with every check, and prints the report's summary and path (exit code 1 on new problems). Each problem's
reproduction line (`LOWAGE_BOT_SEEDS="<seed>:<weights seed>"`) plays that game again exactly. Every bot games report
ends with signals: game length, win rates per faction, abilities never accepted, entities never built and the refusal
reasons that dominate. While it runs it shows its progress (also from cmd: `powershell -File
tools\bot-soak\Invoke-BotSoak.ps1`). `-Seeds "<seed>:<weights seed>,…"` plays just those games; `-Shrink` (off by
default, minutes per problem) then shrinks the problems found to the fewest commands that still show them (replaying the
game from the start each time with the rest of its commands): with `-Seeds` every problem of those games, otherwise the
new ones; `-ShrinkKind` keeps only kinds containing it. Each result (`shrunk-<seed>-<kind>.md` and its save) is written
next to the report. The game is event-sourced, so shrinking leaves out the bots' commands, never events: the commands
are recorded with references that survive a replay (`CommandScript`) and given again at the same moments
(`ScriptedBot`), and `Shrinker` keeps a cut while the same problem shows. The result reproduces the problem but
doesn't explain it (leaving out a command also changes later random rolls); once understood, it becomes a handwritten
scenario on the gameplay test blueprint. For a save replay mismatch, comparing the live game with its replay event by
event (`SaveReplay.ReplayInSteps`) shows the first event where they part.

**AI player tests** (`AiPlayerTests`): AI seats (`AiPlayer`: a seat's own core game with no views, and its
controller) play against each other through a slow relay (one request per frame, each seat ticked once a frame), as a
host would run them in the game: they keep the game going, stay consistent at every sync point, and an AI waits until
its game applied what it requested before it goes on.

### 2. Godot-hosted tests (tests that create nodes / call `GD.*`)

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
- Ignore the RID/ObjectDB "leaked at exit" errors at shutdown.
- Rider integration still works (Rider passes its own runner via positional args; the `--` user-args path is ours).
- The test project's `Godot.NET.Sdk` version must match the game's (4.5.1); a mismatch shows up as
  `MissingMethodException` on Godot APIs.

Creating entity nodes initializes their renderer, which needs a running game (`Players.Current`). Test entity rules
through their core objects (`ActorStats`, `EntityLifecycle`, `StructureFootprint`, ...) instead of adding more Godot
setup; the former `StructureNodeTests`/`EqualityTests` were rewritten that way.

### 3. Godot smoke test (save replay inside the game)

The only check that runs the Godot side end to end: the game host and map view, `ClientGame`'s event dispatch and the
per-frame event pipeline. Game rules are checked by the pure .NET tests (runner scenarios and bot games); this only
answers "does the game still load and play these saves without errors?". Each save is replayed twice, one Godot
process each: through the normal `ClientGame` save-loading path, and through the live receive path
(`ClientGame.OnNewGameEventRegistered`, as if its events arrived over the network, in random batches of 1-8 per
frame). Both replay a save: the game knows it is loading (live: `GameEventQueue.ExpectSavedEvents`), so its local player
doesn't act on its own, and the save's commands of that player aren't taken for ones made in this client (they were
before 2026-12-16, and the live replay drifted from the game from its first build on; bot game 68 then failed).
Input: `tests/save-replay/saves/*.save` (`.gitattributes` keeps them byte for byte): 5 recorded games, chosen on
2026-12-15 from the 20 earlier curated ones as the fewest events covering every event type and every ability and entity
id of the 20 (the other 15 are in the history), `bot-game-68.save`, a whole bot game (Revelators against UEE, 16
turns, 711 events), and `human-vs-ai-uee-game-end.save`, a human (Revelators) against an AI seat (UEE) up to the turn
the human destroyed the AI's battery core (1896 events, 2026-12-16).

```powershell
dotnet build LowAge.csproj
./tools/save-replay/Invoke-SaveReplay.ps1                    # every save loaded and live-delivered (exit 1 unless all clean)
# options: -NoLiveDelivery, -SavesPath <dir>, -Filter "name*.save", -TimeoutSeconds <n>
```

Run it before opening a PR that touches the engine layer, the event pipeline or loading (expected: every replay
`clean`, about a minute).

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
- History: until 2026-12-15 the tool also compared each replay's end state (a core `GameSnapshot`) with committed
  baselines, between perspectives and between live delivery patterns, on 20 saves; that was the regression check
  while the rules moved into the core (the headless runner plan, completed and removed on 2026-12-15). It found the
  save-loading race
  (2026-12-06: deferred turn notifications let events run before their handlers, fixed by `GameNode`'s ordered queue)
  and the engine's `Handle is not initialized` race (2026-12-07, fixed by `CachedResources`). The runner scenarios and
  bot games replaced it.

## Direction (agreed with the user, not built yet)

1. **Core rules tests as plain .NET tests** — grow this as rules move into plain classes. Minimize Godot-dependent tests.
2. **Event-scenario tests**: a scenario = curated list of game events (the same JSON the save files contain) replayed
   through the real event pipeline, followed by assertions on the resulting game state. Deterministic, textual, and
   reviewable — the main way Claude should verify features. Open problem: event schemas change often; ideas to
   evaluate: build scenarios with C# builders (compile-time checked, refactor-friendly) instead of raw JSON; keep
   scenarios small and focused; a "re-record"/migration step; assertions via a state snapshot query API.
3. **Random "monkey" AI player** (à la Slay the Spire's automated testing): plays random legal actions through the
   same event API for N turns across both factions and reports exceptions, desyncs between peers, invariant
   violations (negative resources, units on impassable tiles, stuck phases).

Both 2 and 3 need a headless way to run the client simulation without UI/rendering — the same decoupling work as the
engine/core layering goal.
