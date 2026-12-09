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

    /// <summary>
    /// Null: load the save normally. Otherwise feed the save's events through the live receive path
    /// (<c>ClientGame.OnNewGameEventRegistered</c>) as if they arrived over the network: <c>all</c> in one frame,
    /// <c>one</c> per frame, or <c>random:&lt;seed&gt;</c> batch sizes of 1-8 per frame. The end state must not depend
    /// on the delivery pattern.
    /// </summary>
    public string? LiveDelivery { get; init; }
    
    /// <summary>Live delivery only: deliver just the first N events (for bisecting a divergence).</summary>
    public int? MaxEvents { get; init; }

    private const int FramesBeforeLiveDelivery = 5;

    private double _elapsedSeconds;
    private bool _loadingStarted;
    private int _framesSinceFinished = -1;
    private bool _done;
    private int _framesWithGame;
    private int _delivered;
    private Random? _random;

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

        if (_elapsedSeconds >= TimeoutSeconds)
        {
            Complete(2, LiveDelivery is not null
                ? $"timed-out-after-delivering-{_delivered}"
                : _loadingStarted ? "timed-out-while-loading" : "timed-out-before-loading");
            return;
        }

        if (LiveDelivery is not null)
        {
            DeliverLive();
            return;
        }

        var loading = TryIsLoading();
        if (loading is true)
            _loadingStarted = true;

        if (_loadingStarted && loading is false)
            _framesSinceFinished = 0;
    }

    private void DeliverLive()
    {
        if (GetTree().CurrentScene is not ClientGame game || TryIsLoading() is null)
            return;

        // Let ClientGame finish its (async) _Ready and connect its signals first.
        if (++_framesWithGame < FramesBeforeLiveDelivery)
            return;

        var total = Math.Min(Save.Events.Count, MaxEvents ?? int.MaxValue);
        if (_delivered < total)
        {
            var remaining = total - _delivered;
            var batch = LiveDelivery switch
            {
                "all" => remaining,
                "one" => 1,
                _ when LiveDelivery!.StartsWith("random:") => NextRandomBatch(),
                _ => throw new ArgumentException($"Unknown live delivery '{LiveDelivery}'.")
            };

            for (var i = 0; i < Math.Min(batch, remaining); i++)
                game.Call("OnNewGameEventRegistered", Save.Events[_delivered++]);
            return;
        }

        var turns = game.GetNodeOrNull<Turns>(nameof(Turns));
        if (game.PendingEventCount == 0 && turns?.HasPendingDeferredEvents is false)
            _framesSinceFinished = 0;
    }

    private int NextRandomBatch()
    {
        _random ??= new Random(int.Parse(LiveDelivery!["random:".Length..]));
        return _random.Next(1, 9);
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
            var game = GetTree().CurrentScene as GameNode
                       ?? throw new InvalidOperationException("The current scene is not a game.");
            var turns = game.GetNodeOrNull<Turns>(nameof(Turns))
                        ?? throw new InvalidOperationException($"{nameof(Turns)} node not found in the game scene.");
            if (SnapshotPath is not null)
                System.IO.File.WriteAllText(SnapshotPath, GameStateSnapshot.ToJson(GameStateSnapshot.Capture(game, turns)));
            if (SharedSnapshotPath is not null)
                System.IO.File.WriteAllText(SharedSnapshotPath, 
                    GameStateSnapshot.ToJson(GameStateSnapshot.Capture(game, turns, sharedOnly: true)));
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
            CurrentDataHash = ContentData.Instance.BlueprintHash,
            Snapshot = snapshot,
            SnapshotError = snapshotError
        });
    }

    private bool? TryIsLoading()
    {
        try
        {
            return (GetTree().CurrentScene as GameNode)?.LoadingSavedGame;
        }
        catch (Exception)
        {
            return null; // Not provided yet (game scene not ready)
        }
    }
}
