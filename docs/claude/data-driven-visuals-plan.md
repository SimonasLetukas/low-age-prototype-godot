# Plan: Data-driven visuals (a visual data set, tile looks built at runtime, previews, transitions, marks)

Status: **steps 1 and 2 done (2026-12-18), steps 3 to 6 (previews, patches, transitions, marks) done (2026-12-22);
next is step 7 (clean-up).** Decisions taken with the user (2026-12-17 and
2026-12-18). Steps are one PR each; the last step deletes this plan (`/implementation-plan`). The Wondrous Goo plan
(`docs/claude/wondrous-goo-plan.md`) is its first consumer: its step 5 (the goo's look) waits for steps 3–6 here.

## Goal

What the game draws becomes data: sprites and icons, tile looks (terrain, fog, foundations, map overlays, and patches
drawn on the tiles an entity covers), transitions (appearing, growing, disappearing), marks a behaviour puts on its
entity and previews of what an ability will do, in a visual data set apart from the rules and keyed by content ids.
Each kind of look is code once (.NET and Godot); content using an existing kind is data and images only, the way new
rules content of an existing type is data only today (CLAUDE.md, rule 6). A new kind still needs code, as a new effect
type does.

Done when every sprite, icon and map tile the game draws comes from the visual data set, the rules data holds nothing
visual, the engine builds the map's tile set from images with no hard-coded tile indices left, and patches,
transitions, marks and previews exist, so the Wondrous Goo can be drawn by data alone.

## Where things stand

- **Sprites, icons and high-ground heights are visual data** since step 1 (data-pipeline.md, "Visual data"); the rules
  data holds nothing visual.
- **Everything drawn on the map's tiles is visual data** since step 2 (data-pipeline.md, "Tile images"): `MapTileSet`
  builds the tile set from the looks, and the layers ask it for a look by id. Overlays on high ground are still a
  sprite per tile, since a tile map can't give its cells different z-indices.
- **Previews of abilities are visual data** since step 3 (data-pipeline.md, "Previews"): the goo shows its tile and
  coming 3×3 while aimed and until it lands. The preview look is a placeholder outline.
- **Doodads are patches** since step 4 (data-pipeline.md, "Visual data"): every doodad is drawn as the placeholder
  patch on the tiles it covers. Since step 5 the placeholder reveals itself radially when it appears and grows, and
  drains to its centre when it goes.
- **Animations and shaders:** a unit's movement tween and the focused tile (an `AnimatedSprite2D` in its scene);
  shaders are resources in `app/shared/shaders` (the entities' one has the outline and a tint).
  `StructureFoundation` (a terrain-connected `TileMapLayer` per structure) is the closest thing to a patch.

## Decisions (the user, 2026-12-17; 7–11: 2026-12-18; 12–14: 2026-12-22)

1. **A separate plan** from the Wondrous Goo's; the goo's look waits for this plan's previews, patches,
   transitions and marks (steps 3–6) and is data on them.
2. **First version:** the goo's needs (patches from tileable images, transitions, marks, previews), the existing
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
11. **Previews are data**, like the ability previews of StarCraft 2: an ability's data says what is drawn at the mouse
    while aiming it, in as many layers as wanted (e.g. one outline for the tile, another for the 3×3 around it). They
    are visual data (decision 9's test: without them the rules are the same). Not derived from the rules, which would
    give no control over what is shown. They replace the outlines planned before.
12. **One preview look, fainter per layer** (2026-12-22): a preview lists only its areas, drawn in one look; the first
    is strongest and each next one fainter, with the opacity computed in code, so more stacked layers need no new
    looks.
13. **A preview sits on its tile like every selection** (2026-12-22): its first layer's top-most tile is on the
    focused tile (or the target), and the other layers keep their place to the first; for the goo the centre tile is
    on the focused tile.
14. **No previews of behaviours for now** (2026-12-22): a landed goo showing where it will spread is too much clutter.
    They come back with clickable doodads (Pyre's cargo, the next ability), shown only while the doodad is selected.
    An ability's preview at its target goes once the ability executes, but shows while its owner is selected as long
    as the target is queued, like the arrows to its targets.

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
  - **Tile look:** an image in a layout and the weights of its variants (done). The layer it draws on comes with the
    patches (step 3), which can be below or above the fog.
  - **Patch:** an entity drawn as a tile look on the tiles it covers (design 3).
  - **Transition:** how a look appears, resizes and disappears (design 4).
  - **Mark:** what a behaviour shows on its entity while it lasts (design 5).
  - **Preview:** what an ability shows while it is aimed, or a behaviour around its entity while it lasts (design 7).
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

Done as designed, described in data-pipeline.md "Tile images". Learned on the way, for the next steps:

- Godot leaves a cell empty when a look without edge tiles is drawn next to empty cells and those are ignored, so
  `MapTiles` decides that by the look (`HasEdges`), not its callers.
- Every terrain has its own layer, also celestium, which shared the grass's.
- The images for overlays on high ground were each look's tile without neighbours, so they needed no entry of their own.

### 3. Patches (entities drawn on tiles)

- An entity whose look is a patch is drawn as its tile look on the tiles it covers, on a layer of its own (two
  patches overlap like two puddles), in the look's layer (the goo: surface, above the fog), terrain-connected within
  itself and clipped to the map. It follows the entity's reveal (like a unit: the goo plan's decision 6) and redraws
  when the entity resizes (through its resize transition, design 4).
- A doodad without a look of its own uses the visual set's default patch, a placeholder in data (replacing the goo
  plan's generic tint).

Done in step 4, learned on the way:

- The patch is a tile layer (`EntityPatch`) that is a child of the entity's node, so it is shown, hidden and freed with
  the entity as the tinted tiles were, and drawn where the entity is (above the fog, below units and structures). It
  draws the entity's current area at once when the entity resizes; the resize transition comes with step 5.
- A layer below the fog (the "look's layer" above) isn't built: no look needs it yet. It would be a field of `Patch`
  and a second parent below the fog.
- "Without a look of its own" is `Patch.Placeholder`, the same convention as `Icon.Placeholder`: every doodad's visual
  names it until its look is drawn. The tile set builds each patch image once, shared by the patches using it.

### 4. Transitions

- Kinds: `None`, `Fade`, `Scale` and `RadialReveal` (a patch revealed or hidden from its centre outward, through one
  generic shader); parameters: a duration in animation steps (scaled by the game's animation speed setting) and an
  easing. A look names its transition for each moment: `appear`, `resize` and `disappear`. `None` by default, and
  today's entities keep it (decision 10).
- Every transition: never holds the event queue (the core already has the final state when it starts); finishes at
  once when a newer change comes (fast replays); doesn't run while a save loads; and a disappearing look plays on a
  detached copy, since the entity's node goes with the entity.

Done in step 5, learned on the way:

- **Only patches have transitions for now** (`Patch.Appear`, `Resize`, `Disappear`): no sprite needs one (decision 10),
  so `Sprite` gets the same fields once an entity does, with its own engine code (`EntityRenderer`).
- **What a change shows** is `PatchChange`: a growing patch draws its next area and brings in what is new (from where
  the previous area reaches), a shrinking one draws its previous area and takes away what goes; what both share stays.
  `RadialReveal` grows or shrinks a radius around the next area's centre (the larger of the two distances in tiles, so
  a diamond on the screen), `Fade` fades what comes or goes, `Scale` scales the drawn area around that centre.
- **The shader** (`PatchTransition.gdshader`) works in world coordinates (`MODEL_MATRIX`), since a tile layer draws
  its cells in quadrants of their own; it turns them into tile coordinates from the world position of tile (0, 0).
- **One animation step** is `Config.AnimationStepSeconds`, the time a unit takes to move one tile (0.1, 0.25 or 0.5
  seconds by the setting).
- `EntityPatch` draws in map coordinates: it is placed so that its cells line up with the map, whatever its entity's
  node does, which keeps the previous and the next area in one coordinate system.

### 5. Marks

- **Mark** (keyed by `BehaviourId`): while the behaviour lasts, its entity shows a tint (colour and strength, through
  the entity shader's tint, composed with the placement tint) and/or an overlay sprite above or below the entity's
  sprite, at an anchor. The behaviour's view node plays it. Of several marks on one entity the latest shows; combining
  them comes later (decision 10).

Done in step 6, learned on the way:

- `BehaviourVisual.Mark` holds a `MarkTint` (an HTML colour and a strength) and/or a `MarkOverlay` (a `Sprite`, anchored
  like the entity's own, above or below it). `Behaviours` (the views of an entity's behaviours) gives the entity the
  mark of the latest behaviour that has one whenever a behaviour comes or goes; `EntityNode.ShowMark` shows it.
- The entity shader's tint **multiplies** the colours, so a light tint changes dark sprites little; a mark that must
  stand out on every unit is better an overlay. Placement shows its own colours: the mark's tint shows once the entity
  is placed.
- The overlay is a second `Sprite2D` in the renderer's sprite container, so it is hidden, flattened and mirrored with
  the entity's sprite. Marks have no transitions yet (none needed).
- The goo's contamination has a placeholder mark (a light green tint at 0.8) until the goo plan's step 5 decides its
  look (its open question 3).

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

### 7. Previews

Done as designed, described in data-pipeline.md "Previews". Learned on the way, for the next steps:

- The map stays paused while a client waits for the other peers (and in the smoke test's replays), so what shows the
  game's state (the previews at targets) is updated before `ClientMap` checks the pause; input stays paused.
- Decision 12 replaced a look per layer: the layers keep their order, which now also says how strong each is.
- An executed focus stays in its ability's queue until the action phase ends, so "until it executes" is
  `Target.AwaitsExecution` (its targets are marked from activation until execution), not the queue.
- `FocusedTile` announced a new tile before it took it as its current one, so whatever read the focused tile then got
  the previous one (the preview trailed the mouse by a tile). It takes the tile first now.
- Decision 13: the core computes areas around a centre position (which may be off the map; what is covered is cut at
  the edges). The engine finds the centre from the first layer computed around the map's centre, where no edge cuts it.
- A search's own location (e.g. "self" for a doodad's) doesn't matter for its preview: the preview looks around its
  own centre. A search of the whole map shows no tiles (only what it finds, with `OnlyFound`).

A preview is a list of layers, each an **area**, drawn in the one preview look, fainter with each layer. For the goo:

```json
{ "id": "ability-shaman-wondrous-goo",
  "preview": [
    { "$type": "EntityArea", "entity": "doodad-shaman-wondrous-goo" },
    { "$type": "EntityArea", "entity": "doodad-shaman-wondrous-goo",
      "with": "behaviour-shaman-wondrous-goo-feature-buff" } ] }
```

- **Where it is shown:**
  - **Ability** (keyed by `AbilityId`): around the hovered tile while the local player aims the ability, then around
    the target until the ability executes or is cancelled (a thrown goo lands only when the Shaman's action ends). Only
    that player sees it (the user, 2026-12-18).
  - **Behaviour** (keyed by `BehaviourId`): not for now (decision 14); later around its entity while the behaviour
    lasts and the entity is selected.
- **Areas, each kind its code once:**
  - **Fixed shape:** drawn freely, with no connection to the rules.
  - **Entity area:** the size of an entity in the rules data, optionally with the size changes of a named behaviour.
  - **Search area:** where a named search effect looks. It can also highlight the entities the search would find
    there, so who is affected comes from the rules' own shape and filters, never from the preview.
- **References instead of copied numbers:** a layer that shows something of the rules names the rules object, so
  another radius or growth size changes the preview with it. What is shown stays a choice in data: a new stage of
  growth shows once a layer names it.
- **Who decides what:** the visual data only names ids. The engine asks the core for the area and the entities found
  (the same code the rules use: `Doodad.AreaAround`, the search's targets), so the core still doesn't know visuals. What
  an ability hits is only ever defined in the rules data.
- **Nothing about the goo in code:** until this step nothing shows where a goo will spread (a first version in code,
  which only knew one combination of definitions, was taken out again).
- **Tests** (pure .NET): every id a preview names exists and fits its area kind (a search effect; a behaviour that
  changes the size), and every look exists. The core's answers for the areas are unit tested.

## Steps (one PR each)

1. **Done. The visual data set, with the existing sprites, icons and high-ground heights.** Design 1: the project, the
   generator writing `data/visual.json`, the `VisualData` autoload, the engine reading every visual by id, the rules
   data without its seven visual fields (`data.json` changes shape, in this step only: saves made before are shown as
   other content in the lobby), the tests. Docs: CLAUDE.md (repository layout; the generator writes both files),
   data-pipeline.md (the visual set, decision 9's test), architecture.md (the dependency rule: game → visual data →
   data, the core never reads visuals). The pathfinding and runner scenarios pass unchanged, the Godot smoke test stays
   clean. *Verify in game:* every unit and structure (both rotations, the flattened view) and every icon (ability
   buttons, behaviour boxes, research, resources, selection, entity overlay) looks as before; units walking up onto a
   Citadel, an Outpost and a Gate stand as high as before.
2. **Done. Terrain from data.** Design 2: the layouts, the weights, the runtime tile set, the split atlas, the four
   classes by look id, `Tiles.tres` and `tiles.png` deleted. Tests: every image fits its layout, every edge look has its 16
   combinations; a Godot-hosted test builds the tile set. The Godot smoke test stays clean. *Verify in game:* a map with
   every terrain (grass, celestium, marsh, mountains, scraps) shows its edges and its variety as before, the rare grass
   tiles still rare; the fog's edges; foundations in the flattened view (walkable ones too); the movement, path and
   attack overlays (normal and melee, hovering), also on high ground.
3. **Done. Previews.** Design 7: the preview object on abilities, the three area kinds, one plain outline look as a
   placeholder (images in the standard layout), the goo's preview as data. Needs the goo plan's step 4 (the goo in
   play). *Verify in game:* aiming the goo shows its tile on the focused tile and the 3×3 around it, following the
   mouse, cut at the map's edge; once thrown, both stay on the target for its player only, also gone when the throw is
   cancelled or the goo lands; changing only the growth's size or a layer in data changes what is shown.
4. **Done. Patches.** Design 3: the patch kind, a layer per entity, reveal, redrawing on resize, the default patch for
   doodads. *Verify in game:* the goo drawn as the default patch, growing to 3×3, seen through the fog like a unit, two
   goos overlapping.
5. **Done. Transitions.** Design 4: the kinds, the radial reveal shader, the rules for every transition. The Godot smoke
   test stays clean, also through live delivery. *Verify in game:* a patch given transitions (the goo's placeholder)
   appearing, growing and draining at each animation speed setting; a loaded save shows the final states without
   animating; units and structures appear and go as before.
6. **Done. Marks.** Design 5. *Verify in game:* a behaviour's mark on its unit while it lasts and gone after (the goo's
   contamination once its look is data, or any behaviour given a mark for the review).
7. **Clean-up** (always last, `/implementation-plan`): move what lasts into the permanent docs (visual-identity.md:
   the pipeline from concept art to images and looks, the edge layout, how to add a look; data-pipeline.md;
   architecture.md with design 6; testing.md; CLAUDE.md), delete this plan and its references, trim the context files.

Steps go in this order (decision 6; previews come first of the rest, since they only need step 2's tile looks). The goo
plan's step 5 needs steps 3–6.

## Settled question

1. (Step 2) The atlas's drawn tiles which the tile set didn't use are kept out of the game, as `unused map tiles.png` in
   the user's concept art folder.

## Later (not in this plan)

- More preview layers: a line from the caster to the target, another look for a tile the ability refuses.
- Previews of behaviours, shown while their entity is selected (decision 14), with clickable doodads (Pyre's cargo).
- Looks shown by Godot scenes (design 6).
- Sprite-sheet animations per state (idle, moving, attacking, hit, dying, being built), and the focused tile's.
- Transitions for today's entities; combining several marks on one entity.
- Visuals of effects (projectiles, impacts, beams) and sounds.
