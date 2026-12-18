# Plan: Data-driven visuals (a visual data set, tile looks built at runtime, transitions, marks)

Status: **decisions taken with the user (2026-12-17 and 2026-12-18); one open question, for step 2.** Steps are one PR
each; the last step deletes this plan (`/implementation-plan`). The Wondrous Goo plan
(`docs/claude/wondrous-goo-plan.md`) is its first consumer: its step 5 (the goo's look) waits for steps 3–5 here.

## Goal

What the game draws becomes data: sprites and icons, tile looks (terrain, fog, foundations, map overlays, and patches
drawn on the tiles an entity covers), transitions (appearing, growing, disappearing) and marks a behaviour puts on its
entity, in a visual data set apart from the rules and keyed by content ids. Each kind of look is code once (.NET and
Godot); content using an existing kind is data and images only, the way new rules content of an existing type is data
only today (CLAUDE.md, rule 6). A new kind still needs code, as a new effect type does.

Done when every sprite, icon and map tile the game draws comes from the visual data set, the rules data holds nothing
visual, the engine builds the map's tile set from images with no hard-coded tile indices left, and patches,
transitions, marks and outlines exist, so the Wondrous Goo can be drawn by data alone.

## Where things stand

- **The rules data holds seven visual fields**, and no others (every field checked with decision 9's test):
  `IDisplayable.Sprite`/`CenterOffset` (entities, and the icons of abilities, behaviours, researches and resources,
  whose offset is always zero), `IRotatable.BackSideSprite`/`BackSideCenterOffset`,
  `Structure.FlattenedSprite`/`FlattenedCenterOffset` and `HighGroundArea.SpriteOffset`. They are in `data.json`, so
  `Blueprint.ComputeHash` (what a save's content is compared by) changes when a sprite does. About 14 engine files read
  them (entity nodes and renderer, ability and behaviour nodes, panels, the entity overlay, tiles).
- **No rule reads the high-ground offset:** the core carries its Y through to the view (`HighGroundProvider`), and the
  pathfinding gets the levels in the order the data lists them. 10 behaviours use it, with 11 areas; X is always 0.
- **The map is one atlas and tile set:** `assets/sprites/tiles/tiles.png` (16×8 isometric tiles) and
  `app/client/game/map/tiles/Tiles.tres`, whose edge rules ("match sides") were set tile by tile.
  - The looks with edges (marsh, mountains, scraps, fog, foundation, available tiles) all use **one pattern** (design
    2). The first three have variety: 4 variants of every edge tile and 12, 8 and 4 centre tiles, equally likely.
  - Fills without edges: grass (24 tiles with weights 1, 0.6, 0.3 and 0.1), celestium (8 equal ones) and the overlays
    (path, normal and melee targets with their hovering versions: one tile each). The walkable foundation has 4 tiles
    by "match corners".
  - The engine names them by hard-coded indices and atlas positions in `Tiles.cs`, `ElevatableTiles.cs`,
    `TargetTiles.cs` and `StructureFoundation.cs`. Overlays on high ground are a sprite per tile from images of their
    own (`available.png`, `path.png`, `target-*.png`), since a tile map can't give its cells different z-indices.
  - 21 drawn tiles of the atlas aren't in the tile set (four brown ground tiles, spare centre tiles of the foundation
    and the available tiles, a second path dot, line sketches).
- **Animations and shaders:** a unit's movement tween and the focused tile (an `AnimatedSprite2D` in its scene);
  shaders are resources in `app/shared/shaders` (the entities' one has the outline and a tint).
  `StructureFoundation` (a terrain-connected `TileMapLayer` per structure) is the closest thing to a patch.
- `data.json` is read by the `ContentData` autoload (`res://data/data.json`) on clients and the server.

## Decisions (the user, 2026-12-17; 7–10: 2026-12-18)

1. **A separate plan** from the Wondrous Goo's; the goo's look waits for this plan's patches, transitions, marks and
   outlines (steps 3–5) and is data on them.
2. **First version:** the goo's needs (patches from tileable images, transitions, marks, outlines), the existing
   sprites and icons moved into the visual data set, and the terrain (with the fog and foundations) off hard-coded
   tiles. Sprite-sheet animations come later.
3. **Its own project, under `data/`:** it is data too, so the project lives in `data/visual/` and generates
   `data/visual.json` next to `data.json`, outside the content hash saves are compared by. It depends on `LowAgeData`,
   whose objects and ids its looks attach to. The game and the generator reference it; the core doesn't, so rules
   can't read visuals (the build enforces architecture.md's dependency rule).
4. **Tileable looks are images in a standard layout**, built into a tile set at runtime.
5. **Transitions are a set of kinds with parameters.**
6. **Foundations first:** the visual data set with the existing sprites, then terrain from data, then the goo's needs.
7. **Open for other Godot resources:** a look may later be a Godot scene named in the visual data and loaded by path,
   e.g. for complex animations made in the editor. Not built now; design 6 says how, and what keeps it possible.
8. **The user's tile pattern is the standard layout**, and the atlas is split into one image per look. Tile variety
   with weights stays.
9. **What is visual data?** Ask whether a field would still make sense if the game were drawn in a completely
   different way, e.g. in 3D. If not, it belongs to the visual data. So the high-ground offsets move too.
10. **The scope stays as it is:** today's entities get no transitions, and combining several marks on one unit comes
    later.

## Design

### 1. The visual data set

- `data/visual/LowAgeVisualData.csproj`: `Domain/` types and `Collections/` instances, like `LowAgeData`, which it
  references and which leaves the folder out of its own compile (as it does `generator/`). The data generator writes
  both files, so one command regenerates both, deterministically. A `VisualData` autoload reads
  `res://data/visual.json` on clients; the server draws nothing and doesn't read it.
- Looks are keyed by content ids (`EntityId`, `AbilityId`, `BehaviourId`, `ResearchId`, `ResourceId`, `TileId`) or,
  for map looks that no content defines (the fog, the foundations, the overlays), by a `LookId` of the visual set.
- Every look is a typed object, like the rules' polymorphic types, so a new kind never reshapes existing data:

  ```json
  { "id": "unit-shaman",
    "look": { "$type": "Sprite", "image": "res://assets/sprites/units/revs/shaman indexed 1x1.png",
              "anchor": { "x": 5, "y": 17 } } },
  { "id": "doodad-shaman-wondrous-goo",
    "look": { "$type": "Patch", "tiles": "goo", "appear": { "kind": "RadialReveal", "steps": 2 } } }
  ```
- Kinds, each its engine code once:
  - **Sprite:** an image and its anchor. An entity has a front sprite and optionally a back-side and a flattened one
    (today's fields); abilities, behaviours, researches and resources have icons (an image alone).
  - **Tile look:** an image in a layout (design 2), the weights of its variants, and the layer it draws on: terrain
    (below the fog), surface (above the fog, below the overlays) or overlay.
  - **Patch:** an entity drawn as a tile look on the tiles it covers (design 3).
  - **Transition:** how a look appears, resizes and disappears (design 4).
  - **Mark:** what a behaviour shows on its entity while it lasts (design 5).
  - **High-ground heights:** how far up entities are drawn on each level of a behaviour's high ground, in the order
    of the rules data's levels.
- The rules data loses the seven visual fields: `IDisplayable` keeps the display name and description (rules text), and
  high-ground levels become plain areas. The core gives each position its level instead of its height, and the engine
  (`Tiles`, `EntityNode`) looks the height up.
- Tests (pure .NET, in `tests/core-tests`, which then references the visual set): every entity has a look; every
  ability, behaviour, research and resource that shows an icon has one; every high-ground behaviour has a height per
  level; every `res://` path exists; every tile look's image fits its layout (size from the PNG header); every id
  exists in the content.

### 2. Tile looks built at runtime

- **The edge layout** is today's pattern: a block of 4×4 tiles, each connecting to the sides it names (TL, TR, BL, BR:
  top-left, top-right, bottom-left, bottom-right), and the centre tiles (all four sides) in a row below.

  ```
  BL BR      TL BL BR   TL BL      BL
  TR BL BR   (none)     TL TR BL   TR BL
  TR BR      TL TR BR   TL TR      TR
  BR         TL BR      TL         (free cell)
  ```

  More variants are more blocks side by side, and as many centre tiles as wanted. The other layouts are a **fill** (any
  number of centre tiles) and the walkable foundation's four corner tiles. A layout is data as well (its match mode
  and what each cell connects to), so another arrangement needs no code.
- **Weights:** every tile has one, 1 unless the look says otherwise (grass keeps its 1, 0.6, 0.3 and 0.1).
- The engine builds one tile set for the map at startup from every tile look (an atlas source per image, a terrain
  per look, peering bits from its layout), and the map's layers use it. The four classes with hard-coded indices ask
  for a look by id. Overlays on high ground stay sprites per tile, their image named by the same look.
- **The atlas is split into one image per look** (`grass.png`, `marsh.png`, …), so a look is its own file and entry,
  and a new one needs no room in a shared image. A script cuts the blocks out as they are; only the fog, the
  foundation and the available tiles have their centre tile elsewhere, and it moves into the row below. The script
  runs in step 2's PR and isn't kept; `tiles.png` and `Tiles.tres` go.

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
  easing. A look names its transition for each moment: `appear`, `resize` and `disappear`. `None` by default, and
  today's entities keep it (decision 10).
- Every transition: never holds the event queue (the core already has the final state when it starts); finishes at
  once when a newer change comes (fast replays); doesn't run while a save loads; and a disappearing look plays on a
  detached copy, since the entity's node goes with the entity.

### 5. Marks and outlines

- **Mark** (keyed by `BehaviourId`): while the behaviour lasts, its entity shows a tint (colour and strength, through
  the entity shader's tint, composed with the placement tint) and/or an overlay sprite above or below the entity's
  sprite, at an anchor. The behaviour's view node plays it. Of several marks on one entity the latest shows; combining
  them comes later (decision 10).
- **Outline:** a tile look drawn on an area in the overlay layer. The engine asks the core for the area (e.g. where a
  doodad will grow to; a target preview's area) and draws the look the data names (e.g. the goo's look names its
  upcoming-area outline).

### 6. Room for Godot scenes (considered, not built)

A look whose animation is made in the Godot editor (bones, particles, several sprites) would be one more kind:

```json
"look": { "$type": "Scene", "scene": "res://assets/visuals/goo/Goo.tscn", "icon": "res://assets/…/goo.png" }
```

- **Loading:** the engine instantiates the scene by its path (`CachedResources.Instantiate`, as it does its own), in
  place of the sprite, the patch or a mark's overlay.
- **Driving it without code per scene:** by names. The scene's `AnimationPlayer` has animations named after the
  moments (`appear`, `idle`, `resize`, `disappear`; later `move`, `attack`, `hit`, `die`); missing ones are skipped. The
  transition rules carry over: finishing at once is seeking to the animation's end, nothing plays while a save loads,
  and a disappearing scene is detached and freed when its animation ends.
- **What a sprite gives for free and a scene must say:** its bounds (health bars, sorting, the cursor, which tests the
  sprite's pixels today), what the outline and tint apply to, and an image for the buttons that show the entity.
- **What keeps it possible, at no cost now:** typed looks instead of bare image paths (design 1); moments that belong
  to the look, apart from how they are shown (design 4); one engine factory from a look to the node showing it, so a
  kind is one more case; and `EntityRenderer` staying the only class that touches an entity's `Sprite2D`.
- It ties that look to Godot, which is fine in the visual data (another engine would bring its own visual set). Scene
  paths only ever come from the game's own `visual.json`, never from a player or a save.

## Steps (one PR each)

1. **The visual data set, with the existing sprites, icons and high-ground heights.** Design 1: the project, the
   generator writing `data/visual.json`, the `VisualData` autoload, the engine reading every visual by id, the rules
   data without its seven visual fields (`data.json` changes shape, in this step only: saves made before are shown as
   other content in the lobby), the tests. Docs: CLAUDE.md (repository layout; the generator writes both files),
   data-pipeline.md (the visual set, decision 9's test), architecture.md (the dependency rule: game → visual data →
   data, the core never reads visuals). The pathfinding and runner scenarios pass unchanged, the Godot smoke test stays
   clean. *Verify in game:* every unit and structure (both rotations, the flattened view) and every icon (ability
   buttons, behaviour boxes, research, resources, selection, entity overlay) looks as before; units walking up onto a
   Citadel, an Outpost and a Gate stand as high as before.
2. **Terrain from data.** Design 2: the layouts, the weights, the runtime tile set, the split atlas, the four classes
   by look id, `Tiles.tres` and `tiles.png` deleted. Tests: every image fits its layout, every edge look has its 16
   combinations; a Godot-hosted test builds the tile set. The Godot smoke test stays clean. *Verify in game:* a map with
   every terrain (grass, celestium, marsh, mountains, scraps) shows its edges and its variety as before, the rare grass
   tiles still rare; the fog's edges; foundations in the flattened view (walkable ones too); the movement, path and
   attack overlays (normal and melee, hovering), also on high ground.
3. **Patches.** Design 3: the patch kind, a layer per entity, reveal, redrawing on resize, the default patch for
   doodads. Needs the goo plan's step 2 (doodads in the core). *Verify in game* (once the goo plan's step 4 put the
   goo in play): the goo drawn as the default patch, growing to 3×3, seen through the fog like a unit, two goos
   overlapping.
4. **Transitions.** Design 4: the kinds, the radial reveal shader, the rules for every transition. The Godot smoke
   test stays clean, also through live delivery. *Verify in game:* a patch given transitions (the goo's placeholder)
   appearing, growing and draining at each animation speed setting; a loaded save shows the final states without
   animating; units and structures appear and go as before.
5. **Marks and outlines.** Design 5. Needs the goo plan's step 4 (the area a doodad will grow to). *Verify in game:*
   a behaviour's mark on its unit while it lasts and gone after (the goo's contamination once its look is data, or
   any behaviour given a mark for the review), and an outline (the 3×3 a fresh goo will spread to).
6. **Clean-up** (always last, `/implementation-plan`): move what lasts into the permanent docs (visual-identity.md:
   the pipeline from concept art to images and looks, the edge layout, how to add a look; data-pipeline.md;
   architecture.md with design 6; testing.md; CLAUDE.md), delete this plan and its references, trim the context files.

Steps go in this order (decision 6). Step 3 also needs the goo plan's step 2, and step 5 its step 4; the goo plan's
step 5 needs steps 3–5.

## Open question

1. (Step 2) The 21 tiles drawn in `tiles.png` that the tile set doesn't use: add some as variants (e.g. the spare
   foundation centres), keep them in the art folder, or let them go with the atlas?

## Later (not in this plan)

- Looks shown by Godot scenes (design 6).
- Sprite-sheet animations per state (idle, moving, attacking, hit, dying, being built), and the focused tile's.
- Transitions for today's entities; combining several marks on one entity.
- Visuals of effects (projectiles, impacts, beams) and sounds.
