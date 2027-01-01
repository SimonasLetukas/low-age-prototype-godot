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
- Nothing a player can read is blank (`ContentChecks.BlankDescriptions`: entities in a menu, doodads, abilities with a
  button, behaviours, which the log names, researches, resources). Without the numbers its panel gives, a unit's says
  what it is, then what it does and is good against, last what research adds ("A long range shooter. Marksmen excel at
  ..."); a structure's is one sentence starting with its name ("Factory trains ...").
- Descriptions are player-facing rules text, and **the source of truth** (decided): a definition that does something
  else is the one that is wrong. Game terms are capitalized (Melee Damage, Health, Shields, Distance, Initiative,
  Scraps, Celestium, ...), armour and damage named as their types are, Melee and Ranged, never "Range"; attributes
  (light, armoured, giant) and "machine" in running text are written small (decided).
- An actor's `abilities:` list references ability IDs; abilities whose *type* has no runtime implementation are
  skipped at runtime (hidden). Commented-out entries mark planned work.

## Visual data

What content looks like is defined in `data/visual/` (`LowAgeVisualData`), keyed by the content's ids. The game and the
generator reference it, the core doesn't. `visual.json` is not part of the content hash saves are compared by, so a new
sprite doesn't make older saves "another version".

**Does a field belong there?** Ask whether it would still make sense if the game were drawn in a completely different
way, e.g. in 3D. If not, it is visual data: sprites and their anchors, icons, how high a level of high ground is drawn.

- Every entity needs an `EntityVisual` (`data/visual/Collections/UnitVisualsCollection.cs`, …): its look and optionally
  its back side and its flattened look. Abilities with a button, behaviours, researches and resources need a visual with
  an icon; a behaviour providing high ground also a height per level, in the order of its areas.
- Images are `res://assets/...` paths. Content whose icon isn't drawn yet uses `Icon.Placeholder`; `RealVisualsTests`
  checks that no ability, behaviour, research or entity is on a placeholder, as both factions are drawn (the icon
  style: visual-identity.md).
- **Tiles** are drawn from a `TileLook`: an image of 16×8 tiles in a layout (below). `TileVisualsCollection` has the
  terrain by `TileId`, in drawing order (later ones on top; a new terrain gets its own layer by itself), and
  `MapVisualsCollection` everything else on the map by `LookId` (fog, foundations, overlays). On high ground an overlay
  shows the look's tile without neighbours.
- **Masks** (Power) have a `TileLook` each, a white image masks can share, and a `Tint` multiplied into it
  (`MaskVisualsCollection`, by `MaskId`; Power's is an electric cyan). They are drawn while the player places or has
  selected something that provides or needs the mask (by its behaviours' conditions; for what isn't complete yet, also
  of the behaviours it would be born with, `Actor.PreviewBirth`): everything their side has of it, faint, and strong
  what the entity would add. Of an enemy's entity, only what it provides itself. Nothing names the mask or its
  providers in the visual data: the core's `Masks.AreasFor` tells what is where.
- A **look** is a typed object (`Sprite`, `Icon`, `TileLook`, `Patch`, `Likeness`), so a new kind never reshapes
  existing data: a new `Look` type, registered in `LookTypesBinder`, and its engine code (`EntityNode.Show` for
  entities).
- A **sprite** is an image standing on the entity's tile, anchored by a pixel. It may be animated: several frames side
  by side in one image (`Frames`), looping at `FrameSeconds` whatever the animation speed (each entity starts at its own
  point of the loop; the loop stops while a save loads). It may be see-through (`Opacity`).
- A **doodad lying on the ground** (it doesn't occupy space; patch or sprite) is drawn on the terrain, below everything the
  map lays over it: fog, available, path and target tiles, previews (goo, flames, the radar's sweep). With
  `AboveMapOverlays` it is drawn above all of them and in front of every entity (the radar's red dots, located in the fog;
  the danger zone, so whoever stands there sees it coming). One that occupies space is sorted with the units.
- A **likeness** draws a doodad as whoever created it was shown at that moment, see-through if wanted (the Omen's
  rendition), so its data names no unit; its image is only what stands for it in a list or button. Only for a doodad's
  own look (`RealVisualsTests`).
- An entity's visual can ask for an **arrow** to it from the actor that created it (`ArrowFromCreator`, the danger
  zone's), only while either is selected (decided) and both are shown.
- A **patch** draws an entity as a tile look on the tiles it covers (or those a search of its looks on, `Patch.Search`),
  connected within itself, drawn again when the entity resizes (`EntityPatch`, a layer of its own, so two patches
  overlap). A doodad whose look isn't drawn yet uses `Patch.Placeholder`.
- A behaviour's visual can have a **mark**: what its entity shows while the behaviour lasts, a tint (an HTML colour and
  a strength; the entity shader multiplies it in) and/or an overlay sprite above or below the entity's sprite. Of
  several marks on one entity the latest shows.
- A behaviour's visual can switch its entity's **look** while it lasts (`EntityLook`, `EntityBackSide`), or by the
  behaviour's count, each look from a count up (`EntityLooksByCount`, as the Mortar's sprite by its shells), or while a
  closing path's lock is open (`EntityLookWhileOpen`, the Gate's; one look for both its sides); the latest of several
  shows. A tether's visual can give a **clinging place** (`Clinging`): a pixel of the one that came placed on
  an offset from the top centre of what its host's sprite shows, so it fits a host of any size; only for a tether
  holding the two on the same tiles (`RealVisualsTests`).
- The visual of a behaviour tying its entity to another (a tether: its source; one kept apart by owner: its owner) can
  have a **link** (`Link`, drawn by `LinkLine`): a line from a pixel of its entity's sprite (its centre when not given)
  to a pixel of the other's, each mirrored with its sprite, in front of whichever of the two is further back (of every
  entity with `OnTop`), following both while they move; dotted with a `Gap`, and shown to who sees either end with
  `ShownWithEither`. While neither moves, each end can turn towards or away from the other (`LinkFacing`).
- A patch names a **transition** for when it appears, resizes and disappears (at once when not given): a kind (`Fade`,
  `Scale`, `RadialReveal`), a length in animation steps (one step: a unit moving one tile at the animation speed
  setting) and an easing. A sprite names one for when it appears and disappears, a `Fade` (to and from its opacity).
  Transitions never hold the game, finish at once when the next change comes, don't play while a save loads, and a
  disappearing patch or sprite plays on after its entity is gone.
- `RealVisualsTests` checks all of this against the real content, and that `visual.json` was regenerated.
- **Not built yet** (each a kind or field when content needs it): `Scale` and `RadialReveal` for sprites, combining
  several marks on one entity, a patch layer below the fog, more preview layers (a line from the caster to the target,
  a look for a refused tile), sprite-sheet animations per state, looks shown by Godot scenes (architecture.md, "Client
  composition"), visuals of effects (projectiles, impacts) and sounds.

### Previews

What an ability will do is shown by its visual's `Preview`, like the ability previews of StarCraft 2: chosen in data
rather than derived from the rules, so what is shown stays under control. A preview is a list of areas, each a layer
drawn in the one `LookId.Preview` look. The first layer is the strongest; each next one keeps half the opacity of the one before
(`ElevatableTiles.PreviewOpacityPerLayer`) and is drawn below it, so a preview can have any number of layers.

- **Where:** at the hovered tile while its player aims the ability, then at its target until it executes or is
  cancelled (`Target.AwaitsExecution`: an executed focus stays queued until the action phase ends), and while its owner
  is selected as long as the target is queued (like the arrows to its targets, `MapArrows`); only for that player.
  `MapPreviews` (engine) draws them; the ones at targets are checked every frame, since aiming and cancelling are no
  game events. A behaviour's visual may have a preview too, shown on its entity while the entity is selected (by
  any player), its first layer's top-most tile on the entity's primary tile (the goo's wait shows where it will
  spread). An ability without an aim (a passive, an instant, a toggle) shows its preview around its owner, turned with
  it, while the ability is open in the entity panel: every passive searching around its owner has one
  (`RealVisualsTests`). Power needs none: its mask is drawn while its provider is selected.
- **How it sits on its tile** (`PreviewAnchoring`): like every selection bigger than one tile, with the first layer's
  top-most tile on it; the other layers keep their place to the first. So the first layer is usually what the ability
  lands on (the goo's tile), and the rest is around it (where it will spread). A first layer that is a search laid from
  whoever aims it (`Search.IsLaidFromInitiator`, e.g. Unleash the Rage's side) is drawn where it looks instead.
  The damage an aimed ability would do is no visual data: the client shows it over each actor (gameplay-systems.md).
- **Areas**, each kind its type (`PreviewArea`, registered in `LookTypesBinder`), computed by the core's `Game.Areas`
  with the rules' own code: `ShapeArea` (a shape of the rules data's kinds, drawn freely), `EntityArea` (what an entity
  covers placed there as `CreateEntity` would place it: a doodad around it, a unit from it as its primary tile;
  optionally with the size changes of a named buff, e.g. a doodad's growth), `SearchArea` (where a
  search effect looks there, or with `OnlyFound` the tiles of whom it would find).
- **Name the rules object, never copy its numbers:** another radius or growth size in `data/` changes the preview with
  it. What is shown stays a choice: a new stage of growth shows once a layer names it.

### Tile images

A tile looks different depending on which neighbours it connects to; the layout says which picture of the image is for
which neighbours. The layouts are data too (`TileLayoutsCollection`), so another arrangement needs no code.

- **`Edges`**, the standard layout: a block of 4×4 tiles, each connecting to the sides it names (TL, TR, BL, BR:
  top-left, top-right, bottom-left, bottom-right), and the centre tiles (all four sides) in the row below.

  ```
  BL BR      TL BL BR   TL BL      BL
  TR BL BR   (none)     TL TR BL   TR BL
  TR BR      TL TR BR   TL TR      TR
  BR         TL BR      TL         (free cell)
  centre…
  ```
- **`Fill`:** only centre tiles, for what has no edges (grass, celestium). **`Single`:** a tile that stands alone
  whatever is next to it (path, targets). **`Walkway`:** the four tiles of a walkable foundation, connecting by corners.
- **Variants:** more blocks side by side, and as many centre tiles as wanted (`Centres`; they wrap at the image's
  width). The game chooses among equal tiles at random, by `Weights` for the centre tiles (1 each when not given).
- The first centre tile is the plain one: shown everywhere when "connect terrain" is off in the settings.

The engine builds one tile set for the map from all of them (`MapTileSet`, a Godot terrain per look); an image that
doesn't fit its layout is refused with the size it needs.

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
