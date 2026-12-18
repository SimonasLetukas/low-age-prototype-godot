# Data pipeline (content definitions)

```
data/Domain/**        C# types (all in namespace `LowAgeData`; folders organise only): what a Unit/Ability/Effect/... *can* be
data/Domain/**/XxxId  ID value objects grouped in nested static classes per faction/unit (Shared, Revelators, Uee, Camou, ...)
data/Collections/*.cs Instances: every unit, structure, ability, effect, behaviour, research, resource, tile, mask, faction
data/generator/       Console project (LowAgeDataGenerator) serializing everything into data/data.json (camelCase,
                      StringEnumConverter, $type via KnownTypesBinder) and the visual data into data/visual.json.
                      LowAgeData itself is a class library: referencing an executable project broke Godot exports
                      (NETSDK1152), so the generator must stay separate.
data/data.json        COMMITTED artifact read at runtime by the ContentData autoload on client AND server
data/visual/          Project LowAgeVisualData: what content looks like (Domain/ types, Collections/ instances)
data/visual.json      COMMITTED artifact read at runtime by the VisualData autoload, on clients only
```

Regenerate after **any** change under `data/`:

```powershell
dotnet run --project data/generator/LowAgeDataGenerator.csproj
```

It writes `data/data.json` and `data/visual.json` (it locates the repository root by `LowAge.sln`). Output is
deterministic; an unchanged `data/` yields no diff. Always commit them together with the `data/` change.

## Conventions

- IDs: `public static AbilityId SilentAssassin => new AbilityId($"{nameof(Camou)}{nameof(SilentAssassin)}".ToKebabCase(), true);`
  → `ability-camou-silent-assassin`. Grouped as `AbilityId.Camou.SilentAssassin`, `EffectId.Camou.SilentAssassinOnHitDamage`,
  `BehaviourId.Camou.SilentAssassinBuff`. Effect/behaviour IDs are named after the ability that uses them + purpose.
- Display names: `nameof(AbilityId.Camou.SilentAssassin).CamelCaseToWords()`.
- Collections are grouped with `#region <Faction/Unit>`; keep new entries next to their unit.
- Use named constructor arguments; rely on defaults in `Domain` constructors instead of passing defaults explicitly.
- Descriptions are player-facing rules text — keep them accurate to the implemented behaviour (capitalized game terms:
  Melee Damage, Health, Shields, Distance, Initiative, Scraps, Celestium, ...).
- An actor's `abilities:` list references ability IDs; abilities whose *type* has no runtime implementation are
  skipped at runtime (hidden). Commented-out entries (e.g. `//AbilityId.Camou.Infiltration`) mark planned work.

## Visual data

What content looks like is defined in `data/visual/` (`LowAgeVisualData`), keyed by the content's ids. The game and the
generator reference it, the core doesn't. `visual.json` is not part of the content hash saves are compared by, so a new
sprite doesn't make older saves "another version".

**Does a field belong there?** Ask whether it would still make sense if the game were drawn in a completely different
way, e.g. in 3D. If not, it is visual data: sprites and their anchors, icons, how high a level of high ground is drawn.

- Every entity needs an `EntityVisual` (`data/visual/Collections/UnitVisualsCollection.cs`, …): its look and optionally
  its back side and its flattened look. Abilities with a button, behaviours, researches and resources need a visual with
  an icon; a behaviour providing high ground also a height per level, in the order of its areas.
- Images are `res://assets/...` paths. Content whose icon isn't drawn yet uses `Icon.Placeholder`.
- A **look** is a typed object (`Sprite`, `Icon`), so a new kind never reshapes existing data: a new `Look` type,
  registered in `LookTypesBinder`, and its engine code (`EntityNode.Show` for entities).
- `RealVisualsTests` checks all of this against the real content, and that `visual.json` was regenerated.

## Adding a new polymorphic type

When adding a new subclass (new effect/behaviour/ability/condition/filter/modification/shape type):

1. Create it in `data/Domain/...` deriving from the base, with XML doc comments on every property (they document the
   rules for both humans and Claude).
2. **Register it in `data/KnownTypesBinder.cs`** — otherwise (de)serialization of `$type` fails.
3. Add the runtime implementation and register it in the runtime `switch` (see gameplay-systems.md).

## Schema changes

`data/` types are shared by the game (`LowAge.csproj` references `LowAgeData`). Renaming/removing properties changes
the JSON; runtime blueprint and game events that embed data types (e.g. `AbilityId`) must stay compatible, and old
save files may break (acceptable in the prototype, but mention it to the user).
