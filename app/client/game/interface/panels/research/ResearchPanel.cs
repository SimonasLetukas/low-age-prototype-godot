using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// Shows the local player's research at all times (<see cref="Core.ResearchProgress"/>), rows below the resources:
/// researched, in progress with the turns left, or not researched yet.
/// </summary>
public partial class ResearchPanel : GridContainer
{
    // Research starts, pays and stops through rules that raise no single notification (an activation in the planning
    // phase stays on this peer), so the panel looks at where the research stands a few times a second
    private const double RefreshSeconds = 0.25;

    private double _sinceRefresh = RefreshSeconds;
    private IList<Core.ResearchStatus> _shown = [];

    public override void _Process(double delta)
    {
        base._Process(delta);

        _sinceRefresh += delta;
        if (_sinceRefresh < RefreshSeconds)
            return;

        _sinceRefresh = 0;
        Refresh();
    }

    private void Refresh()
    {
        var game = this.GetGameContext().Game;
        if (game.Perspective is not { } player)
            return;

        var statuses = game.ResearchProgress.Of(player);
        if (statuses.SequenceEqual(_shown, StatusComparer.Instance))
            return;

        var buttons = GetChildren().OfType<ResearchButton>()
            .Where(button => button.IsQueuedForDeletion() is false)
            .ToList();
        if (buttons.Select(button => button.Status.Research.Id)
            .SequenceEqual(statuses.Select(status => status.Research.Id)))
        {
            for (var i = 0; i < statuses.Count; i++)
                buttons[i].SetStatus(statuses[i]);
        }
        else
        {
            foreach (var button in buttons)
                button.QueueFree();
            foreach (var status in statuses)
                ResearchButton.InstantiateAsChild(status, this);
        }

        _shown = statuses;
    }

    private sealed class StatusComparer : IEqualityComparer<Core.ResearchStatus>
    {
        public static readonly StatusComparer Instance = new();

        public bool Equals(Core.ResearchStatus? x, Core.ResearchStatus? y)
            => x is not null && y is not null
                             && x.Research.Id.Equals(y.Research.Id)
                             && x.Status == y.Status
                             && x.TurnsLeft == y.TurnsLeft;

        public int GetHashCode(Core.ResearchStatus obj) => obj.Research.Id.GetHashCode();
    }
}
