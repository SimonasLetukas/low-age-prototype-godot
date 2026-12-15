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
| [docs/claude/bot-verification-plan.md](docs/claude/bot-verification-plan.md) | What the runner's bot games verify, how they report problems, what comes next |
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
```

Godot-hosted tests (the engine-layer project inside Godot, for tests that create nodes or call `GD.*`), see testing.md:

```powershell
dotnet build tests/LowAgeTests.csproj
& "C:\Program Files\Godot_v4.5.1 Mono\Godot_v4.5.1-stable_mono_win64_console.exe" --headless --path . res://RiderTestRunner/NetCoreRunner.tscn -- "C:/Repos/.mono/xUnitTests/bin/Debug/LowAgeTests.dll" [name-filter...]
```

Gameplay regression check — replay the curated saves (`tests/save-replay/saves`) headlessly, classify them and
compare their end state with committed baselines (`tests/save-replay/baselines`), see testing.md:

```powershell
./tools/save-replay/Invoke-SaveReplay.ps1 [-CheckDeterminism -AllPerspectives] [-UpdateBaselines]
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
data/            Pure .NET console project: content definitions (Domain/ types, Collections/ instances) -> data.json
common/          Pure .NET shared primitives (Id, ValueObject, Vector2Int, Area, extensions)
pathfinding/     Pure .NET pathfinding libraries (+ their own test projects)
tests/           xUnit tests: core-tests/ (LowAgeCoreTests, pure .NET: core, runner scenarios, bots) and LowAgeTests.csproj
                 (engine layer, app/; RiderTestRunner/ hosts it inside Godot); save-replay/ saves and baselines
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
   Every refactor step must keep the save replay baselines matching (behaviour-preserving).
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
8. **No leftovers.** Don't commit `*.orig`, `*.old`, backup/temp files, dead projects or commented-out experiments;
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
  2. Relevant tests pass (pure .NET incl. the headless runner scenarios; Godot-hosted if touched); add tests for new
     pure logic. Save replay check
     (`tools/save-replay/Invoke-SaveReplay.ps1`) is clean and matches baselines — or baselines were deliberately
     updated and the differences explained in the PR.
  3. Diagrams/docs updated if a process changed.
  4. Tell the user **step-by-step manual verification** in-game (which faction/unit, what to click, what to expect,
     incl. multiplayer/second-client and save/load aspects when relevant). The user tests in-game and can share logs.
  5. **Scenario coverage check** (when opening the PR): find each manual verification step of the PR in the catalogue
     of `docs/claude/headless-runner-plan.md` (section 2) and add the PR number to its item, or add a new item with
     its coverage label. For each step decide (a) whether the rule behind it could move further into the core (note
     it as a prerequisite or follow-up) and (b) whether a headless runner scenario can cover it (S, S+M, R) or it is
     UI only (U); commit the catalogue update in the same PR. Write the runner scenario test for each step the
     runner can play (`tests/core-tests/Runner`, named after its catalogue ID, on the gameplay test blueprint), so the step is
     checked automatically from then on. For each step the runner **cannot** play yet, find the game logic behind it
     that still lives in the engine layer (rules in Godot nodes, not drawing or input) and migrate it to the core in
     the same PR whenever possible (behaviour-preserving, save replay baselines matching), then write its scenario.
     When the migration is too big for the PR, record it in the plan (section 3) as a follow-up and say so in the PR.
     Only what is truly UI (what the player sees or clicks) stays manual. Once the runner's scenarios cover the
     catalogue, check against the implemented scenarios instead.
