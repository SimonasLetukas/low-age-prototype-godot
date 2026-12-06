using System;
using Godot;

/// <summary>
/// Created by <see cref="SaveReplayRunner"/>; lives at the scene tree root so it survives the scene change to
/// <see cref="ClientGame"/>, and watches the save-loading progress until it finishes or times out.
/// </summary>
public partial class SaveReplayMonitor : Node
{
    public Save Save { get; init; } = null!;
    public int PerspectiveStableId { get; init; }
    public double TimeoutSeconds { get; init; } = 120;

    private double _elapsedSeconds;
    private bool _loadingStarted;
    private bool _done;

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (_done)
            return;

        _elapsedSeconds += delta;

        var loading = TryIsLoading();
        if (loading is true)
            _loadingStarted = true;

        if (_loadingStarted && loading is false)
        {
            Complete(0, "finished");
            return;
        }

        if (_elapsedSeconds >= TimeoutSeconds)
            Complete(2, _loadingStarted ? "timed-out-while-loading" : "timed-out-before-loading");
    }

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
            CurrentGameVersion = Constants.GameVersion,
            CurrentDataHash = Data.Instance.BlueprintHash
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
