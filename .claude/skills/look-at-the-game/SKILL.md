---
name: look-at-the-game
description: Look at what The Low Age shows on screen — screenshots and logged view state from a save replayed in a Godot window off screen, without the user's screen. Use whenever a change affects what the game draws or how it reacts on screen (looks, animations, transitions, sorting, hovering, selection, panels, the flattened view), before saying it works, and to reproduce something the user saw in game.
---

# Look at the game

A save replays in a real game window placed off screen, from a throwaway worktree with your change; a probe (this
folder's `SaveReplayMonitor.Probe.cs`) logs view state and saves enlarged crops of the screen, which you read as
images. Nothing of it is committed.

1. **A save showing it:** the smoke saves (`tests/save-replay/saves/`); a copy of the user's save (from
   `%APPDATA%/Godot/app_userdata/LowAge/saves/`; copy it first, never touch the original); or a scripted one: a
   throwaway test in `tests/core-tests` playing the real content (`new ScenarioBuilder(RealContent.Blueprint)
   .WithPlayers(CoreTestData.Revelators, CoreTestData.Uee).WithSeed(n).Start()`, commands through
   `peer.LocalPlayer`, `Play.UntilInAction`), writing `Save.Of(peer.Game, SaveReplay.Serializer.Serialize,
   Blueprint.ComputeHash(RealContent.Json), DateTimeOffset.UtcNow).ToJson()` to a scratch file; delete the test after.
2. **The worktree** (from your checkout, with the change uncommitted or not): `git add -A`, `sha=$(git stash create)`,
   `git reset`, then `git worktree add --detach <main checkout>/.claude/worktrees/look <sha>` (an absolute path under
   the main checkout's `.claude/worktrees/`), copy `.godot/` into it (imports; run the import there too when the change
   adds images), copy the probe into its `tools/save-replay/`, set its `ShotDirectory` and write `Probe`, then
   `dotnet build LowAge.csproj` there.
3. **Run it** (PowerShell), the output to a file (cutting the output short, e.g. with `Select-Object -First`, stops
   the game):
   ```powershell
   $env:APPDATA = "<scratch>\look-appdata"   # its own user data: the user's settings, logs and saves stay untouched
   & "C:\Program Files\Godot_v4.5.1 Mono\Godot_v4.5.1-stable_mono_win64_console.exe" --path <worktree> `
     --position 6000,6000 --resolution 1280x720 res://tools/save-replay/SaveReplayRunner.tscn -- `
     --save <save> --live-delivery one --settle-frames 150 --timeout 200 *> <scratch>\look.log
   ```
   `--live-delivery one` delivers an event a frame, so moves animate; `--settle-frames` keeps it running after the last
   event. The loading screen covers a replay to its end, so the probe hides it. The probe's `BeforeDelivering` makes the views behave as in a live game after the setup's events (a replay
   otherwise counts as loading a save, which skips transitions and appearance holds).
4. **Read** the log's `PROBE` lines and the PNGs; send the user the ones that show it.
5. **Remove the worktree:** `git worktree remove --force <path>` (build servers may hold its files for some minutes:
   retry later; never delete workspace folders by hand).

Gotchas:
- Frames are irregular (a frame applying many events is long), so judge an animation's length by
  `Config.AnimationStepSeconds` (Fast: 0.1 s a step), not by the frames it spans.
- Find nodes by type (`Nodes<T>()`): a node moved under a parent that has a child of its name is renamed.
- Crop around a node (`Shot`) instead of moving the camera; mouse input doesn't reach the window, so hover with
  `Hover`. Never change settings from a probe (`Config` writes to `user://`): switch views in memory
  (`ToggleFlattened`) and lengthen a look in memory (`with`).
- After `SetupEvents`, the replayed player's own planned abilities (a build, a repair) don't hold their actors'
  actions (a live peer reserved them when activating), so the initiative queue can drift and the replay log an error
  the game doesn't have: check with the switch off before chasing it.
- On macOS the user data can't be redirected by the environment: give the throwaway worktree's `project.godot` another
  `config/name`, so it has its own folder under `app_userdata` (settings can then be changed too); delete the folder after.
- To press a button, push the events into the viewport (`GetViewport().PushInput(event, true)`: motion, press, release).
- The map reads the physical mouse, so a pushed click selects nothing: to see whether clicks reach it, send them with
  `Input.ParseInputEvent` and count `Mouse.LeftReleasedWithoutDrag`, always with a click that should arrive as a control.
- The probe runs every frame: guard one-off steps (a flag, the delivered count `_delivered`).
