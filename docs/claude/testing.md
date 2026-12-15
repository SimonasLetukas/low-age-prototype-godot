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

Pathfinding libraries have their own test projects under `pathfinding/`.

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
names the differing line. Scenarios are built with `ScenarioBuilder` (content, players, a text-grid map — the
standard 20×20 one by default —, gameplay options, seed), drive each peer's `LocalPlayer` and `session.Run()` until
settled. They live in `tests/core-tests/Runner` (one test per catalogue item of `docs/claude/headless-runner-plan.md`, named
after its ID) on the gameplay test blueprint (`GameplayTestBlueprint`: test content with the gameplay concepts the
real content uses; `Scenario(startingEntities)` and small text maps set a scenario up, `Play` holds common steps); see
`TurnFlowScenarios` and `BlueprintSmokeScenarios` for the style. They run with the
pure .NET tests.

`BotGames` lets bots (`LowAgeRunner.Bot`, random legal commands through each peer's `LocalPlayer`) play the real
content on the standard map for 8 fixed seeds in parallel (half with shuffled delivery, half with randomly varied
`BotWeights`). Rule invariants (resources, vitals, action economy, occupation and position: `BotChecks`) are checked
on every peer after every event, and each game is checked for consistent peers, progress, combat and its save
replaying to the same state; problems are logged into a `report.md` (path in the test output, under
`%TEMP%\lowage-bot`) without stopping the game, and the test fails when there are any. Plan for more checks and richer
reports: `bot-verification-plan.md`. A data-only change that breaks the game shows up there. For a longer soak, run more
seeds and turns locally with `BotGame`, and other behaviour with `BotWeights` (each decision's probability) or
`BotWeights.Default.Vary(random)`; each bot's `Accepted` and `Refused` (by kind and message) show what it ran into.

`SaveReplayScenarios` replays the curated saves (section 3) with the core alone (`LowAgeRunner.SaveReplay`, the real
`data.json`, default gameplay options for saves from before v0.6.6): each ends in its committed baseline, and every
player's replay in the same shared state. A baseline difference there and in the Godot tool means the rules changed;
in the Godot tool only, the engine layer did.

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

### 3. Save replay (headless, real game code)

Replays saved games through the normal `ClientGame` save-loading path, without a server or UI interaction, one Godot
process per save. Default input is the curated verification set committed next to its baselines,
`tests/save-replay/saves/*.save` (20 recorded games, copied on 2026-12-11 from the user's
`%APPDATA%\Godot\app_userdata\LowAge\saves\saves-for-verification`; `.gitattributes` keeps them byte for byte). To
add a save to the set, copy it there and commit its baseline (`-UpdateBaselines -Filter <name>.save`) in the same PR.
Branch-specific saves stay in other folders of the user's saves (e.g. `backup-for-camou-infiltration-branch`); replay
them with `-SavesPath`.

```powershell
dotnet build LowAge.csproj
./tools/save-replay/Invoke-SaveReplay.ps1                                  # classify + compare with baselines (exit 1 on failure)
./tools/save-replay/Invoke-SaveReplay.ps1 -CheckDeterminism -AllPerspectives -CheckLiveDelivery   # + extra checks
./tools/save-replay/Invoke-SaveReplay.ps1 -UpdateBaselines                 # ONLY after an intended behaviour change
# other options: -SavesPath <dir>, -Filter "name*.save", -TimeoutSeconds <n>, -NoSnapshots, -BaselineDir <dir>
```

**This is the main regression check for gameplay changes**: run it before opening a PR that touches rules, and
always for refactors (expected result: every save `clean`, baseline `match`). When a change is *meant* to alter
outcomes, inspect the `.diff` files, update baselines with `-UpdateBaselines`, commit them in the same PR and explain
the differences in the PR description.

- `tools/save-replay/SaveReplayRunner.tscn` (main scene override) registers the save's players locally (the
  perspective player gets offline peer ID 1 → `Players.Current`), sets the save and switches to `ClientGame`;
  `SaveReplayMonitor` waits for the game's `LoadingSavedGame` to turn false, prints
  `SAVE REPLAY RESULT: {json}` and quits (exit 0 finished, 2 timed out, 3 setup failed).
- The script classifies each save: **clean** (finished, nothing suspicious), **degraded** (finished, but C#
  exceptions / `Log.Error` / "Could not apply ..." were logged — typically older rules/content), **broken** (empty
  file, setup failed, timed out, crashed). Logs + `summary.json` go to `%TEMP%\lowage-save-replay`. Known engine noise
  (shader `custom_samplers`, leak reports at exit) is filtered out.
- **Fresh checkout / worktree**: run `godot --headless --path . --import` until `.godot/imported` is populated (the
  first run can stop after a few files; run it again). With missing imports every save is `broken`
  (`timed-out-while-loading`) and the `.err.log` files show `Unable to open file: res://.godot/imported/...`.
- **Replays must never write to the saves folder**: `SaveReplayRunner` sets `ClientGame.SavingEnabled = false`
  (a replay continues into the next planning phase, which would otherwise auto-save over `<GameId>.save`), and the
  script fails loudly if the folder's files change during a run. When testing changes to the tool itself, point
  `-SavesPath` at a copy of the saves.
- Classification is deterministic across runs (verified 2026-12-06 after fixing the save-loading race).
- **Snapshots** (the core `GameSnapshot`, also used by the headless runner and `SaveReplayScenarios`; written with
  `--snapshot <path>` a few frames after loading finished): turn, phase, actor in action, initiative queue; per player stockpile, max income, research, defeated;
  per entity (by `InstanceId`, which comes from the event stream) blueprint, owner, lifecycle state, position, size,
  rotation, high ground, modification flags, stats, attacks, action economy, behaviours (+ stacks, remaining duration),
  abilities (+ cooldown, disabled), working-on, creation progress. Sorted and rounded so identical state gives
  identical JSON (LF line endings). Only shared state belongs there — no selection, UI or fog-of-war visibility. Bump
  `GameSnapshot.FormatVersion` and update all baselines when changing the format.
- **Baselines**: `tests/save-replay/baselines/<save name>.json`, committed. They describe what the code *currently*
  does with each save, not what is correct — a difference means behaviour changed, which must be intended.
- **Determinism / perspectives**: `-CheckDeterminism` replays twice; `-AllPerspectives` replays as every player (the
  perspective player becomes `Players.Current`) and compares *shared* snapshots (`--shared-snapshot`): during the
  planning phase they omit the ability action, working-on entries and build helpers reserved by queued planning
  abilities, which by design exist only on the owner's client until planning ends; they also omit `InPlacement` /
  `Candidate` entities (transient, local to the placing client, random IDs). Any other difference is a bug:
  non-deterministic rules or rules that depend on the local player would desync multiplayer games.
- **Live delivery** (`-CheckLiveDelivery`, runner `--live-delivery one|all|random:<seed>`): instead of loading, the
  save's events are fed through the live receive path (`ClientGame.OnNewGameEventRegistered`) one per frame, all in one
  frame and in random 1-8 batches, as if received over the network; the shared end states must be identical. This is
  not the same state as a loaded save (rules guarded by "loading a saved game" behave live), so it's compared between
  delivery patterns, not with the baselines. To find where a divergence starts, bisect with the runner's
  `--max-events <n>` (deliver only the first n events) and compare `one` vs `all` shared snapshots.
- Fixed sporadic engine error (2026-12-07): `InvalidOperationException: Handle is not initialized` from Godot's
  `ScriptManagerBridge.SwapGCHandleForType` inside `GD.Load<PackedScene>` in scene factories (1-3 of 20 saves per run,
  mostly with `-CheckLiveDelivery`; end states were never affected). Cause: a race between the .NET finalizer freeing a
  dropped resource's managed wrapper and the main thread reloading the same, still engine-cached, resource. Scenes and
  repeatedly loaded textures now go through `CachedResources`, which keeps them referenced. If it reappears, look for a
  new `GD.Load` of a repeatedly loaded resource.
- Found and fixed with these checks (2026-12-06): `Turns` raises `PhaseStarted`/`ActionStarted` deferred, and both
  save loading and live event receipt could execute further events before those deferred handlers ran (income,
  requeues, cooldowns), making outcomes depend on frame timing / packet batching (non-deterministic replays,
  potential multiplayer desyncs). All client events now go through `GameNode`'s ordered queue, which stopped while
  `Turns.HasPendingDeferredEvents` (since core step 6 the turn notifications are synchronous and the guard is gone)
  — see architecture.md. Before the fix, live delivery of the same events gave up to
  three different end states per save.
- Saves created before 2026-12-06 carry no `GameVersion`/`DataHash`, so a replay can diverge from how the game was
  originally played without errors; that's acceptable for characterization (the baseline is what *today's* code does).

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
