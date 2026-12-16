# CLAUDE.md — The Low Age (prototype)

Competitive, asymmetric, turn-based war game (simultaneous **planning phase** + initiative-driven **action phase**) on a
large square-tile map. Online multiplayer with an authoritative relay server. Built in **Godot 4.5.1 (.NET) + C# on
.NET 10**. Visual fidelity is deliberately out of scope ("prototype"); the current focus is **adding missing game
content** (units, structures, abilities, behaviours, effects), each addition usually building on the previous one.

Deeper reference (read the relevant one before working in that area):

| Doc | When |
|---|---|
| [docs/claude/architecture.md](docs/claude/architecture.md) | Networking, game events, turns, startup, autoloads, layering |
| [docs/claude/core-entity-model.md](docs/claude/core-entity-model.md) | Agreed design (not implemented yet): core entity/map model, decisions, remaining migration steps |
| [docs/claude/gameplay-systems.md](docs/claude/gameplay-systems.md) | Abilities / behaviours / effects / validators / filters, implementation status |
| [docs/claude/data-pipeline.md](docs/claude/data-pipeline.md) | Adding or changing content in `data/`, regenerating `data.json` |
| [docs/claude/testing.md](docs/claude/testing.md) | Running .NET and Godot-hosted tests, testing strategy and roadmap |
| [docs/claude/bot-verification-plan.md](docs/claude/bot-verification-plan.md) | Bot plan: what the bot games verify and report, what comes next, and the plan for an in-game AI player |
| [docs/claude/game-design.md](docs/claude/game-design.md) | Design pillars, factions, glossary, external links |
| [docs/claude/visual-identity.md](docs/claude/visual-identity.md) | Only when asked to create/adjust visual assets |

Skills: `/add-content` (new ability/behaviour/effect end-to-end), `/add-game-event`, `/verify`, `/godot-editing`
(.tscn/.uid mechanics, lifecycle gotchas, headless runs).

## Commands

```powershell
dotnet build LowAge.csproj                       # game (also what Godot runs); 0 errors expected, ~200 warnings are normal
dotnet run --project data/generator/LowAgeDataGenerator.csproj      # regenerate data/data.json from data/Collections — ALWAYS after editing data/
dotnet test tests/core-tests/LowAgeCoreTests.csproj                          # pure .NET tests: core, runner scenarios, bots (no game build, parallel)
dotnet test tests/LowAgeTests.csproj --filter "FullyQualifiedName!~MyTest"   # engine-layer tests (app/), no Godot runtime
dotnet test pathfinding/multipurpose/MultipurposePathfindingTests/MultipurposePathfindingTests.csproj   # pathfinding (movement, occupation, high ground)
dotnet test pathfinding/dijkstra/DijkstraMapTests/DijkstraMapTests.csproj                               # the graph search under it
```

Godot-hosted tests (the engine-layer project inside Godot, for tests that create nodes or call `GD.*`), see testing.md:

```powershell
dotnet build tests/LowAgeTests.csproj
& "C:\Program Files\Godot_v4.5.1 Mono\Godot_v4.5.1-stable_mono_win64_console.exe" --headless --path . res://RiderTestRunner/NetCoreRunner.tscn -- "C:/Repos/.mono/xUnitTests/bin/Debug/LowAgeTests.dll" [name-filter...]
```

Godot smoke test — replay the smoke test saves (`tests/save-replay/saves`) headlessly inside the game, through save
loading and through live delivery, and check they finish cleanly (game rules are checked by the pure .NET tests), see
testing.md:

```powershell
./tools/save-replay/Invoke-SaveReplay.ps1 [-NoLiveDelivery]
```

Note: the engine-layer test project's output path is `../../.mono/xUnitTests/...` i.e. **outside** the repo
(`C:\Repos\.mono`).

## Repository layout

```
app/startup      Entry scene; routes to client / server / DebugQuickStart by OS feature tag
app/client       Client-only: menus, lobby, ClientGame, map rendering, camera, mouse, UI (interface/)
app/server       Server-only: ServerLobby, ServerGame (event relay; phase coordination via core TurnCoordinator), map Creator
app/shared       Used by both: Game base, game rules still in Godot nodes (game/abilities|behaviours|entities|...),
                 static/ autoloads (ContentData, Client, Server, Players, Config, ClientState, GameMetrics, ...)
core/            Pure .NET core rules/state (namespace LowAgeCore, no Godot reference; global usings, aliases Core/Data)
runner/          Pure .NET headless runner: whole games of core peers + an in-process relay, for scenario tests
ai/              Pure .NET AI player (LowAgeAI): a seat's own core game + a controller deciding like the random bot;
                 the host's client (who started the game) plays the AI seats (AiSeatHost)
data/            Pure .NET console project: content definitions (Domain/ types, Collections/ instances) -> data.json
common/          Pure .NET shared primitives (Id, ValueObject, Vector2Int, Area, extensions)
pathfinding/     Pure .NET pathfinding libraries (+ their own test projects): where units can move, what blocks them
                 (terrain, occupation per team and size, high ground, ascendables) — see architecture rule 8
tests/           xUnit tests: core-tests/ (LowAgeCoreTests, pure .NET: core, runner scenarios, bots) and LowAgeTests.csproj
                 (engine layer, app/; RiderTestRunner/ hosts it inside Godot); save-replay/ saves for the Godot smoke test
docs/            *.excalidraw diagrams (abilities, turns) + docs/claude/ (these AI-facing docs)
assets/          Sprites, fonts, cursors, maps, colour palettes (*.gpl)
```

## Architecture rules (follow these)

1. **Layering — engine vs. core.** Long-term goal: decouple core game rules from Godot so the engine (or 2D→3D) can be
   swapped. *Core* = game rules/state; it should be plain .NET with C# patterns. *Outer/engine* layer = Godot-facing code
   (input, rendering, scenes, networking transport). The refactor toward this is in progress (agreed with the user,
   2026-12-06; plan and status in architecture.md "Layering"). Core code lives in `core/` (`LowAgeCore.csproj`, no
   Godot reference, so it *cannot* use Godot APIs); most rules still live in Godot nodes under `app/shared/game`. New
   rule logic goes into `core/` when its dependencies allow, otherwise into plain C# classes that nodes delegate to.
   Every refactor step must be behaviour-preserving: the runner scenarios and bot games pass unchanged and the Godot
   smoke test stays clean.
2. **C# events, not Godot signals.** Use `public event Action<...> Name = delegate { };` and raise directly. Godot
   signals are allowed **only at the engine boundary** where Godot exposes them (e.g. `Mouse` input signals,
   `Multiplayer.PeerDisconnected`, `ToSignal(..., "ready")`). Anything inward from there uses actions.
3. **Always unsubscribe.** Every `+=` in `_Ready`/`ConnectSignals`/`Initialize` gets a matching `-=` in `_ExitTree`
   (or the corresponding teardown).
4. **Game state changes only through game events** (`IGameEvent`). A client action that changes shared state must be
   raised as an event → `RegisterNewGameEvent` → server relays to all peers → each peer's `ExecuteGameEvent` applies it.
   Never mutate shared state directly from input/UI. Events must be **deterministic** to replay (saves are event lists);
   use the game's `SharedRandom` (`Game.Random`, server-seeded), never `System.Random`/`GD.Randi` for rules. Event classes live in
   `core/Events` and are JSON-serialized by `GameEventSerializer` (Newtonsoft `TypeNameHandling.Auto` restricted by the
   `GameEventTypeBinder` allowlist, stable names without assembly) → `init` properties, `required` where appropriate,
   `Guid Id { get; init; } = Guid.NewGuid()`.
   **Any change to an existing event's shape (added/removed/renamed field or type) must bump
   `Save.CurrentGameVersion`** — saves record the game version (plus a `data.json` hash) they were created with. Tag the
   commit that bumps it with the new version (lightweight `vX.Y.Z`, pushed: `git tag vX.Y.Z <commit>`,
   `git push origin vX.Y.Z`), like every earlier version.
5. **Game services come from the per-game `GameContext`** (`app/shared/game/context/`), passed explicitly — there is
   no global service locator (`GlobalRegistry` was removed 2026-12-06). Entities get it from `Entities` when created
   (`EntityNode.Context`); abilities, behaviours and effect chains use their owner's (`Context` properties); helpers
   take the specific service they need (`IEntityQueries`, `IMapQueries`, `ITurnQueries`, `IResourceService`,
   `IResearchService`, `IGameSession` — the core `Game`, whose `Perspective` is the local player). Only UI may look it up via `node.GetGameContext()`; static content data comes
   from `ContentData` (e.g. `ContentData.Instance.GetResearchBlueprintById`). **Commands go to the service directly** (e.g.
   `Context.Resources.RequestPayment(...)`, `Context.Research.GainResearch(...)`), never as "request" events.
   Game-rule notifications are per-game **core domain events** (there is no global event bus; `EventBus` was
   removed 2026-12-10): phase/action flow and the initiative queue are core `TurnFlow` events (`Context.TurnFlow`,
   the core `Game`'s); resource changes are `IResourceService` events; damage/heal, entity placed/destroyed and unit
   moved are `EntityRegistry` events (`Context.EntityRegistry`); high ground updates are `GameMap` events
   (`Context.Map.GameMap`); a player losing is `EffectContext.GameLost`. Client-only view events live in
   `ClientState`.
   Prefer direct wiring over new events.
6. **Content is data-driven.** Units/structures/abilities/effects/behaviours are defined in `data/` (C# → `data.json`),
   then a runtime node implements the *type* (e.g. `Instant` → `InstantNode`). New content of an existing type is
   usually data-only. See data-pipeline.md.
7. **Text docs are the source of truth; diagrams are for humans.** When you change a process shown in
   `docs/abilities.excalidraw` or `docs/turns.excalidraw`, update the diagram too (text elements in the JSON), and
   keep `docs/claude/*` in sync with architectural changes.
8. **Movement and occupation: the pathfinding project first.** Where a unit can move or pass, what blocks it (terrain,
   occupation per team and unit size, footprints of larger units, high ground and ascendables, gates) is decided in
   `pathfinding/multipurpose` (`MultipurposePathfinding`). For any change or bug about movement, occupation, unit size
   or high ground, look there first, fix it there with a test in its own test project, and only then see what the core
   still needs (`core/Map/GameMap`, `TileGrid`, `core/Game/Rules/Movement`: they feed it the entities and their rules,
   e.g. who may pass through or stop on them, and ask it where units can go and stand). Its complex test scenarios are
   drawn in a Google Sheet the user keeps (link in `PathfindingPipelineTests`): read it, don't edit it; for a new or
   changed scenario give the user its grids as a CSV block to paste. Details: architecture.md "Movement and
   occupation".
9. **No leftovers.** Don't commit `*.orig`, `*.old`, backup/temp files, dead projects or commented-out experiments;
   delete them when found (mention it).

## Code conventions

- Godot scripts: `public partial class X : Node...`; one class per file, file name = class name. Scenes sit next to
  their script (`X.tscn`). Folders are kebab-case.
- Scene factories: `const string ScenePath = @"res://..."`, `private static X Instance() => CachedResources.Instantiate<X>(ScenePath);`,
  `public static X InstantiateAsChild(..., Node parentNode)` which adds the child **then** initializes it. Load scenes and
  textures used repeatedly through `CachedResources`, not `GD.Load` (works around a Godot .NET GC-handle race, see the class).
- Child lookup: `GetNode<T>(nameof(T))` / `GetNode<T>($"{nameof(T)}")` — node names match type names.
- Autoload singletons: `public static X Instance = null!;` + `Instance ??= this;` in `_Ready`.
- Nullable enabled. Late-initialized members use `= null!`. Prefer `is false`, `is null`, `is not null` over `!`/`==`.
- Collections: `IList<T>` properties, `[]` collection expressions, LINQ freely.
- Logging: `Log.Info(nameof(Class), nameof(Method), message)` / `Log.Error(...)`; guard chatty logs with
  `if (Log.DebugEnabled)` / `Log.VerboseDebugEnabled`. (Older code uses `GD.Print` — don't spread it.)
- Validation returns `ValidationResult` (`Valid` / `Invalid(message)`), not exceptions; UI surfaces messages via
  `ClientState.RaiseValidationError`.
- Player identity: `Player.StableId` for anything in the game domain (rules, state, events, saves, collections);
  peer `Player.Id` only for network/session concerns (menu, lobby, RPC targeting, connections, local player).
- Runtime classes configured by a data blueprint declare it: Godot nodes implement `INodeFromBlueprint<TBlueprint>`
  (`SetBlueprint`, `InstanceId`-based equality), core classes implement `IClassFromBlueprint<TBlueprint>` (blueprint
  as the first constructor parameter, exposed as `Blueprint`; a subclass with a more specific blueprint implements it
  again). Core code never refers to the engine layer, not even in comments. Naming: `Data X → core X → Godot XNode`
  (one blueprint type → one core class of the same name); how to handle the resulting name clashes until namespaces
  are flattened: architecture.md "Layering".
- IDs are value objects in `data/Domain/**/XxxId.cs`: `new AbilityId($"{nameof(Faction)}{nameof(Name)}".ToKebabCase(), true)`.
- Comments: XML summaries on public members are fine. Inside method bodies (and in tests) avoid comments, except one
  that gives a non-obvious *reason* the code can't show (e.g. a rule or context from outside the class). Never write
  comments that explain how the code works, that narrate a change (what it was before, what was fixed, "also", "now",
  "no longer"), or that refer to plans or other temporary docs (they get deleted). Summaries describe what the member
  does as it stands, not its history. Bug history and reasons for a change go in the commit message, the PR and the
  relevant doc.
- Spelling follows the codebase's British English (`Behaviour`, `Armoured`, `labour`); custom words are in
  `LowAge.sln.DotSettings`.

## Workflow

- Work on a **feature branch** (`feature/...`, `fix/...`, `chore/...`); never commit directly to `main`.
- When the work is done and verified: commit, push, and **open the PR against `main` without asking**, then send the
  user the PR link to review (with the manual verification steps in the PR description). Never merge it yourself.
- Commit messages: one line of semicolon-separated items in past tense, e.g.
  `Implemented Camou's Silent Assassin ability; Fixed issue with ...; Leader's X duration increased ...`.
- Editing `.tscn` by hand is allowed — load the `/godot-editing` skill first. Never invent uids: after adding new
  `.cs`/assets run `godot --headless --path . --import` to generate `.uid` sidecars, and commit them.
- **Definition of done** for a feature:
  1. `dotnet build LowAge.csproj` has 0 errors; `data.json` regenerated if `data/` changed (commit both).
  2. Relevant tests pass (pure .NET incl. the headless runner scenarios and bot games; the pathfinding test projects
     whenever `pathfinding/` changed, with new or updated tests there for the change; Godot-hosted if touched); add
     tests for new pure logic. **Read the bot games' `report.md`** (its path is in the test output): new problems fail
     the run, but also look at the known issues and the groups (games ending, average turns) for anything the change
     made worse. Every run plays new random games, so a new problem may be an old bug the change didn't cause: replay
     it with its reproduction line, then fix it or register it as a known issue; to compare signals on equal games,
     run with `LOWAGE_BOT_FIXED=1` before and after the change. The Godot smoke test (`tools/save-replay/Invoke-SaveReplay.ps1`) is clean.
  3. Diagrams/docs updated if a process changed.
  4. Tell the user **step-by-step manual verification** in-game (which faction/unit, what to click, what to expect,
     incl. multiplayer/second-client and save/load aspects when relevant). The user tests in-game and can share logs.
  5. **Scenario coverage check** (when opening the PR): for each manual verification step of the PR, find the runner
     scenario that covers it (`tests/core-tests/Runner`, one class per section, tests named after their section letter
     and number, see testing.md "Scenario sections and names"), or write one on the gameplay test blueprint (adding a
     generalized version of a concept it lacks), so the step is checked automatically from then on. For each step the
     runner **cannot** play yet, find the game logic behind it that still lives in the engine layer (rules in Godot
     nodes, not drawing or input) and migrate it to the core in the same PR whenever possible (behaviour-preserving:
     scenarios and bot games passing), then write its scenario; when the migration is too big for the PR, say so in
     the PR and note it as a follow-up in the relevant doc. Only what is truly UI (what the player sees or clicks)
     stays manual. List in the PR which scenarios cover which steps.
  6. **Bot upkeep**: check whether the change needs the random bot or its checks to change, so the bot games keep
     exercising everything a player can do: a new ability type or player command (`LocalPlayer`) needs a case in
     `RandomBot.Use` / `RandomBot.Act` (`ai/LowAgeAI`, and a `BotWeights` probability) and its contract in
     `CommandContracts`, a new kind of state that must stay consistent may need an invariant in `BotChecks`, and a
     fixed bug that was a known issue loses its `BotGames.KnownIssues` entry.
