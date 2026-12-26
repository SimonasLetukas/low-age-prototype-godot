# Testing

Two test projects (xUnit 2, FluentAssertions 7, Moq, AutoFixture):
- `tests/core-tests/LowAgeCoreTests.csproj`, pure .NET: references `LowAgeCommon`, `LowAgeData`, `LowAgeVisualData`,
  `LowAgeCore` and `LowAgeRunner`, not the game, so it builds without Godot, can't depend on the engine layer, and runs
  its test classes in parallel (xUnit's default). The core and data tests (`Core/`), the runner scenarios and bot games
  (`Runner/`) and other pure tests live here. The core and the pathfinding library grant it their internals.
- `tests/LowAgeTests.csproj`, the engine layer: references the game (`LowAge.csproj`) for tests of app/ code (game
  context, equality of nodes, Godot vector extensions, event serialization of app types). It links `TestContent` and
  `CoreTestData` from the pure project. Output goes to `.mono\xUnitTests\bin\Debug` next to the repository folder
  (e.g. `C:\Repos\.mono`); it can also run inside Godot ("Godot-hosted tests").

## Verifying a change

`./tools/verify/Invoke-Verify.ps1` (CLAUDE.md, Commands; the `/verify` skill) builds once, runs the core tests (without
the bot games), the engine tests, the Godot-hosted tests (`-Godot`) and the smoke test (`-Smoke`) at the same time,
then the bot games on their own (not with `-Fast`). It prints each stage's counts and time, the failing tests with
their first message line, the bot report's path and summary and every smoke replay that isn't clean; the full logs and
each stage's `.trx` stay under `%TEMP%\lowage-verify\<time>`, and the exit code is 1 on any failure. `-All` takes about
4.5 minutes, 3.5 of them the bot games.

**On macOS** the commands work in zsh, with: the `.ps1` scripts run by `pwsh`; Godot at
`~/Applications/Godot_mono.app/Contents/MacOS/Godot`; `%TEMP%` is `$TMPDIR`; the bot report's reproduction lines are
PowerShell (in zsh: `LOWAGE_BOT_SEEDS="…" dotnet test …`).

The pathfinding libraries have their own test projects (CLAUDE.md, Commands; rule 8): `PathfindingPipelineTests`
holds the occupation scenarios and the complex ones from the user's Google Sheet (link and legend at the top of the
complex scenarios; no new test goes there), `FollowerTests` a mover dragging a `Follower`, `BodyTests` a `Body`
(members standing as one, dragging a member's follower), `PassageTests` a mover with a `Passage` (its parity test: on
generated maps, a mover passing units reaches what one without the passage reaches once they are gone, at the same
costs) and `PushTests` an entity pushed (`GetPushPath`), each test's scenario drawn in a comment next to it.

## Pure .NET tests (default, fast)

Core rules (`core/`) are tested here directly, without Godot — prefer this for new rule logic. Tests build the
content they need instead of reading the real content: `tests/core-tests/Core/TestContent` assembles a data `Blueprint`
from what a test declares (plus default tiles, scraps/celestium and the test players' factions), `TestBlueprints`
creates units and structures with neutral defaults (a test states the values it relies on), and `CoreTestData`
provides the sample players; see `ResourceLedgerTests` or `GameApplyTests` for the style. Only `RealContentTests` reads
`data/data.json` (located via the test's source path, as the test output is outside the repository), to check that
the real content loads, its references exist and every definition creates its core object, and `RealVisualsTests`, to
check that the real visuals fit it and their images exist. `RecordedSavesTests` replays the smoke test's saves
headlessly with the real content: a save from before an event type existed must still replay to its end. Server-side
rules are only covered here (the save replay runs the client path): e.g. `TurnCoordinatorTests`.

In the engine-layer project, without the filter `--filter "FullyQualifiedName!~MyTest"`, `UnitTest1.cs` calls
`GD.Print` and **crashes the test host** (no Godot runtime), aborting the run.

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
style.

**Scenario sections and names.** Scenarios live in `tests/core-tests/Runner`, one class per section, each test named
after its section letter and number (e.g. `E6_Helpers_ShouldSpeedUpTheBuild_…`, several tests may share an ID):
C turn flow and multiplayer coordination (`TurnFlowScenarios`), D resources and research
(`ResourceAndResearchScenarios`), E entities, placement and building (`PlacementAndBuildingScenarios`), F movement,
map, vision and high ground (`MovementAndVisionScenarios`), G combat and damage (`CombatScenarios`), H abilities
(`AbilityScenarios`), I behaviours (`BehaviourScenarios`), J game end (`GameEndScenarios`), K AI seats
(`AiSeatScenarios`: AI seats one human peer hosts, `ScenarioBuilder.WithAiSeatsHostedBy`, ticked by
`Session.RunWithAiSeats` and compared with the peers at every sync point; `ScenarioBuilder.Continuing` continues a
save), L the event log (`EventLogScenarios`: each peer's `Game.StartEventLog` before `Session.Start`). A (session, tooling) and B (saves) have no classes: the session itself, `SaveTests` and the bot games' save
replays cover them. A new manual verification step of a feature becomes a test in its section, with the next free
number or the ID of the step it extends (CLAUDE.md, definition of done, step 6).

**Gameplay test blueprint** (`GameplayTestBlueprint`): scenarios don't read the real content but test content with
the gameplay concepts the real content uses (faction A with the Revelators' id and a leader whose death loses the game,
faction B with the UEE's and a core), so they prove mechanics without depending on the real numbers. A comment above
each of its entities, abilities and behaviours says the concept it stands for (e.g. the hauler and its cart: Pyre and
its cargo): read them to find what a scenario can use. Its sessions play research (`ResearchEnabled`), so research-gated
content is locked until researched. `Scenario(startingEntities)` starts both factions with other entities
(`Scenario(a, b)` each with its own); `GameplayTestBlueprintTests` checks that every referenced id exists and every
definition creates its core object. When a feature brings a concept the blueprint lacks, add a generalized version of it
(not a copy of the real numbers).

**Maps** are text grids, one character per tile: `.` grass, `^` mountains, `~` marsh, `s` scraps, `c` celestium; a
digit reserves a start area for that player (the bounding box of its tiles), `*` tiles form free square start areas
assigned with the session's seed (the standard 20×20 map, `StandardMaps.TwentyByTwenty`, used by the bot games). Start
tiles are grass. Starting entities grow around their start area (they may reach past it); keep two players' start
areas apart, or their starting entities can claim the same tiles and both be cancelled. Scenario maps keep start areas
off the map's edges when a structure's path must not face the edge.

## Bot games

`BotGames` (its summary has the settings): the AI player (`ai/LowAgeAI`, as in the game) plays every player of the
real content on the standard map, new random games every run within a time (about 3.5 minutes). By default the content
has no research needs, as if every player had all research, so the bots reach everything research gates (a save of
such a game carries that content's hash, so the game takes it for another version). `LOWAGE_BOT_RESEARCH=1` plays
research: the content keeps its research needs and the session's `ResearchEnabled` option is on (its saves carry it),
so what needs research is refused until its player has studied it, and what research replaces (e.g. a modified
ability) is played in its unresearched form first; the report's header says "research played".
`LOWAGE_BOT_SEEDS="<seed>:<weights seed>,…"` replays just those games and writes their saves (`game-<seed>.save`,
loadable in the game); `LOWAGE_BOT_FIXED=1` plays the same games every run, to compare a change's signals on equal
games. Without them: `dotnet test tests/core-tests/LowAgeCoreTests.csproj --filter
"FullyQualifiedName!~BotGames"`. The Revelators' starting entities include structures so the bots play them from the
first turn (the Outpost, the Shack; changes for testing that stay); the Obelisk (it needs Celestium next to it) and the
Barricade (its spikes hurt the units placed next to it at setup) stay builds. The UEE's include its implemented units
(the Horriors, the Surfer, the Marksman, the Mortar, the Hawk: its training is still commented out), for the same
reason.
- **What is checked**, on every peer after every event: rule invariants (`BotChecks`), the bots' commands against
  their contracts (`CommandContracts`: an accepted command takes effect on every peer, a refusal says why), liveness
  (`Liveness`), every relayed event surviving a serialization round trip; per game: consistent peers, progress,
  combat (in a game that didn't end: a loss may come without a fight), the save replaying to the same state, and some
  games played twice giving the same events. Each check is broken on purpose in its tests.
- **Not checked, on purpose:** a behaviour's origin may be gone (it can outlive its source); a resource without a bank
  that defines what a negative amount does may be in deficit (population: unsupported units take double damage); a
  defeated player's stockpile; a player's own entities' visibility (the vision check looks at the tiles they stand on).
- **The report** (`report.md`, path in the test output; **read it after every run**: data-only changes that break the
  game show up there): problems by severity, grouped across games, each with what led there and its reproduction line;
  how often each check ran (one that never runs checks nothing); the slowest turns; signals (game length, win rates,
  abilities never accepted, entities never built, dominant refusals). `games.md` next to it lists every game's result
  and accepted commands (moves through enemy units too): look there for a seed whose save shows a feature.
- **Known issues** (`BotGames.KnownIssues`): listed apart; the test fails on new problems. A new problem may be an old
  bug a new random game found: replay it before blaming the change. A bug the change at hand doesn't fix is registered
  there, matched as narrowly as it can be, with a line here, and removed when fixed. Currently: none.
- **Bot soak** (on demand, the repository has no CI): `./tools/bot-soak/Invoke-BotSoak.ps1 [-Groups 10]
  [-GamesPerGroup 50] [-Minutes 60] [-Turns 30] [-Research] [-Seeds "…"] [-Shrink] [-ShrinkKind <kind>]`.
  Shrinking cuts a game down to the fewest bot commands still showing a problem (`shrunk-<seed>-<kind>.md` and its
  save next to the report): it reproduces the problem but doesn't explain it; once understood, it becomes a scenario.
  For a save replay mismatch, `SaveReplay.ReplayInSteps` finds the first event where the live game and its replay part.

**AI player tests** (`AiPlayerTests`): AI seats play against each other through a slow relay, as a host would run them
in the game: they keep the game going, stay consistent at every sync point, and wait until their game applied what
they requested.

## Godot-hosted tests (tests that create nodes / call `GD.*`)

Only the engine-layer project runs inside Godot. `tests/GodotTestEntryPoint.cs` runs xUnit in-process
**sequentially** (Godot APIs don't tolerate parallel test threads); `RiderTestRunner/NetCoreRunner.tscn` executes it
inside a headless Godot (on macOS, the paths of "On macOS"):

```powershell
dotnet build tests/LowAgeTests.csproj
& "C:\Program Files\Godot_v4.5.1 Mono\Godot_v4.5.1-stable_mono_win64_console.exe" --headless --path . `
  res://RiderTestRunner/NetCoreRunner.tscn -- "C:/Repos/.mono/xUnitTests/bin/Debug/LowAgeTests.dll" [display-name substrings...]
```

It prints `[FAIL]` blocks and `GODOT TEST RESULT: passed X, failed Y, skipped Z` (exit code 0/1). A test needing Godot
is a `[GodotFact]` (skipped under plain `dotnet test`). Ignore the "leaked at exit" errors; a rare access violation
while Godot shuts down, after the result line, is engine noise (run it again). The test project's `Godot.NET.Sdk`
version must match the game's (a mismatch shows as `MissingMethodException`). Creating entity nodes needs a running
game (`Players.Current`): test entity rules through their core objects instead.

## Godot smoke test (save replay inside the game)

The only check running the Godot side end to end (the game host and map view, `ClientGame`'s event dispatch, the
per-frame event pipeline): does the game still load and play these saves without errors? `Invoke-SaveReplay.ps1`
(CLAUDE.md, Commands; `-Filter "name*.save"`, `-Parallel`, `-TimeoutSeconds`) replays each save twice, one Godot process
each: through the normal save-loading path, and through the live receive path (`ClientGame.OnNewGameEventRegistered`,
in random batches of 1-8 events a frame). Both know they replay a save (`GameEventQueue.ExpectSavedEvents`), so the
local player doesn't act. Run it before a PR touching the engine layer, the event pipeline or loading; each replay is
**clean**, **degraded** (finished, but C# exceptions, `Log.Error` or "Could not apply ..." logged) or **broken**
(setup failed, timed out, crashed); logs and `summary.json` go to `%TEMP%\lowage-save-replay`.

- Input: `tests/save-replay/saves/*.save` (kept byte for byte): recorded games covering every event type, ability and
  entity id but Camou's Infiltration and climbing down, among them `bot-game-68.save` (a whole bot game),
  `human-vs-ai-uee-game-end.save`, `wondrous-goo.save`, `wall-of-flames.save` (Pyre dragging its cargo) and
  `phantom-menace.save` (Pyre moving through enemy units), `mummy-and-roach.save` (Roaches spawned next to the
  Mummy and 4 tiles away, decaying and spitting, with research played), `parasite.save` (the Parasite seizing a
  Marksman, which attacks its own Horrior, is moved away and skipped, and dies of hits shared with the Parasite) and
  one for each Revelators structure's ability: `celestium-discharge.save`, `barricade.save` (two Barricades turned
  differently), `decompose.save`, `high-ground.save` (a Quickdraw on its Citadel) and `weapon-exchange.save`; for the
  UEE, `expert-formation.save` (two Horriors in formation; replay as player 1), `dismount.save` (a Shaman killing a
  Surfer, a Horrior reemerging on its tile), `mount.save` (a Horrior mounting for four turns, a Surfer taking its
  place), `critical-mark.save` (a Marksman marking a Big Bad Bull, a Surfer's attack consuming the mark),
  `deadly-ammunition.save` (a Mortar's two shells into the Revelators' units, a reload and a third),
  `piercing-blast.save` (a Mortar with Piercing Blast shelling armoured units, research off),
  `tactical-goggles.save` (a Hawk walking out, seeing the Revelators' units 8 tiles away), `leadership.save` (a Hawk
  leading a Marksman, which steps away and loses the bonus) and `health-kit.save` (a Surfer hitting the Horrior next
  to a Hawk, same-team combat on, the Horrior healed 1 at each planning phase's start).
- Each replay has its own user data folder (`APPDATA`), so the player's config, logs and saves stay untouched, and
  must never write to the saves folder (`ClientGame.SavingEnabled = false`; the script fails if the folder changes).
- `tools/save-replay/SaveReplayRunner.tscn` registers the save's players (the perspective player gets peer ID 1), sets
  the save or feeds it live (`--live-delivery`), and `SaveReplayMonitor` prints `SAVE REPLAY RESULT: {json}` and quits
  (exit 0 finished, 2 timed out, 3 setup failed).
- **Fresh checkout or worktree:** run `godot --headless --path . --import` until `.godot/imported` is populated (run it
  again if the first run stops early); otherwise every save is `broken` (`timed-out-while-loading`).

What only shows on the screen (a look, an animation, sorting, hovering) is looked at with `/look-at-the-game`.
