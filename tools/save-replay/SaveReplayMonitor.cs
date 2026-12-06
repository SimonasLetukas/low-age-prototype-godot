using System;
using Godot;

/// <summary>
/// Created by <see cref="SaveReplayRunner"/>; lives at the scene tree root so it survives the scene change to
/// <see cref="ClientGame"/>, and watches the save-loading progress until it finishes or times out. When finished it
/// lets deferred work settle for a few frames, optionally writes a <see cref="GameStateSnapshot"/>, then quits.
/// </summary>
public partial class SaveReplayMonitor : Node
{
    private const int SettleFrames = 5;

    public Save Save { get; init; } = null!;
    public int PerspectiveStableId { get; init; }
    public double TimeoutSeconds { get; init; } = 120;
    public string? SnapshotPath { get; init; }
    public string? SharedSnapshotPath { get; init; }

    private double _elapsedSeconds;
    private bool _loadingStarted;
    private int _framesSinceFinished = -1;
    private bool _done;

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (_done)
            return;

        _elapsedSeconds += delta;

        if (_framesSinceFinished >= 0)
        {
            if (++_framesSinceFinished >= SettleFrames)
                CompleteFinished();
            return;
        }

        var loading = TryIsLoading();
        if (loading is true)
            _loadingStarted = true;

        if (_loadingStarted && loading is false)
        {
            _framesSinceFinished = 0;
            return;
        }

        if (_elapsedSeconds >= TimeoutSeconds)
            Complete(2, _loadingStarted ? "timed-out-while-loading" : "timed-out-before-loading");
    }

    private void CompleteFinished()
    {
        if (SnapshotPath is null && SharedSnapshotPath is null)
        {
            Complete(0, "finished");
            return;
        }

        try
        {
            var turns = GetTree().CurrentScene?.GetNodeOrNull<Turns>(nameof(Turns))
                        ?? throw new InvalidOperationException($"{nameof(Turns)} node not found in the game scene.");
            if (SnapshotPath is not null)
                System.IO.File.WriteAllText(SnapshotPath, GameStateSnapshot.ToJson(GameStateSnapshot.Capture(turns)));
            if (SharedSnapshotPath is not null)
                System.IO.File.WriteAllText(SharedSnapshotPath, 
                    GameStateSnapshot.ToJson(GameStateSnapshot.Capture(turns, sharedOnly: true)));
            Complete(0, "finished", SnapshotPath);
        }
        catch (Exception e)
        {
            Log.Error(nameof(SaveReplayMonitor), nameof(CompleteFinished),
                $"Snapshot failed: {e.GetType().Name}: {e.Message}\n{e.StackTrace}");
            Complete(0, "finished", snapshotError: $"{e.GetType().Name}: {e.Message}");
        }
    }

    private void Complete(int exitCode, string status, string? snapshot = null, string? snapshotError = null)
    {
        _done = true;
        SaveReplayRunner.Finish(GetTree(), exitCode, new
        {
            Status = status,
            Events = Save.Events.Count,
            PerspectivePlayer = PerspectiveStableId,
            Seconds = Math.Round(_elapsedSeconds, 2),
            Save.GameVersion,
            Save.DataHash,
            CurrentGameVersion = Constants.GameVersion,
            CurrentDataHash = Data.Instance.BlueprintHash,
            Snapshot = snapshot,
            SnapshotError = snapshotError
        });
    }

    private static bool? TryIsLoading()
    {
        try
        {
            return GlobalRegistry.Instance.GetLoadingSavedGame?.Invoke();
        }
        catch (Exception)
        {
            return null; // Not provided yet (game scene not ready)
        }
    }
}
