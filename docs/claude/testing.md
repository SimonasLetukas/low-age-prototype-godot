# Testing

## Today

Test project: `tests/LowAgeTests.csproj` (xUnit 2, FluentAssertions 7, Moq, AutoFixture). It references the game
(`LowAge.csproj`), `LowAgeData` and `LowAgeCommon`. Output goes to `C:\Repos\.mono\xUnitTests\bin\Debug` (outside the
repo). Pathfinding libraries have their own test projects under `pathfinding/`.

### 1. Pure .NET tests (default, fast)

```powershell
dotnet test tests/LowAgeTests.csproj --filter "FullyQualifiedName!~MyTest"
```

Without the filter, `UnitTest1.cs` (`MyTest.Test1`) calls `GD.Print` and **crashes the test host** (no Godot runtime),
aborting the run. `EqualityTests` and `StructureNodeTests` fail under plain `dotnet test` because they need Godot.

### 2. Godot-hosted tests (tests that create nodes / call `GD.*`)

`tests/GodotTestEntryPoint.cs` gives the test assembly a `Main` that runs xUnit in-process **sequentially**
(`xunit.runner.utility` `AssemblyRunner`, no parallelism — Godot APIs don't tolerate parallel test threads, which is
what breaks parallel runs from Rider). `RiderTestRunner/NetCoreRunner.tscn` executes it inside a headless Godot:

```powershell
dotnet build tests/LowAgeTests.csproj
& "C:\Program Files\Godot_v4.5.1 Mono\Godot_v4.5.1-stable_mono_win64_console.exe" --headless --path . `
  res://RiderTestRunner/NetCoreRunner.tscn -- "C:/Repos/.mono/xUnitTests/bin/Debug/LowAgeTests.dll" [display-name substrings...]
```

- Prints `[FAIL]` blocks and a final `GODOT TEST RESULT: passed X, failed Y, skipped Z`; process exit code is 0/1.
- Optional substrings filter by test display name (e.g. `StructureNodeTests`).
- Ignore the RID/ObjectDB "leaked at exit" errors at shutdown.
- Rider integration still works (Rider passes its own runner via positional args; the `--` user-args path is ours).
- The test project's `Godot.NET.Sdk` version must match the game's (4.5.1); a mismatch shows up as
  `MissingMethodException` on Godot APIs.

Known failing (stale, need test-setup work): `EqualityTests` (blueprints without the stats `UnitNode` now requires)
and `StructureNodeTests` (`StructureNode.SetBlueprint` initializes `EntityRenderer`, which needs `Players.Current`).
Both are symptoms of rules being coupled to rendering — fix by decoupling rather than by adding more Godot setup.

### 3. Save replay (headless, real game code)

Replays saved games through the normal `ClientGame` save-loading path, without a server or UI interaction, one Godot
process per save. Default input is the user's curated verification set,
`%APPDATA%\Godot\app_userdata\LowAge\saves\saves-for-verification\*.save` (19 saves as of 2026-12-06, all clean) —
copies kept apart from the `saves` folder the game auto-saves into. Branch-specific saves live in other subfolders
(e.g. `backup-for-camou-infiltration-branch`).

```powershell
dotnet build LowAge.csproj
./tools/save-replay/Invoke-SaveReplay.ps1      # -SavesPath <dir>, -Filter "name*.save", -TimeoutSeconds, -Player <stableId>
```

- `tools/save-replay/SaveReplayRunner.tscn` (main scene override) registers the save's players locally (the
  perspective player gets offline peer ID 1 → `Players.Current`), sets the save and switches to `ClientGame`;
  `SaveReplayMonitor` waits for `GlobalRegistry.GetLoadingSavedGame` to turn false, prints
  `SAVE REPLAY RESULT: {json}` and quits (exit 0 finished, 2 timed out, 3 setup failed).
- The script classifies each save: **clean** (finished, nothing suspicious), **degraded** (finished, but C#
  exceptions / `Log.Error` / "Could not apply ..." were logged — typically older rules/content), **broken** (empty
  file, setup failed, timed out, crashed). Logs + `summary.json` go to `%TEMP%\lowage-save-replay`. Known engine noise
  (shader `custom_samplers`, leak reports at exit) is filtered out.
- **Replays must never write to the saves folder**: `SaveReplayRunner` sets `ClientGame.SavingEnabled = false`
  (a replay continues into the next planning phase, which would otherwise auto-save over `<GameId>.save`), and the
  script fails loudly if the folder's files change during a run. When testing changes to the tool itself, point
  `-SavesPath` at a copy of the saves.
- Classification is deterministic across runs (verified 2026-12-06 after fixing the save-loading race below).
- Saves created before 2026-12-06 carry no `GameVersion`/`DataHash`, so a replay can diverge from how the game was
  originally played without errors; that's acceptable for characterization (the baseline is what *today's* code does).
- Next steps (planned): state snapshot at the end of the replay (+ determinism check by replaying twice and from each
  player's perspective), golden snapshots for the clean saves as the safety net for the core refactor.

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
