---
name: add-content
description: End-to-end checklist for adding or changing game content in The Low Age — a unit, structure, ability, effect, behaviour, research, condition/flag — from data definitions through runtime implementation, UI, tests and manual verification steps. Use whenever the user asks to implement a unit's ability or any new gameplay content.
---

# Add game content

Read `docs/claude/gameplay-systems.md` and `docs/claude/data-pipeline.md` first if not already in context.

## 0. Understand the request

- Find the unit/structure in `data/Collections/Units.cs` / `Structures.cs` and the ability's existing data (it may
  already be defined, possibly commented out, e.g. `//AbilityId.Camou.Infiltration`). Check for an existing branch
  (`git branch -a`).
- The ability's player-facing `description` is the spec. If it is ambiguous (ranges, rounding, stacking, timing,
  interaction with other abilities, what happens on save/load or when the actor dies), **ask the user** before coding.
- Classify the work (decides scope):
  1. Data-only: all needed types/flags already implemented at runtime.
  2. Data + new flag/condition/event/filter handling in the core `ValidationHandler` / `TriggerHandler` / `FilterEvaluator` (`core/Logic`) /
     search/effect nodes.
  3. New runtime type (effect/behaviour/ability type listed as "not implemented" in gameplay-systems.md).
- Look at the most similar already-implemented content and mirror it (e.g. `git log --oneline` → `git show --stat` of
  the commit that implemented a similar ability).

## 1. Data (`data/`)

1. IDs: add to `AbilityId` / `EffectId` / `BehaviourId` / ... under the unit's nested class, following the
   `$"{nameof(Unit)}{nameof(Name)}".ToKebabCase(), true` pattern.
2. Instances in `data/Collections/*.cs` inside the unit's `#region`; descriptions accurate and capitalized game terms.
3. New domain type? → `data/Domain/...` with XML docs on every property + register in `data/KnownTypesBinder.cs`.
4. Reference the ability from the actor's `abilities:` list.
5. `dotnet run --project data/generator/LowAgeDataGenerator.csproj` → `data/data.json` updated; review the JSON diff is what you expect.

## 2. Runtime (`app/shared/game/...`)

- New effect type: core `Xxx : Effect` (`core/Effects`, named after its blueprint) + case in
  `EffectChain.CreateEffect`; operations on entities go through `IEffectHost` (core `EffectHost`).
- New behaviour type: core `Xxx : Behaviour` (rules; override `Start`/`End`) + case in `Behaviour.Create`, then the view
  `XxxNode : BehaviourNode` with `.tscn` + `InstantiateAsChild` factory + case in `Behaviours.OnBehaviourAttached`
  (game work when it starts in core `StartInGame`; view work in `OnStarted()`).
- New ability type: core `Xxx : ActiveAbility<XxxRequest, XxxFocus>` (rules: validation via `AbilityValidator`,
  cancel, focus, payment, execution) with a core `XxxRequest` and `XxxFocus` (`core/Abilities`, plain serializable
  data; renaming a focus later needs an entry in `GameEventSerializer.LegacyNames`); the type in `Ability.Create` and
  `Actor.PopulateAbilities`; a `LocalPlayer` command using it (the UI calls that); the view
  `XxxNode : ActiveAbilityNode<XxxRequest, XxxFocus>` with `.tscn` and a case in `Abilities.OnAbilityAdded`.
- Content that changes where units can move, pass or stand (a new kind of high ground, ascendable, gate, walkable
  area, a unit size, terrain, anything about occupation): start in the pathfinding (`pathfinding/multipurpose`,
  CLAUDE.md rule 8, architecture.md "Movement and occupation"), with tests in its own test project; then the core
  (`GameMap`, `TileGrid`, `Movement`).
- Rules that change shared state must flow through game events (use `/add-game-event` if a new event is needed) and
  be deterministic (`SharedRandom` only).
- Follow CLAUDE.md conventions (including its comment rules: summaries yes; no comments narrating how code works
  or how it changed): C# events (no signals), unsubscribe in `_ExitTree`, `Log.*` with debug guards,
  `ValidationResult` for failures, prefer plain C# classes for new logic. Rule logic configured by the new blueprint
  type goes into a core class implementing `IClassFromBlueprint<TBlueprint>`; the node implements
  `INodeFromBlueprint<TBlueprint>` and adapts it.
- Consider: actor destroyed mid-execution, ability disabled (silence), requeue across phases, cancel/refund paths,
  save/load replay, both players' clients executing the same thing.

## 3. UI (`app/client/game/interface/...`) — only if needed

Ability buttons, info display (`InfoDisplay`, `AbilitySubtitle`), behaviour boxes, selection panel, tile overlays.

## 4. Docs and diagrams

- Update the implementation-status tables in `docs/claude/gameplay-systems.md` when a type becomes implemented.
- If an ability lifecycle step changed, update `docs/abilities.excalidraw` (text elements) accordingly.

## 5. Verify and hand over

Run `/verify`. Then give the user a **manual verification script**: faction & units to pick (lobby / DebugQuickStart),
how to get the unit (build/produce/research steps & resources), exact clicks, expected visuals/numbers/log lines,
edge cases to try (dies mid-ability, silenced, end turn, save & reload, second client sees the same result).
Propose a commit message in the repo's style (`Implemented X's Y ability; ...`) on a feature branch.

Before opening the PR, run the **scenario coverage check** (CLAUDE.md "Definition of done", step 5): find the runner
scenario covering each manual step, and note whether its rule could move further into the core. **Turn the coverable
steps into runner scenarios** (`tests/core-tests/Runner`, see testing.md "Scenario sections and names"): add the new
concept to the gameplay test blueprint (`GameplayTestBlueprint`: a generalized version of the content, not a copy of
its numbers) and play the step on every peer — e.g. "the other client sees the same result" is the session's
consistency check. **For steps the runner cannot play yet, migrate first:** find the game logic behind the step that
still lives in Godot nodes (rules, not drawing or input) and move it to the core whenever possible (behaviour-preserving:
scenarios and bot games passing), then write the scenario. If the migration is too big for this PR, say so in the PR
as a follow-up. Only true UI (what the player sees or clicks) stays a manual step.

**Bot upkeep** (CLAUDE.md, definition of done, step 6): new content of an existing type needs nothing (the bot games
play the real `data.json`), but a new ability type or player command needs a case in `RandomBot.Use` /
`RandomBot.Act` (`ai/LowAgeAI`, and a `BotWeights` probability) and its contract in `CommandContracts`, and new state
that must stay consistent may need a `BotChecks` invariant. After `/verify`, read the bot games' `report.md`: a new
ability that crashes, desyncs, breaks an invariant or a command contract in real games shows up there (and its
"Checks run" section shows whether the bots exercised it).
