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
  describes.
- **Icons**: `assets/icons/icon_ability_*.png` for abilities/behaviours; `Icon.Placeholder` in the visual data is
  acceptable.
- **UI colours**: behaviour alignment uses red (negative) / green (positive) modulation (TODO: take from palette).
