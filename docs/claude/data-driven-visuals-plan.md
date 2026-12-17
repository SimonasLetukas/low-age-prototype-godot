# Plan: Data-driven visuals (a visual data set, tile looks built at runtime, transitions, marks)

Status: **decisions taken with the user (2026-12-17); the open questions don't block step 1.** Steps are one PR each;
the last step deletes this plan (`/implementation-plan`). The Wondrous Goo plan (`docs/claude/wondrous-goo-plan.md`)
is its first consumer: its step 5 (the goo's look) waits for steps 3–5 here.

## Goal

What the game draws becomes data: sprites and icons, tile looks (terrain, fog, foundations, map overlays, and patches
drawn on the tiles an entity covers), transitions (appearing, growing, disappearing) and marks a behaviour puts on its
entity, in a visual data set apart from the rules and keyed by content ids. Each kind of look is code once (.NET and
Godot); content using an existing kind is data and images only, the way new rules content of an existing type is data
only today (CLAUDE.md, rule 6). A new kind still needs code, as a new effect type does.

Done when every sprite, icon and map tile the game draws comes from the visual data set, the engine builds the map's
tile set from images in standard layouts with no hard-coded tile indices left, and patches, transitions, marks and
outlines exist, so the Wondrous Goo can be drawn by data alone.

## Where things stand

- **Static sprites in the rules data are the only visual data:** `IDisplayable.Sprite`/`CenterOffset` (entities, and
  the icons of abilities, behaviours, researches and resources), `IRotatable.BackSideSprite`/`BackSideCenterOffset`
  and `Structure.FlattenedSprite`/`FlattenedCenterOffset`. They are in `data.json`, so `Blueprint.ComputeHash` (what
  a save's content is compared by) changes when a sprite does. The core reads none of them; about 14 engine files do
  (entity nodes and renderer, ability and behaviour nodes, panels, the entity overlay, tiles).
- **`HighGroundArea.SpriteOffset` is visual and a rule:** how far up entities on it are drawn, and its Y orders the
  levels in the core (`HighGroundProvider`, "first the highest").
- **The map is one hand-made atlas and tile set:** `assets/sprites/tiles/tiles.png` (16×8 isometric tiles) and
  `app/client/game/map/tiles/Tiles.tres`. Terrain set 0 ("match sides") holds grass, celestium, marsh, mountains,
  scraps, the fog, the foundation and the overlays (available tiles, path, normal and melee targets with their hovering
  versions); terrain set 1 ("match corners") holds the walkable foundation. The edge rules are set by hand, tile by
  tile:
  - every edge-blending terrain (marsh, mountains, scraps, fog, foundation, available tiles) uses all 16 side
    combinations, the first three with variants (72, 68 and 64 tiles; probabilities 0.1/0.3/0.6 on 20 tiles);
  - grass (24 variants) and celestium (8) are fills; each overlay is a single tile;
  - the engine names them by hard-coded indices and atlas positions (`Tiles.cs`: terrains 2, 3, 4, 5, 10 and 13;
    `StructureFoundation`: 6 and set 1's 1; the elevatable overlays likewise).
- **No animations on the map** apart from a unit's movement tween, and no shader files (the entities' outline and tint
  shader is set up in a scene). `StructureFoundation` (a terrain-connected `TileMapLayer` per structure) is the
  closest thing to a patch.
- `data.json` is read by the `ContentData` autoload (`res://data/data.json`) on clients and the server.

## Decisions (the user, 2026-12-17)

1. **A separate plan** from the Wondrous Goo's; the goo's look waits for this plan's patches, transitions, marks and
   outlines (steps 3–5) and is data on them.
2. **First version:** the goo's needs (patches from tileable images, transitions, marks, outlines), the existing
   sprites and icons moved into the visual data set, and the terrain (with the fog and foundations) off hard-coded
   tiles. Sprite-sheet animations come later.
3. **Its own project:** the visual data is a pure .NET project (`visuals/`, `LowAgeVisuals`) depending on
   `LowAgeData`, whose objects and ids its looks attach to, generated to its own `visuals.json`, outside the content
   hash saves are compared by. The game and the generator reference it; the core doesn't, so rules can't read
   visuals (the build enforces architecture.md's dependency rule).
4. **Tileable looks are images in standard layouts**, built into tile sets at runtime; today's atlas is converted
   once, so the map looks the same.
5. **Transitions are a set of kinds with parameters.**
6. **Foundations first:** the visual data set with the existing sprites, then terrain from data, then the goo's needs.

## Design

### 1. The visual data set

- `visuals/LowAgeVisuals.csproj` (namespace `LowAgeVisuals`): `Domain/` types and `Collections/` instances, like
  `LowAgeData`, referencing it for ids. The data generator also writes `visuals/visuals.json` (one command regenerates
  both, deterministically). The game references the project (and removes `visuals/**` from its own compile, like the
  other projects); a `VisualData` autoload reads `res://visuals/visuals.json` on clients. The server draws nothing and
  doesn't read it; exports ship it the way they ship `data.json`.
- Looks are keyed by content ids (`EntityId`, `AbilityId`, `BehaviourId`, `ResearchId`, `ResourceId`, `TileId`) or,
  for map looks that no content defines (the fog, the foundations, the overlays), by a `LookId` of the visual set.
- Kinds of looks, each its engine code once:
  - **Sprite:** an image and its anchor (centre offset). An entity has a front sprite and optionally a back-side and
    a flattened sprite (today's fields); abilities, behaviours, researches and resources have icons.
  - **Tile look:** an image in a standard layout (design 2), the weights of its variants, and the layer it draws on:
    terrain (below the fog), surface (above the fog, below the overlays) or overlay.
  - **Patch:** an entity drawn as a tile look on the tiles it covers (design 3).
  - **Transition:** how a look appears, resizes and disappears (design 4).
  - **Mark:** what a behaviour shows on its entity while it lasts (design 5).
- Every rules object with a sprite today gets its look here, and the rules data loses `Sprite`, `CenterOffset` and the
  back-side and flattened fields (`IDisplayable` keeps the display name and description: rules text).
  `HighGroundArea.SpriteOffset` stays in the rules data for now (open question 2).
- Tests (pure .NET, in `tests/core-tests`, which then references the visual set): every entity has a look; every
  ability, behaviour, research and resource that shows an icon has one; every image exists; every tile look's image
  size fits its layout (read from the PNG header); every look's id exists in the content.

### 2. Tile looks built at runtime

- Standard layouts, in the map's 16×8 tiles:
  - `Sides16`: 4×4 tiles, each tile's index giving its matching sides as bits (top-left 1, top-right 2,
    bottom-right 4, bottom-left 8), for the "match sides" mode the map uses; further 4×4 blocks below are variants (an
    empty cell: no variant for that combination);
  - `Corners16`: the same for "match corners" (the walkable foundation);
  - `Fill`: a row of variants of one tile (grass, celestium, the overlays).
  Variant weights are data (the conversion keeps today's probabilities). The layout math (index to sides or corners)
  lives in the visual set, unit tested.
- The engine builds one tile set for the map at startup from every tile look (an atlas source per image, a terrain
  per look, peering bits from its layout), and the map's layers use it. `Tiles.cs`, `StructureFoundation` and the
  elevatable overlays ask for a look by id, never for an index.
- A one-time conversion reads `Tiles.tres` and `tiles.png` and writes each terrain, the fog, the foundations and the
  overlays as an image in its standard layout, with its data entry. It runs in step 2's PR and isn't kept;
  `Tiles.tres` and `tiles.png` are deleted. The overlays move too, so no hand-made tile set remains.

### 3. Patches (entities drawn on tiles)

- An entity whose look is a patch is drawn as its tile look on the tiles it covers, on a layer of its own (two
  patches overlap like two puddles), in the look's layer (the goo: surface, above the fog), terrain-connected within
  itself and clipped to the map. It follows the entity's reveal (like a unit: the goo plan's decision 6) and redraws
  when the entity resizes (through its resize transition, design 4).
- A doodad without a look of its own uses the visual set's default patch, a placeholder in data (replacing the goo
  plan's generic tint).

### 4. Transitions

- Kinds: `None`, `Fade`, `Scale` and `RadialReveal` (a patch revealed or hidden from its centre outward, through one
  generic shader); parameters: a duration in animation steps (scaled by the game's animation speed setting) and an
  easing. A look names its `Appear`, `Resize` and `Disappear` transitions; `None` by default, so today's looks stay
  as they are.
- Every transition: never holds the event queue (the core already has the final state when it starts); finishes at
  once when a newer change comes (fast replays); doesn't run while a save loads; and a disappearing look plays on a
  detached copy, since the entity's node goes with the entity.

### 5. Marks and outlines

- **Mark** (keyed by `BehaviourId`): while the behaviour lasts, its entity shows a tint (colour and strength, through
  the entity shader's tint, composed with the placement tint) and/or an overlay sprite above or below the entity's
  sprite, at an anchor. The behaviour's view node plays it.
- **Outline:** a tile look drawn on an area in the overlay layer. The engine asks the core for the area (e.g. where a
  doodad will grow to; a target preview's area) and draws the look the data names (e.g. the goo's look names its
  upcoming-area outline).

## Steps (one PR each)

1. **The visual data set, with the existing sprites and icons.** Design 1: the project, the generator writing
   `visuals/visuals.json`, the `VisualData` autoload, the engine reading every sprite, offset and icon by id, the rules
   data without them (`data.json` changes shape: saves made before are shown as other content in the lobby, once),
   the tests. Docs: CLAUDE.md (repository layout; the generator writes both files), data-pipeline.md (the visual set),
   architecture.md (the dependency rule: game → visuals → data, the core never reads visuals). The Godot smoke test
   stays clean. *Verify in game:* every unit and structure (both rotations, the flattened view) and every icon (ability
   buttons, behaviour boxes, research, resources, selection, entity overlay) looks as before.
2. **Terrain from data.** Design 2: the layouts and their math (unit tests), the runtime tile set, the conversion (run
   once), `Tiles.cs`, `StructureFoundation` and the elevatable overlays by look id, `Tiles.tres` and `tiles.png`
   deleted. Tests: tile looks' image sizes fit their layouts; a Godot-hosted test builds the tile set and finds every
   look with all its combinations. The Godot smoke test stays clean. *Verify in game:* a map with every terrain (grass,
   celestium, marsh, mountains, scraps) shows its edges and variety as before; the fog's edges; foundations in the
   flattened view (walkable ones too); the movement, path and attack overlays (normal and melee, hovering), also on
   high ground.
3. **Patches.** Design 3: the patch kind, a layer per entity, reveal, redrawing on resize, the default patch for
   doodads. Needs the goo plan's step 2 (doodads in the core). *Verify in game* (once the goo plan's step 4 put the
   goo in play): the goo drawn as the default patch, growing to 3×3, seen through the fog like a unit, two goos
   overlapping.
4. **Transitions.** Design 4: the kinds, the radial reveal shader, the rules for every transition, applied to sprites
   and patches. The Godot smoke test stays clean, also through live delivery. *Verify in game:* a patch given
   transitions (the goo's placeholder) appearing, growing and draining at each animation speed setting; a loaded save
   shows the final states without animating.
5. **Marks and outlines.** Design 5. Needs the goo plan's step 4 (the area a doodad will grow to). *Verify in game:*
   a behaviour's mark on its unit while it lasts and gone after (the goo's contamination once its look is data, or
   any behaviour given a mark for the review), and an outline (the 3×3 a fresh goo will spread to).
6. **Clean-up** (always last, `/implementation-plan`): move what lasts into the permanent docs (visual-identity.md:
   the pipeline from concept art to images in standard layouts and looks in the visual set, how to add a look;
   data-pipeline.md; architecture.md; testing.md; CLAUDE.md), delete this plan and its references, trim the context
   files.

Steps go in this order (decision 6). Step 3 also needs the goo plan's step 2, and step 5 its step 4; the goo plan's
step 5 needs steps 3–5.

## Open questions

1. The server doesn't read the visual set (proposed): agreed, and is that how exports should ship it (client only)?
2. `HighGroundArea.SpriteOffset`: keep it in the rules data, or split it later into a level height (rules) and a
   pixel offset (visuals)?
3. Once transitions exist, should today's entities get some (units fading in when placed and out when destroyed), or
   stay as they are until content asks?
4. Two marks on one unit (two tints): the latest wins, or blended?

## Later (not in this plan)

- Sprite-sheet animations per state (idle, moving, attacking, hit, dying, being built).
- Visuals of effects (projectiles, impacts, beams) and sounds.
