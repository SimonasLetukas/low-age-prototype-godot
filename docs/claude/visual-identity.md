# Visual identity (prototype — crude rules)

Visual fidelity is deliberately **out of scope**; only touch visuals when the user asks. If the game later moves to 3D,
these rules are replaced from scratch.

- **Style**: gritty post-apocalyptic sci-fi, high readability, strong faction silhouettes. Revelators: ragged,
  mutated, scavenged metal/cloth, organic. UEE/Directorate: cleaner, technological, industrial.
- **Projection**: isometric 2D pixel sprites on a square-tile grid; pixel snapping on, nearest-neighbour filtering
  (`project.godot`), default clear colour `#262828`.
- **Palette**: indexed colours from `assets/low-age-*-saturat*-palette.gpl` (GIMP palettes at 40/70/100/130% saturation).
  Sprites are reduced to the palette ("indexed").
- **Naming**: `<name> indexed <W>x<H>.png` where `W`x`H` is the tile footprint (e.g. `camou indexed 1x1.png`,
  `ballista indexed 2x2.png`). Structures may have `front`/`back` variants (back side shown when rotated). Entities
  anchor each of their sprites in the visual data (data-pipeline.md, "Visual data").
- **Pipeline** (from `C:\Repos\LowAgeVisualsIso\concept art`): high-res concept art (`units/`, `buildings/`, `doodads/`,
  `ui/`, per faction `rev`/`revs`, `uee`) → downscaled (`small-hard` / `small-soft`) → palette-indexed
  (`processed indexed/`) → copied into `assets/sprites/{units,structures,doodads,tiles,interface,resources}/<faction>/`.
  A 1x1 unit is roughly 10–20 px wide.
- **Tiles**: 16×8 px each, one image per look in `assets/sprites/tiles/`, arranged as data-pipeline.md "Tile images"
  describes (the user's tile pattern is the standard `Edges` layout). Drawn tiles the game doesn't use are kept out of
  it, in the concept art folder (`unused map tiles.png`).
- **Icons**: `assets/icons/icon_*.png`, 32×32 white silhouettes, details cut out as see-through (the game tints a
  behaviour's by its alignment); a resource's icon is its sprite as a silhouette (`icon_resource_*`), two of them for an
  income of two, an exchange its input, an arrow and its output. `Icon.Placeholder` (a question mark in a dashed frame,
  so it differs from a deliberate Build icon) stands in for content not drawn yet; both factions are drawn, so
  `RealVisualsTests` fails on any left. What belongs together shares one icon: an ability, its behaviours and the
  research unlocking it, every Power Grid, every Machine. An icon is cut from the concept art's icon sheets
  (`icons 1.png` to `icons 8.png`: 10×10 cells of 50 px, each less its 3 px border scaled to 30 px (Lanczos) in the
  32×32 frame, the pixels of at least half brightness white, the rest see-through), or drawn in that frame when no sheet
  has it, always as candidates shown to the user to pick before it is committed (decided). Compare them with the panel's
  stat icons first: a sheet's shield is the Shields stat's icon, a shield struck by arrows the Ranged Armour's. A
  behaviour counting something draws its number over its icon, which then needs a calm middle (the Machine's).
- **UI colours**: behaviour alignment uses red (negative) / green (positive) modulation (TODO: take from palette).

## From an image to what the game draws

Every image the game draws is named in the visual data (data-pipeline.md, "Visual data"); code knows each *kind* of
look, never a particular image. To add or change one:

1. Make the image (pipeline above) and put it under `assets/`; for tiles, in the layout its look names.
2. Name it in `data/visual/Collections/`: an entity's `Sprite` (with its anchor), an `Icon`, a `TileLook` (terrain by
   `TileId`, other map looks by `LookId`), a `Patch` (an entity drawn on its tiles, with its transitions), a behaviour's
   `Mark` (tint and/or overlay sprite), or an ability's `Preview` (areas only: they share the preview look).
3. Regenerate (`dotnet run --project data/generator/LowAgeDataGenerator.csproj`), run Godot's import
   (`godot --headless --path . --import`) for the `.import` sidecars, and let `RealVisualsTests` check it.

Placeholders stand in until an image is drawn: `Icon.Placeholder`, `Patch.Placeholder` (every doodad without a look of
its own), the preview look. Simple tile placeholders are recoloured copies of an existing image in the same layout
(e.g. `available.png`), in palette colours. A tile look that covers whole tiles (a patch) can take its tiles' shapes
from `foundation.png` (rimmed only on open sides): make the open sides ragged (like the mountains) only in their
quarters of the diamond, shade by the distance to the rim, and keep details off tile borders, so neighbouring tiles
join without seams; more blocks side by side give variants (the goo's tiles are made that way).
