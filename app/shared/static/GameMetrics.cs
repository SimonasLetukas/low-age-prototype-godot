using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;

/// <summary>
/// Writes the metrics the core games publish (<see cref="Core.Metrics"/>: each its own player's) to
/// <c>user://metrics</c> (<see cref="MetricsFiles"/>), retrying while a file is busy (clients on one machine share it).
/// </summary>
public partial class GameMetrics : Node
{
    public static GameMetrics Instance = null!;

    private const string GameMetricsLocation = "user://metrics";

    /// <summary>What waits to be written, each for the game it was published in: it may be written after that ended.</summary>
    private readonly Queue<(Guid Game, Func<string?> Write)> _saveQueue = [];

    /// <summary>How to stop tracking each game whose metrics are written.</summary>
    private readonly Dictionary<Core.Game, Action> _tracked = [];

    private MetricsFiles _files = null!;

    public override void _EnterTree()
    {
        base._EnterTree();
        
        // ReSharper disable once NullCoalescingConditionIsAlwaysNotNullAccordingToAPIContract
        Instance ??= this;
        _files = new MetricsFiles(ProjectSettings.GlobalizePath(GameMetricsLocation));
    }

    /// <summary>
    /// Writes what the game's metrics publish: its own player's, so every player's game on this machine is tracked, the
    /// AI seats' too.
    /// </summary>
    public void TrackGame(Core.Game game)
    {
        if (_tracked.ContainsKey(game))
            return;

        void OnRowPublished(MetricsRow row)
        {
            row.DataHash = ContentData.Instance.BlueprintHash;
            row.Map = Path.GetFileNameWithoutExtension(game.MapLocation);
            row.PlayedAtUtc = DateTimeOffset.UtcNow;
            var id = game.GameId;
            _saveQueue.Enqueue((id, () => _files.Add(id, row)));
        }

        void OnHappeningsPublished(IReadOnlyList<MetricsHappening> happenings)
        {
            var id = game.GameId;
            _saveQueue.Enqueue((id, () => _files.Add(id, happenings)));
        }

        game.Metrics.Published += OnRowPublished;
        game.Metrics.HappeningsPublished += OnHappeningsPublished;
        _tracked[game] = () =>
        {
            game.Metrics.Published -= OnRowPublished;
            game.Metrics.HappeningsPublished -= OnHappeningsPublished;
        };
    }

    public void StopTracking(Core.Game game)
    {
        if (_tracked.Remove(game, out var stop))
            stop();
    }

    public override void _Process(double delta)
    {
        base._Process(delta);

        WriteNext();
    }

    /// <returns>Whether something waited and could be written.</returns>
    private bool WriteNext()
    {
        if (_saveQueue.TryPeek(out var next) is false)
            return false;

        try
        {
            if (next.Write() is { } aside)
                Log.Error(nameof(GameMetrics), nameof(WriteNext),
                    $"Could not read the metrics of game '{next.Game}', moved them to '{aside}'.");
            _saveQueue.Dequeue();
            return true;
        }
        catch (IOException)
        {
            if (Log.VerboseDebugEnabled)
                Log.Info(nameof(GameMetrics), nameof(WriteNext), $"Could not save metrics of game '{next.Game}', will retry.");
            return false;
        }
    }

    public override void _ExitTree()
    {
        foreach (var game in _tracked.Keys.ToList())
            StopTracking(game);
        while (WriteNext())
        {
        }

        base._ExitTree();
    }
}
