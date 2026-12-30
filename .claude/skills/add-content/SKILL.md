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
  2. Data + new flag/condition/event/filter handling in the core `ValidationHandler` / `TriggerHandler` / `FilterEvaluator` (`core/Logic`) or
     in an existing effect.
  3. New runtime type (effect/behaviour/ability type listed as "not implemented" in gameplay-systems.md).
- Whatever the code needs must work for any content of that type, not only for the one being added (CLAUDE.md, rule 6,
  "No hard-coded solutions").
- Look at the most similar already-implemented content and mirror it (e.g. `git log --oneline` → `git show --stat` of
  the commit that implemented a similar ability).

## 1. Data (`data/`)

1. IDs: add to `AbilityId` / `EffectId` / `BehaviourId` / ... under the unit's nested class, following the
   `$"{nameof(Unit)}{nameof(Name)}".ToKebabCase(), true` pattern.
2. Instances in `data/Collections/*.cs` inside the unit's `#region`; descriptions accurate and capitalized game terms.
3. New domain type? → `data/Domain/...` with XML docs on every property + register in `data/KnownTypesBinder.cs`.
4. Reference the ability from the actor's `abilities:` list. A new unit or structure also joins its
   faction's "Everything" starting setup (`Factions.cs`), so the bots play it.
5. Visuals by id in `data/visual/Collections/*.cs` (sprites, icons; `Icon.Placeholder` while there is no icon); see
   data-pipeline.md, "Visual data", for what belongs there.
6. `dotnet run --project data/generator/LowAgeDataGenerator.csproj` → `data/data.json` and `data/visual.json` updated;
   review the JSON diff is what you expect.

## 2. Runtime (core rules, then views in `app/shared/game`)

- New effect type: core `Xxx : Effect` (`core/Effects`, named after its blueprint) + case in
  `EffectChain.CreateEffect`; operations on entities go through `IEffectHost` (core `EffectHost`).
- New behaviour type: core `Xxx : Behaviour` (rules; override `Start`/`End`) + case in `Behaviour.Create` (game work
  when it starts in core `StartInGame`). Its view is the generic `BehaviourNode`; only for view work of its own (an
  animation on the entity, a changing description) a `XxxNode : BehaviourNode` with `.tscn` + `InstantiateAsChild`
  factory + case in `Behaviours.OnBehaviourAttached`, its work in `OnStarted()` (architecture.md, "View nodes").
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
- Follow CLAUDE.md's conventions (comment rules included); rule logic configured by the new blueprint type goes
  into a core class implementing `IClassFromBlueprint<TBlueprint>`, its view node implements
  `INodeFromBlueprint<TBlueprint>`.
- Consider: actor destroyed mid-execution, ability disabled (silence), requeue across phases, cancel/refund paths,
  save/load replay, both players' clients executing the same thing.

## 3. UI (`app/client/game/interface/...`) — only if needed

Ability buttons, info display (`InfoDisplay`, `AbilitySubtitle`), behaviour boxes, selection panel, tile overlays.

## 4. Docs and diagrams

- What a new type doesn't do for some data, or data that must agree with other data: a check in `ContentChecks`
  (gameplay-systems.md, "Logic"), so content can't use it silently.
- Update the implementation-status tables in `docs/claude/gameplay-systems.md` when a type becomes implemented.
- If an ability lifecycle step changed, update `docs/abilities.excalidraw` (text elements) accordingly.

## 5. Verify and hand over

Run `/verify`, then finish by CLAUDE.md's definition of done:
- the **manual verification script** for the user: faction and units to pick (lobby / DebugQuickStart), how to get
  the unit (build, produce, research steps and resources), exact clicks, expected visuals, numbers and log lines, edge
  cases (dies mid-ability, silenced, end turn, save and reload, a second client sees the same result);
- the **scenario coverage check**: each coverable step becomes a runner scenario, with the new concept added to the
  gameplay test blueprint (generalized, not the real numbers) and played on every peer ("the other client sees the
  same result" is the session's consistency check); logic a step needs that still sits in nodes moves to the core
  first;
- **bot upkeep**: new content of an existing type needs nothing (the bot games play the real `data.json`); a new
  ability type or player command does. In the bot games' `report.md`, a new ability that crashes, desyncs or breaks a
  check shows up, and "Checks run" shows whether the bots exercised it;
- commit (`Implemented X's Y ability; ...`) on a feature branch, push and open the PR, then remove its worktree
  (CLAUDE.md, Workflow).
