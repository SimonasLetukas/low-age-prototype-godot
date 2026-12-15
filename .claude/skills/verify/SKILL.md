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
   Baseline (2026-12-15): 485 passed, 0 failed (incl. the `BotGames` groups, ~15 s). Any failure is new — investigate. If pathfinding changed, also run the tests under `pathfinding/**/**Tests`.
   This includes the **headless runner scenarios** (whole games of every peer without Godot, with the consistency
   check): report them on their own with
   `dotnet test tests/core-tests/LowAgeCoreTests.csproj -nologo --filter "FullyQualifiedName~LowAgeTests.Runner"` (a
   `PeersDivergedException` means the peers' states differed: a desync, never "flaky"). A failing `BotGames` group
   names its `report.md`: read it.
   Engine-layer tests (app/): `dotnet test tests/LowAgeTests.csproj -nologo --filter "FullyQualifiedName!~MyTest"`
   (baseline 2026-12-15: 62 passed).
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
   leftover files (`*.orig`, temp, commented-out experiments), docs/diagrams updated if a process changed.
7. Finish with the manual in-game verification steps for the user (see CLAUDE.md "Definition of done"), and run the
   scenario coverage check for them (step 5 there: each step's item in the headless runner plan's catalogue). For each
   step the runner can play (S, S+M), write its scenario test in `tests/core-tests/Runner` (named after the catalogue ID, on the
   gameplay test blueprint; extend the blueprint when a concept is missing) instead of leaving it manual only. For
   each step it cannot play yet, check whether game logic behind it still lives in the engine layer and migrate that
   to the core whenever possible (behaviour-preserving: scenarios and bot games passing), then write the scenario; if that is too
   big for the change, record it as a follow-up in the plan (section 3) and tell the user. Only true UI stays manual.
8. If the change bumped `Save.CurrentGameVersion`, tag the bumping commit `vX.Y.Z` and push the tag (CLAUDE.md, rule 4).
