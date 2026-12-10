using System;
using System.Linq;
using Godot;
using MultipurposePathfinding;
using Newtonsoft.Json;
using FileAccess = Godot.FileAccess;

/// <summary>
/// Development tool: replays a saved game headlessly (no server, no UI interaction) through the regular
/// <see cref="ClientGame"/> save-loading path and reports whether the replay finished. Used by
/// <c>tools/save-replay/Invoke-SaveReplay.ps1</c>; see <c>docs/claude/testing.md</c>.
/// User args (after <c>--</c>): <c>--save &lt;path&gt; [--player &lt;stableId&gt;] [--timeout &lt;seconds&gt;]
/// [--live-delivery all|one|random:&lt;seed&gt; [--max-events &lt;n&gt;]] [--snapshot &lt;output .json path&gt;] [--shared-snapshot &lt;output .json path&gt;]</c> (the shared snapshot omits
/// state known only to the local player, see <see cref="GameStateSnapshot.Capture"/>).
/// Prints one <c>SAVE REPLAY RESULT: {json}</c> line and exits with 0 (finished), 2 (timed out) or 3 (setup failed).
/// </summary>
public partial class SaveReplayRunner : Node
{
    public const string ResultPrefix = "SAVE REPLAY RESULT: ";

    public override void _Ready()
    {
        base._Ready();

        // Network autoloads reset players and the save with a deferred call on startup, so set up after them.
        Callable.From(Setup).CallDeferred();
    }

    private void Setup()
    {
        // Replaying continues the game past the loaded events, which would otherwise auto-save into the user's
        // saves folder (overwriting <GameId>.save).
        ClientGame.SavingEnabled = false;

        var args = OS.GetCmdlineUserArgs();
        var savePath = GetArg(args, "--save");
        var playerArg = GetArg(args, "--player");
        var timeoutSeconds = double.TryParse(GetArg(args, "--timeout"), out var t) ? t : 120;
        var snapshotPath = GetArg(args, "--snapshot");
        var sharedSnapshotPath = GetArg(args, "--shared-snapshot");
        var liveDelivery = GetArg(args, "--live-delivery");
        var maxEvents = int.TryParse(GetArg(args, "--max-events"), out var m) ? m : (int?)null;

        if (savePath is null)
        {
            Finish(3, new { Status = "setup-failed", Reason = "Missing --save <path> user argument." });
            return;
        }

        Save save;
        try
        {
            using var file = FileAccess.Open(savePath, FileAccess.ModeFlags.Read);
            if (file is null)
                throw new InvalidOperationException($"Could not open '{savePath}': {FileAccess.GetOpenError()}.");
            save = JsonConvert.DeserializeObject<Save>(file.GetAsText())
                   ?? throw new InvalidOperationException("Save deserialized to null.");
        }
        catch (Exception e)
        {
            Finish(3, new { Status = "setup-failed", Reason = $"{e.GetType().Name}: {e.Message}" });
            return;
        }

        var perspectiveStableId = int.TryParse(playerArg, out var p) ? p : save.Players.Keys.Min();
        if (save.Players.ContainsKey(perspectiveStableId) is false)
        {
            Finish(3, new { Status = "setup-failed", Reason = $"Player '{perspectiveStableId}' is not in the save." });
            return;
        }

        // The offline multiplayer peer has unique ID 1, so the perspective player gets peer ID 1 and becomes
        // Players.Current; the remaining players get the following IDs.
        Players.Instance.Reset();
        var nextPeerId = 2;
        foreach (var (stableId, savePlayer) in save.Players.OrderBy(x => x.Key))
        {
            var peerId = stableId == perspectiveStableId ? 1 : nextPeerId++;
            Players.Instance.Add(peerId, stableId, savePlayer.OriginalName, true, savePlayer.FactionId,
                new Team(savePlayer.Team));
        }

        ContentData.Instance.ReadBlueprint();
        if (liveDelivery is null)
            ContentData.Instance.SetSave(save); // Otherwise the monitor feeds the events through the live receive path

        // This node is freed by the scene change; the monitor reports the result and quits on its own.
        GetTree().Root.AddChild(new SaveReplayMonitor
        {
            Save = save,
            PerspectiveStableId = perspectiveStableId,
            TimeoutSeconds = timeoutSeconds,
            SnapshotPath = snapshotPath,
            SharedSnapshotPath = sharedSnapshotPath,
            LiveDelivery = liveDelivery,
            MaxEvents = maxEvents
        });

        Log.Info(nameof(SaveReplayRunner), nameof(Setup),
            $"Replaying '{savePath}' ({save.Events.Count} events) from the perspective of player " +
            $"'{perspectiveStableId}'{(liveDelivery is null ? "" : $" with live delivery '{liveDelivery}'")}.");

        GetTree().ChangeSceneToFile(ClientGame.ScenePath);
    }

    public static void Finish(SceneTree tree, int exitCode, object result)
    {
        GD.Print(ResultPrefix + JsonConvert.SerializeObject(result));
        tree.Quit(exitCode);
    }

    private void Finish(int exitCode, object result) => Finish(GetTree(), exitCode, result);

    private static string? GetArg(string[] args, string name)
    {
        var index = Array.IndexOf(args, name);
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }
}
