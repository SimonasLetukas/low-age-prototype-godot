---
name: verify
description: Build and test The Low Age after a change — regenerate data.json and visual.json if data/ changed, build the game, run pure .NET tests, run Godot-hosted tests when relevant, and report results honestly. Use before saying a feature or fix is done.
---

# Verify a change

Run from the repo root. Report actual outcomes (counts, failures with messages); never claim green without running.
Run commands that may take over 2 minutes in the background.

1. If anything under `data/` changed: `dotnet run --project data/generator/LowAgeDataGenerator.csproj`, then
   `git diff --stat data/data.json data/visual.json` (a diff only when content or visuals changed).
2. Build the game: `dotnet build LowAge.csproj -nologo -v q` → `0 Error(s)`. Don't chase pre-existing warnings; add
   none in touched code.
3. Pure .NET tests: `dotnet test tests/core-tests/LowAgeCoreTests.csproj -nologo` (about 3 minutes, most of it the
   bot games). Every failure is new: investigate. Report the runner scenarios on their own
   (`--filter "FullyQualifiedName~LowAgeTests.Runner"`); a `PeersDivergedException` is a desync, never "flaky". While
   iterating, `--filter "FullyQualifiedName!~BotGames"` skips the bot games; run them before finishing.
   **Read the bot games' `report.md`** and report what you found (CLAUDE.md, definition of done, step 2;
   testing.md, "Bot games").
4. If `pathfinding/` changed (or a movement, occupation or high ground fix touched it): both pathfinding test projects
   (CLAUDE.md, Commands), with new or updated tests there. A new or changed complex scenario of
   `PathfindingPipelineTests` goes to the user as a CSV block for their Google Sheet (CLAUDE.md, rule 8).
5. Engine-layer tests: `dotnet test tests/LowAgeTests.csproj -nologo --filter "FullyQualifiedName!~MyTest"`; if you
   touched app/ code they cover, also inside Godot (CLAUDE.md, Commands): read the `[FAIL]` blocks and the
   `GODOT TEST RESULT:` line; ignore leak errors at exit.
6. Godot smoke test, whenever the engine layer, the event pipeline, loading or content changed (about a minute):
   `./tools/save-replay/Invoke-SaveReplay.ps1` → every replay `clean`. A `degraded` or `broken` replay names its log in
   `%TEMP%\lowage-save-replay`: read it.
7. Self-review the diff: no Godot signals in inner layers, every `+=` has a `-=`, no `System.Random`, no leftover
   files, docs and diagrams updated if a process changed, added comments within CLAUDE.md's comment rules.
8. Finish with the manual in-game verification steps, the scenario coverage check and bot upkeep (CLAUDE.md,
   definition of done, steps 4–6). If the change bumped `Save.CurrentGameVersion`, tag the bumping commit and push the
   tag (rule 4).
