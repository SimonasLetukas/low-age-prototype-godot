---
name: godot-editing
description: Godot 4.5 + C# mechanics for this repo — hand-editing .tscn/.tres files, .uid sidecar files, instanced-scene overrides, node lifecycle gotchas and running Godot headless. Use before creating or editing any .tscn/.tres file, adding a new Godot script (.cs) or scene, or when Godot reports load/parse errors.
---

# Godot editing (4.5, C#)

Only engine mechanics live here. Architecture rules (C# events instead of signals, core vs. engine) are in CLAUDE.md and win
over generic Godot advice (component-node/signal-driven patterns from tutorials do **not** apply to core code).

Godot executable: `C:\Program Files\Godot_v4.5.1 Mono\Godot_v4.5.1-stable_mono_win64_console.exe`, on macOS
`~/Applications/Godot_mono.app/Contents/MacOS/Godot` (below: `godot`).

## New scripts and .uid files

- Every `.cs`, `.tscn`, `.tres` etc. has a Godot uid. Scripts get a sidecar `X.cs.uid` (one line `uid://...`); scenes and
  resources carry it in their header. **Never invent or change uids.**
- After adding a new `.cs` (or images/scenes), generate sidecars and import metadata with:
  `godot --headless --path . --import` (~10 s; ignore `custom_samplers` shader errors — pre-existing noise).
  Commit the generated `.uid` files. Then reference the script from scenes by `uid=` + `path=`.
- C# script classes must be `partial` and the class name must equal the file name (Godot source generators).

## .tscn / .tres format (text, `format=3`)

```
[gd_scene load_steps=3 format=3 uid="uid://..."]           ; load_steps = ext_resources + sub_resources + 1
[ext_resource type="Script" uid="uid://..." path="res://app/.../X.cs" id="1_x"]
[ext_resource type="PackedScene" uid="uid://..." path="res://.../Y.tscn" id="2_y"]
[sub_resource type="RectangleShape2D" id="RectangleShape2D_ab12"]
size = Vector2(16, 8)

[node name="X" type="Node2D"]                              ; root: no parent
script = ExtResource("1_x")

[node name="Child" type="Sprite2D" parent="."]            ; direct child
[node name="Deep" type="Label" parent="Child"]            ; nested: path relative to root
[node name="Y" parent="." instance=ExtResource("2_y")]     ; instanced scene
```

- Declare every `ext_resource`/`sub_resource` **before** it is used; ids are unique strings (`"1_x"` style for ext).
  Removing one that's still referenced breaks loading.
- No code syntax inside these files (`ExtResource("id")`/`SubResource("id")`, not `preload`/`GD.Load`). Typed arrays use
  `Array[Type]([...])`. Values: `Vector2(1, 2)`, `Color(1, 0, 0, 1)`, `NodePath("A/B")`.
- Overriding a property of a child *inside an instanced scene*: add `[node name="Child" parent="Y" index="0"]` with the
  property lines (index = child's position in the source scene). Root-of-instance properties go directly on the
  instance node. Forgetting this leaves the instance on the source scene's defaults.
- Node names matter: code looks children up with `GetNode<T>(nameof(T))`, so the node name must equal the type name.
- Safe by hand: adding nodes/ext_resources, changing simple values. Risky: reordering/moving nodes, editing instanced
  children by index — prefer telling the user to do large restructures in the editor, or re-verify carefully.
- Check edits load: run the Godot-hosted tests or `godot --headless --path . --import` and look for
  `Failed loading resource` / parse errors mentioning the file.

## Lifecycle and API gotchas (C#)

- `_Ready` runs **children first, then parents**; `_EnterTree` runs parents first. Don't call into a parent from a
  child's `_Ready` expecting it to be initialized.
- Our factories `InstantiateAsChild` add the node to the tree **before** initializing — keep that order (positions,
  `GetNode`, `_Ready` dependencies rely on it).
- `Resource`s loaded from disk are shared between all users; `.Duplicate()` before mutating per instance.
- `QueueFree()` frees at the **end of the frame**; until then the node is still a child and still found by
  `GetChildren()`. Game-rule queries over children must skip `IsQueuedForDeletion()` nodes (see
  `Behaviours.GetActive`), otherwise outcomes depend on whether the next game event runs in the same frame. So must
  UI lookups that keep a node (e.g. hovering an entity found by its collider under the cursor, `Entities.CanBeHovered`):
  a destroyed entity's node and collider stay until the frame ends, and a reference kept past it points to a freed
  object (`ObjectDisposedException`).
- Same for `CallDeferred`: anything deferred in rule code makes outcomes frame-timing dependent (the event queue
  does not wait for deferred calls). Never defer game rules; turn flow notifications are synchronous.
- Scene-tree changes from other threads or during signal/physics callbacks: use `Callable.From(...).CallDeferred()`.
  Node APIs are main-thread oriented — the headless test runner runs tests sequentially for this reason.
- 4.3 → 4.5 API drift exists (e.g. `FileAccess.StoreString` now returns `bool`); assemblies built against an older
  `Godot.NET.Sdk` fail at runtime with `MissingMethodException`. Keep all Godot SDK versions in csproj files equal.

## Running headless

- `godot --headless --path . <scene.tscn>` runs a scene without a window; `-- <args>` passes user args
  (`OS.GetCmdlineUserArgs()`); `GetTree().Quit(code)` sets the exit code.
- Godot needs write access to `user://` (`%APPDATA%\Godot\app_userdata\LowAge`, on macOS
  `~/Library/Application Support/Godot/app_userdata/LowAge`; logs + settings); a sandboxed shell
  without it can crash or hang in ways that look like code bugs.
- "RID/ObjectDB leaked at exit" messages on shutdown are noise.
