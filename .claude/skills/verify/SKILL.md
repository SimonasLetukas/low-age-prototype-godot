---
name: verify
description: Build and test The Low Age after a change — regenerate data.json if data/ changed, build the game, run pure .NET tests, run Godot-hosted tests when relevant, and report results honestly. Use before saying a feature or fix is done.
---

# Verify a change

Run from the repo root. Report actual outcomes (counts, failures with messages); never claim green without running.

1. If anything under `data/` changed:
   `dotnet run --project data/generator/LowAgeDataGenerator.csproj` then `git diff --stat data/data.json` (expect a diff only when content changed).
2. Build the game (this is what Godot runs):
   `dotnet build LowAge.csproj -nologo -v q` → must be `0 Error(s)`. Don't chase pre-existing warnings, but don't add
   new ones in touched code.
3. Pure .NET tests (no game build; test classes run in parallel):
   `dotnet test tests/core-tests/LowAgeCoreTests.csproj -nologo`
   Baseline (2026-12-16): 536 passed, 0 failed, about 3 minutes (most of it the `BotGames`: random bot games on the
   real content, started for 2.5 minutes; run it in the background). Any failure is new — investigate.
   **If anything under `pathfinding/` changed** (or a movement/occupation/high ground fix touched it), run its test
   projects too and report their counts — a change there needs new or updated tests in them:
   `dotnet test pathfinding/multipurpose/MultipurposePathfindingTests/MultipurposePathfindingTests.csproj -nologo`
   (baseline 2026-12-16: 97 passed) and `dotnet test pathfinding/dijkstra/DijkstraMapTests/DijkstraMapTests.csproj
   -nologo` (41 passed). If a complex scenario of `PathfindingPipelineTests` was added or changed, tell the user the
   Google Sheet needs it (Claude doesn't edit the sheet): give them the scenario's grids as a CSV block in the sheet's
   layout (see testing.md, the pathfinding test projects).
   This includes the **headless runner scenarios** (whole games of every peer without Godot, with the consistency
   check): report them on their own with
   `dotnet test tests/core-tests/LowAgeCoreTests.csproj -nologo --filter "FullyQualifiedName~LowAgeTests.Runner"` (a
   `PeersDivergedException` means the peers' states differed: a desync, never "flaky"). For a quick run while
   iterating, skip the bot games with `--filter "FullyQualifiedName!~BotGames"`, but run them before finishing.
   **Always read the bot games' `report.md`** (path in the test output): new problems fail the test; also check the
   known issues and the groups (games ending, average turns) for anything the change made worse, and report what you
   found. The games are new every run: a new problem may be an old bug, so replay it with its reproduction line
   (`LOWAGE_BOT_SEEDS`) before blaming the change, then fix it or register it as a known issue. The groups' numbers
   vary from run to run; to compare them on equal games, run with `LOWAGE_BOT_FIXED=1` before and after the change.
   Engine-layer tests (app/): `dotnet test tests/LowAgeTests.csproj -nologo --filter "FullyQualifiedName!~MyTest"`
   (baseline 2026-12-16: 64 passed).
4. Godot-hosted tests (the engine-layer project inside Godot; if you touched app/ code those tests cover):
   ```powershell
   dotnet build tests/LowAgeTests.csproj -nologo -v q
   & "C:\Program Files\Godot_v4.5.1 Mono\Godot_v4.5.1-stable_mono_win64_console.exe" --headless --path . res://RiderTestRunner/NetCoreRunner.tscn -- "C:/Repos/.mono/xUnitTests/bin/Debug/LowAgeTests.dll"
   ```
   Read the `[FAIL]` blocks and the `GODOT TEST RESULT:` line (baseline 2026-12-15: 66 passed,
   0 failed). Ignore leak errors printed at exit. Run long commands in the background if they may exceed 2 minutes.
5. Godot smoke test (whenever the engine layer, the event pipeline, loading or content changed; run in the
   background, about a minute): `./tools/save-replay/Invoke-SaveReplay.ps1` → every replay `clean` (each save is
   loaded and live-delivered inside Godot). A `degraded` or `broken` replay names its log in `%TEMP%\lowage-save-replay`:
   read it. Game rules are checked by step 3 (runner scenarios and bot games), not here.
6. Self-review the diff: no Godot signals added in inner layers, every `+=` has a `-=`, no `System.Random`, no
   leftover files (`*.orig`, temp, commented-out experiments), docs/diagrams updated if a process changed;
   read the diff's added comments against CLAUDE.md's comment rules (no comments narrating how code works or how
   it changed, none pointing to plans) and remove those.
7. Finish with the manual in-game verification steps for the user (see CLAUDE.md "Definition of done"), and run the
   scenario coverage check for them (step 5 there): find the runner scenario covering each step
   (`tests/core-tests/Runner`, named after its section letter and number) or write one on the gameplay test blueprint
   (extend the blueprint when a concept is missing) instead of leaving it manual only. For each step it cannot play
   yet, check whether game logic behind it still lives in the engine layer and migrate that to the core whenever
   possible (behaviour-preserving: scenarios and bot games passing), then write the scenario; if that is too big for
   the change, note it as a follow-up and tell the user. Only true UI stays manual.
8. Bot upkeep (CLAUDE.md, definition of done, step 6): does the change add an ability type or player command the bot
   doesn't use yet (`RandomBot.Use` / `RandomBot.Act` in `ai/LowAgeAI`, `BotWeights`, its contract in
   `CommandContracts`), state that needs an invariant (`BotChecks`), or fix a known issue (remove its
   `BotGames.KnownIssues` entry)?
9. If the change bumped `Save.CurrentGameVersion`, tag the bumping commit `vX.Y.Z` and push the tag (CLAUDE.md, rule 4).
