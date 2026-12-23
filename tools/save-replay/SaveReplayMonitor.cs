using System;
using Godot;

/// <summary>
/// Created by <see cref="SaveReplayRunner"/>; lives at the scene tree root so it survives the scene change to
/// <see cref="ClientGame"/>, and watches the save-loading progress until it finishes or times out. When finished it
/// lets deferred work settle for a few frames, then quits. A probe looking at the game (the look-at-the-game skill,
/// never committed) implements <see cref="Probe"/> and <see cref="BeforeDelivering"/>.
/// </summary>
public partial class SaveReplayMonitor : Node
{
    /// <summary>The frames it runs on once the replay finished.</summary>
    public int SettleFrames { get; init; } = 5;

    public Save Save { get; init; } = null!;
    public int PerspectiveStableId { get; init; }
    public double TimeoutSeconds { get; init; } = 120;

    /// <summary>
    /// Null: load the save normally. Otherwise feed the save's events through the live receive path
    /// (<c>ClientGame.OnNewGameEventRegistered</c>) as if they arrived over the network: <c>all</c> in one frame,
    /// <c>one</c> per frame, or <c>random:&lt;seed&gt;</c> batch sizes of 1-8 per frame. The game still knows it
    /// replays a save (see <c>GameEventQueue.ExpectSavedEvents</c>): otherwise its local player would act on its own
    /// (place its starting entities) and take the save's commands of that player as its own, made in this client
    /// (their focuses, reservations and payments), which they weren't.
    /// </summary>
    public string? LiveDelivery { get; init; }

    private const int FramesBeforeLiveDelivery = 5;

    private double _elapsedSeconds;
    private bool _loadingStarted;
    private int _framesSinceFinished = -1;
    private bool _done;
    private int _framesWithGame;
    private int _delivered;
    private Random? _random;

    /// <summary>Runs every frame the replay is watched.</summary>
    partial void Probe();

    /// <summary>Runs before an event is delivered live, with the count of those delivered before it.</summary>
    partial void BeforeDelivering(ClientGame game, int delivered);

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (_done)
            return;

        _elapsedSeconds += delta;
        Probe();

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

        var total = Save.Events.Count;
        if (_delivered == 0)
            game.Game.Events.ExpectSavedEvents(total); // A replay: the local player doesn't act, its commands are saved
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
            {
                BeforeDelivering(game, _delivered);
                game.Call("OnNewGameEventRegistered", Save.Events[_delivered++]);
            }
            return;
        }

        if (game.PendingEventCount == 0)
            _framesSinceFinished = 0;
    }

    private int NextRandomBatch()
    {
        _random ??= new Random(int.Parse(LiveDelivery!["random:".Length..]));
        return _random.Next(1, 9);
    }

    private void CompleteFinished() => Complete(0, "finished");

    private void Complete(int exitCode, string status)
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
            CurrentGameVersion = Save.CurrentGameVersion,
            CurrentDataHash = ContentData.Instance.BlueprintHash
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
