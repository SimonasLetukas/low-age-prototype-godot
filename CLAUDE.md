# CLAUDE.md — The Low Age (prototype)

Competitive, asymmetric, turn-based war game (simultaneous **planning phase** + initiative-driven **action phase**) on a
large square-tile map. Online multiplayer with an authoritative relay server. Built in **Godot 4.5.1 (.NET) + C# on
.NET 10**. Visual fidelity is deliberately out of scope ("prototype"); the current focus is **adding missing game
content** (units, structures, abilities, behaviours, effects), each addition usually building on the previous one.

Deeper reference (read the relevant one before working in that area):

| Doc | When |
|---|---|
| [docs/claude/architecture.md](docs/claude/architecture.md) | Networking, game events, turns, autoloads, the client's views, movement and occupation, the AI player, layering |
| [docs/claude/gameplay-systems.md](docs/claude/gameplay-systems.md) | Entities, abilities, effects, behaviours, logic: what is implemented, cross-cutting and decided rules |
| [docs/claude/data-pipeline.md](docs/claude/data-pipeline.md) | Adding or changing content or its visuals in `data/`, regenerating `data.json` and `visual.json` |
| [docs/claude/testing.md](docs/claude/testing.md) | The test projects, runner scenarios, the gameplay test blueprint, bot games, the Godot smoke test |
| [docs/claude/game-design.md](docs/claude/game-design.md) | Design pillars, factions, glossary, external links |
| [docs/claude/visual-identity.md](docs/claude/visual-identity.md) | Only when asked to create/adjust visual assets: the style, and from an image to what the game draws |
| [docs/claude/balance.md](docs/claude/balance.md) | Changing costs, stats or rules for balance, measuring strength, preparing or reading playtests (the factions' [identities](docs/balance/identities.md), the [log](docs/balance/README.md) of balance changes: each one gets an entry) |
| [docs/balance/new-faction-brief.md](docs/balance/new-faction-brief.md) | Before giving the Revelators or the UEE a new kind of ability: what is reserved for the third faction |
| [docs/claude/balance-watch-list.md](docs/claude/balance-watch-list.md) | What is suspected and measured about the balance so far, before suspecting or measuring it again |
| [docs/claude/balance-plan.md](docs/claude/balance-plan.md) | Implementation plan (steps 1 to 3 done, one point open): the tools for balancing: two starts, the arena, abilities after a move, bots with a plan, swing charts, kept games |
| [docs/claude/uee-plan.md](docs/claude/uee-plan.md) | Implementation plan (agreed; steps 1 to 10 done): the rest of the UEE: Power (masks, chains of Power Poles, Power Dependency), the Temple, the cores' upgrades, training and research, the Vessel's Absorbent Field and Fortify, the Omen's Rendition (a doodad standing in as a unit), and both factions' missing descriptions |

Skills (procedures): `/add-content` (new content end to end), `/add-game-event`, `/verify`, `/look-at-the-game`
(screenshots and view state from a save replayed off screen), `/godot-editing` (.tscn/.uid mechanics, lifecycle gotchas,
headless runs), `/implementation-plan` (multi-PR plans, ending with a hard-coded solutions review and the clean-up of
these docs).

**Where knowledge goes.** A type's own rules are in its class's XML summary (`data/Domain`: what the data means; the
core class: how it plays); the docs map how things fit together, what is implemented, cross-cutting rules, decisions and
open points, without repeating the summaries; procedures are skills. A decision of the user's goes where it applies (a
class summary, or a `// Decided:` comment at a content definition in `data/Collections`), marked "decided", and
gameplay-systems.md indexes them: change them only with the user.

## Commands

```powershell
./tools/verify/Invoke-Verify.ps1 [-Fast] [-Godot] [-Smoke] [-All] [-Data]   # verify a change: build once, every test stage, a short summary
```

`-All`: everything (Godot-hosted tests and smoke test too), `-Fast`: no bot games, `-Data`: regenerate `data.json`
and `visual.json` first; `-BotMinutes <n>`, `-BotSeeds "<seed>:<weights seed>,…"` (the `/verify` skill). The stages
one by one (Godot-hosted tests, for tests that create nodes or call `GD.*`: testing.md):

```powershell
dotnet build LowAge.csproj                       # the game (what Godot runs): 0 errors; ~200 warnings are normal
dotnet run --project data/generator/LowAgeDataGenerator.csproj      # regenerate data/data.json and data/visual.json — ALWAYS after editing data/
dotnet test tests/core-tests/LowAgeCoreTests.csproj                          # pure .NET: core, runner scenarios, bot games
dotnet test tests/LowAgeTests.csproj --filter "FullyQualifiedName!~MyTest"   # engine layer (app/), no Godot runtime
dotnet test pathfinding/multipurpose/MultipurposePathfindingTests/MultipurposePathfindingTests.csproj   # pathfinding
dotnet test pathfinding/dijkstra/DijkstraMapTests/DijkstraMapTests.csproj                               # its graph search
./tools/save-replay/Invoke-SaveReplay.ps1 [-NoLiveDelivery]   # Godot smoke test: the smoke saves replayed in the game
```

## Repository layout

```
app/startup      Entry scene; routes to client / server / DebugQuickStart by OS feature tag
app/client       Client-only: menus, lobby, ClientGame, map rendering, camera, mouse, UI (interface/)
app/server       Server-only: ServerLobby, ServerGame (event relay; session rules: core SessionCoordinator), Creator
app/shared       Used by both: GameNode, entity/ability/behaviour views (game/), autoloads (static/), lobby
core/            Pure .NET game rules and state (LowAgeCore; no Godot reference)
ai/              Pure .NET AI player (LowAgeAI): a seat's own core game + the random bot's controller
runner/          Pure .NET headless runner: whole games of core peers + an in-process relay (scenarios, bot games);
                 LowAgeBalance/ the arena: fights and whole games to measure balance (balance.md)
data/            Pure .NET content definitions (Domain/ types, Collections/ instances) -> data.json
data/visual/     Pure .NET visual definitions (LowAgeVisualData: sprites, icons, …, by content id) -> visual.json
common/          Pure .NET shared primitives (Id, ValueObject, Vector2Int, Area, extensions), copying objects (Copying/)
pathfinding/     Pure .NET pathfinding (+ its test projects): where units can move and stand (rule 8)
tests/           core-tests/ (pure .NET), LowAgeTests.csproj (engine layer; RiderTestRunner/ hosts it in Godot),
                 save-replay/ (the smoke test's saves)
tools/           verify/, save-replay/ (the smoke test's runner), bot-soak/
docs/            *.excalidraw diagrams (abilities, turns) + docs/claude/ (these AI-facing docs)
assets/          Sprites, fonts, cursors, maps, colour palettes (*.gpl)
```

## Architecture rules (follow these)

1. **Core rules, engine views.** Game rules and state live in `core/` (plain .NET, no Godot); the engine layer (`app/`)
   is input, rendering, scenes and network transport, with nodes as views over core objects. New rule logic goes
   into the core; a rule found in a node moves there (definition of done, step 6), behaviour-preserving (runner
   scenarios and bot games pass, the Godot smoke test stays clean). Details: architecture.md "Layering".
2. **C# events, not Godot signals.** `public event Action<...> Name = delegate { };`, raised directly. Godot signals
   only at the engine boundary where Godot exposes them (e.g. `Mouse` input, `Multiplayer.PeerDisconnected`,
   `ToSignal(..., "ready")`).
3. **Always unsubscribe.** Every `+=` in `_Ready`/`ConnectSignals`/`Initialize` gets a matching `-=` in `_ExitTree`
   (or the corresponding teardown).
4. **Game state changes only through game events** (`IGameEvent`, in `core/Events`): a client action that changes
   shared state is requested as an event, the server relays it to all peers and each peer's core `Game` applies it;
   never mutate shared state from input or UI. Events must replay deterministically (saves are event lists): rules use
   the game's `SharedRandom` (`Game.Random`, server-seeded), never `System.Random`/`GD.Randi`. Events are serialized
   by `GameEventSerializer` (an allowlist, stable names): `init` properties, `required` where appropriate,
   `Guid Id { get; init; } = Guid.NewGuid()`. **Any change to an existing event's shape (added, removed or renamed
   field or type) bumps `Save.CurrentGameVersion`**, and the commit that bumps it gets a lightweight tag with the new
   version, pushed (`git tag vX.Y.Z <commit>`, `git push origin vX.Y.Z`).
5. **Game services come from the per-game `GameContext`** (`app/shared/game/context/`), passed explicitly: there is no
   service locator and no global event bus. Helpers take the service they need (`IEntityQueries`, `IMapQueries`,
   `ITurnQueries`, `IResourceService`, `IResearchService`, `IGameSession`: the core `Game`, whose `Perspective` is the
   local player); only UI looks it up (`node.GetGameContext()`); content comes from `ContentData`. Commands go to the
   service directly (e.g. `Context.Resources.RequestPayment(...)`), never as "request" events. Game-rule notifications
   are core domain events (`TurnFlow`, `EntityRegistry`, `GameMap`, `IResourceService`, `EffectContext.GameLost`);
   client-only view events live in `ClientState`. Prefer direct wiring over new events.
6. **Content is data-driven.** Units, structures, abilities, effects and behaviours are defined in `data/` (C# →
   `data.json`); a core class implements each *type* (e.g. `Instant` → core `Instant`, with `InstantNode` its view).
   New content of an existing type is usually data-only. What content looks like is data too, but never rules data: it
   lives in `data/visual/`, which the core doesn't reference. See data-pipeline.md.
   **No hard-coded solutions.** Code knows what a *type* means, never how particular content combines types: no content
   ids or numbers, no looking for one particular chain of definitions (e.g. "a wait whose next buff changes the size"),
   no silent assumptions about the content's shape (e.g. an entity's size of 1×1, a doodad being the only thing
   dragged). Test: if someone changes only `data/` (another timing, a longer chain, another entity, another size), does
   the feature still work? If not, let each type contribute its part (a method on its core class, as with `Execute`), so
   every combination works. If that is too big for the task, **ask the user before building the shortcut**, with both
   options; never present a shortcut as generic.
7. **Text docs are the source of truth; diagrams are for humans.** When you change a process shown in
   `docs/abilities.excalidraw` or `docs/turns.excalidraw`, update the diagram too (text elements in the JSON), and
   keep `docs/claude/*` in sync with architectural changes.
8. **Movement and occupation: the pathfinding project first.** Where a unit can move, pass or stand and what blocks it
   is decided in `pathfinding/multipurpose`: for any change or bug about movement, occupation, unit size or high
   ground, fix it there with a test in its test project, then see what the core still needs (`GameMap`, `TileGrid`,
   `Movement`). A new test goes in another test class than `PathfindingPipelineTests` (the user's scenarios, from their
   Google Sheet): a feature's own, or a fitting one such as `PushTests`; its scenario drawn in a comment next to the
   test method (architecture.md "Movement and occupation").
9. **No leftovers.** Don't commit `*.orig`, `*.old`, backup or temp files, dead projects or commented-out experiments;
   delete them when found (mention it). Temporary files and folders made for a piece of work (pages to pick from,
   scratch saves, photos, scripts), also outside the repository, are deleted when it is done, a plan's in its clean-up
   step. `SteamEmu/` folders (Aseprite leaves them next to the images it opens) are always deleted.

## Code conventions

- Godot scripts: `public partial class X : Node...`; one class per file, file name = class name; scenes next to their
  script (`X.tscn`); folders are kebab-case.
- Scene factories: `const string ScenePath = @"res://..."`, `private static X Instance() =>
  CachedResources.Instantiate<X>(ScenePath);`, `public static X InstantiateAsChild(..., Node parentNode)` which adds the
  child **then** initializes it. Load scenes and textures used repeatedly through `CachedResources`, not `GD.Load`.
- Child lookup: `GetNode<T>(nameof(T))`, node names match type names. Autoloads: `public static X Instance = null!;` +
  `Instance ??= this;` in `_Ready`.
- Nullable enabled; late-initialized members `= null!`; prefer `is false`, `is null`, `is not null` over `!`/`==`.
  Collections: `IList<T>` properties, `[]` expressions, LINQ freely.
- Logging: `Log.Info(nameof(Class), nameof(Method), message)` / `Log.Error(...)`, chatty logs guarded with
  `if (Log.DebugEnabled)` / `Log.VerboseDebugEnabled`; don't spread `GD.Print`.
- Validation returns `ValidationResult` (`Valid` / `Invalid(message)`), not exceptions; UI shows messages through
  `ClientState.RaiseValidationError`.
- Player identity: `Player.StableId` in the game domain (rules, state, events, saves, collections; `Player` equality
  uses it); the peer `Player.Id` only for network and session concerns (menu, lobby, RPC targeting, connections, the
  local player). The core never depends on peer ids.
- A class configured by a data blueprint implements `IClassFromBlueprint<TBlueprint>` (core; blueprint first in the
  constructor, exposed as `Blueprint`) or `INodeFromBlueprint<TBlueprint>` (nodes), named `Data X → core X → Godot
  XNode`; name clashes: architecture.md "Layering". Core code never refers to the engine layer, not even in comments.
- IDs are value objects in `data/Domain/**/XxxId.cs`:
  `new AbilityId($"{nameof(Faction)}{nameof(Name)}".ToKebabCase(), true)`.
- Comments: XML summaries on public members are fine, describing what the member does as it stands. Inside method
  bodies (and tests) only a comment giving a non-obvious *reason* the code can't show (e.g. a rule from outside the
  class). Never comments that explain how the code works, narrate a change ("now", "no longer", what was fixed) or
  refer to plans or other temporary docs: that goes in the commit message, the PR and the relevant doc.
- British English (`Behaviour`, `Armoured`, `labour`); custom words in `LowAge.sln.DotSettings`.

## Workflow

- Work on a **feature branch** (`feature/...`, `fix/...`, `chore/...`); never commit directly to `main`.
- When the work is done and verified: commit, push and **open the PR against `main` without asking**, then send the
  user the PR link (with the manual verification steps in the PR description). Never merge it yourself.
- **Once the PR is open, remove its worktree** (`git worktree remove <path>`; the branch stays): a branch checked out in
  a worktree can't be checked out anywhere else, and the user checks out the PR's commits to verify them. Retry later
  if build servers still hold its files; never delete a worktree's folder by hand. A later piece of work built on the
  PR branches from its pushed branch (`origin/<branch>`) in a new worktree.
- Work that needs several PRs follows an implementation plan (`/implementation-plan`).
- Commit messages: one line of semicolon-separated items in past tense, e.g.
  `Implemented Camou's Silent Assassin ability; Fixed issue with ...; Leader's X duration increased ...`.
- Editing `.tscn` by hand is allowed: load the `/godot-editing` skill first. Never invent uids: after adding `.cs` files
  or assets run `godot --headless --path . --import` to generate the `.uid` sidecars, and commit them.
- **Definition of done** for a feature:
  1. `dotnet build LowAge.csproj` has 0 errors; `data.json` and `visual.json` regenerated if `data/` changed
     (commit them with it).
  2. Relevant tests pass (`/verify`): pure .NET (runner scenarios and bot games included), the pathfinding test
     projects whenever `pathfinding/` changed (with new or updated tests there), Godot-hosted if touched; new pure
     logic gets tests. **Read the bot games' `report.md`**: new problems fail the run, and a new problem may be an old
     bug (replay it, then fix it or register it as a known issue). The Godot smoke test is clean.
  3. **What the game shows, you look at** (`/look-at-the-game`) before saying it works: anything the change draws or
     changes on screen.
  4. Diagrams and docs updated if a process changed.
  5. Tell the user **step-by-step manual verification** in-game (faction/unit, what to click, what to expect, incl.
     multiplayer/second client and save/load when relevant). The user tests in-game and can share logs and saves.
  6. **Scenario coverage check** (when opening the PR): for each manual verification step, find the runner scenario
     that covers it (`tests/core-tests/Runner`, testing.md "Scenario sections and names") or write one on the gameplay
     test blueprint (adding a generalized version of a concept it lacks). For a step the runner can't play yet, move
     the game logic behind it from the engine layer into the core in the same PR whenever possible, then write its
     scenario; if that is too big, say so in the PR and note the follow-up in the relevant doc. Only what is truly UI
     stays manual. List in the PR which scenarios cover which steps.
  7. **Bot upkeep:** a new ability type or player command (`LocalPlayer`) needs a case in `RandomBot.Use` /
     `RandomBot.Act` (and a `BotWeights` probability) and its contract in `CommandContracts`; a new kind of state that
     must stay consistent may need an invariant in `BotChecks`; a fixed known issue loses its `BotGames.KnownIssues`
     entry.
