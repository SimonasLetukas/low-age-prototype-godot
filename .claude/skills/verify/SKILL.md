---
name: verify
description: Build and test The Low Age after a change — regenerate data.json and visual.json if data/ changed, build the game, run pure .NET tests, run Godot-hosted tests when relevant, and report results honestly. Use before saying a feature or fix is done.
---

# Verify a change

Run from the repo root. Report actual outcomes (counts, failures with messages); never claim green without running.

1. Run the verify script **in the background** (it takes minutes) and read its summary:
   `./tools/verify/Invoke-Verify.ps1` plus switches for what the change touched:
   - `-Data` if anything under `data/` changed: regenerates `data.json` and `visual.json` first and shows their diff
     stat (a diff only when content or visuals changed; commit them with the change).
   - `-Smoke` whenever the engine layer, the event pipeline, loading or content changed; `-Godot` if you touched app/
     code the engine tests cover; `-All` for both (the usual run before opening a PR).
   - `-Fast` skips the bot games while iterating; run without it before finishing.
   It builds `LowAge.csproj` and both test projects once (`0 Error(s)` or the errors), runs the core tests (runner
   scenarios included), the engine tests, the Godot-hosted tests and the smoke test in parallel, then the bot games,
   and prints each stage's counts and time, every failing test with its first message line, the bot games' report path
   and summary, and each smoke replay that isn't `clean`; the full logs' folder is on its last line. Don't chase
   pre-existing build warnings; add none in touched code.
2. Every failing test is new: investigate. A `PeersDivergedException` in a runner scenario is a desync, never
   "flaky". **Read the bot games' `report.md`** and report what you found (CLAUDE.md, definition of done, step 2;
   testing.md, "Bot games"); `-BotSeeds "<seed>:<weights seed>"` replays a report's games. The bot games play the
   real content without research needs (as if every player had all research), so a new feature gated by research is
   played too; check its ability or entity isn't among the report's "never accepted" or "never built". A `degraded`
   or `broken` smoke replay names its log in the `smoke` folder of the logs: read it. In Godot-hosted runs, ignore
   leak errors at exit.
3. If `pathfinding/` changed (or a movement, occupation or high ground fix touched it): both pathfinding test projects
   (CLAUDE.md, Commands), with new or updated tests there. A new or changed complex scenario of
   `PathfindingPipelineTests` goes to the user as a CSV block for their Google Sheet (CLAUDE.md, rule 8).
4. Self-review the diff: no Godot signals in inner layers, every `+=` has a `-=`, no `System.Random`, no leftover
   files, docs and diagrams updated if a process changed, added comments within CLAUDE.md's comment rules.
5. When the change affects what the game shows, look at it (`/look-at-the-game`). Finish with the manual in-game
   verification steps, the scenario coverage check and bot upkeep (CLAUDE.md, definition of done, steps 5–7). If the change bumped `Save.CurrentGameVersion`, tag the bumping commit and push the
   tag (rule 4).

The script's stages one by one (e.g. a single test class with `--filter`) are in testing.md and CLAUDE.md's
Commands.
