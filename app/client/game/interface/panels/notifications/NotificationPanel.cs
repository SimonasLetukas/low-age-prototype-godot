using System.Linq;
using Godot;
using LowAgeCommon.Extensions;

/// <summary>
/// Tells the local player what happens (<see cref="Core.EventLog"/>): news comes in as toasts
/// (<see cref="NotificationToast"/>, <see cref="Core.EventLogEntry.IsNews"/>), the newest at the bottom; the logs
/// button opens the whole log in place of the toasts, scrollable, each line with its details when hovered.
/// </summary>
public partial class NotificationPanel : Control
{
    private const int MaxToasts = 4;
    private const int MaxLogLines = 500;

    private static readonly Color OwnColour = new("e0d1bf");
    private static readonly Color OthersColour = new("c1d7df");
    private static readonly Color PhaseColour = new("f0e9e0");

    private VBoxContainer _toasts = null!;
    private Button _logsButton = null!;
    private Control _logs = null!;
    private ScrollContainer _scroll = null!;
    private VBoxContainer _lines = null!;
    private Core.EventLog? _eventLog;
    private Player? _perspective;

    public override void _Ready()
    {
        base._Ready();

        _toasts = GetNode<VBoxContainer>("Toasts");
        _logsButton = GetNode<Button>("LogsButton");
        _logs = GetNode<Control>("Logs");
        _scroll = GetNode<ScrollContainer>($"Logs/{nameof(ScrollContainer)}");
        _lines = GetNode<VBoxContainer>($"Logs/{nameof(ScrollContainer)}/{nameof(VBoxContainer)}");

        foreach (var child in _toasts.GetChildren().Concat(_lines.GetChildren()))
            child.QueueFree();
        _logs.Visible = false;

        var game = this.GetGameContext().Game;
        _perspective = game.Perspective;
        _eventLog = game.EventLog;
        if (_eventLog is not null)
            _eventLog.Added += OnEntryAdded;
        _logsButton.Pressed += OnLogsButtonPressed;
    }

    public override void _ExitTree()
    {
        if (_eventLog is not null)
            _eventLog.Added -= OnEntryAdded;
        _logsButton.Pressed -= OnLogsButtonPressed;

        base._ExitTree();
    }

    /// <summary>
    /// The entry's line: a phase starting stands out, the player's own happenings apart from the others'.
    /// </summary>
    public static string Line(Core.EventLogEntry entry, Player? perspective)
    {
        if (entry.Kind is Core.EventLogEntry.Kinds.PhaseStarted)
            return $"[color=#{PhaseColour.ToHtml(false)}][b]{entry.Brief}[/b][/color]";

        var colour = entry.Player is not null && entry.Player.Equals(perspective) ? OwnColour : OthersColour;
        return $"[color=#{colour.ToHtml(false)}]{entry.Brief}[/color]";
    }

    public static string Tooltip(Core.EventLogEntry entry)
        => $"Turn {entry.Turn}, {entry.Phase.ToDisplayValue().ToLower()} phase\n\n{entry.Details}"
            .WrapToLines(Constants.MaxTooltipCharCount);

    private void OnEntryAdded(Core.EventLogEntry entry)
    {
        if (_logs.Visible)
            AddLine(entry);

        if (entry.IsNews is false)
            return;

        NotificationToast.InstantiateAsChild(entry, _toasts);
        var shown = _toasts.GetChildren().OfType<NotificationToast>()
            .Where(toast => toast.IsQueuedForDeletion() is false)
            .ToList();
        foreach (var oldest in shown.Take(shown.Count - MaxToasts))
            oldest.QueueFree();
    }

    private void OnLogsButtonPressed()
    {
        _logs.Visible = _logs.Visible is false;
        _toasts.Visible = _logs.Visible is false;
        if (_logs.Visible is false)
        {
            foreach (var line in _lines.GetChildren())
                line.QueueFree();
            return;
        }

        foreach (var entry in _eventLog?.Entries.TakeLast(MaxLogLines) ?? [])
            AddLine(entry);
    }

    private void AddLine(Core.EventLogEntry entry)
    {
        var line = Text.Instance();
        line.FitContent = true;
        line.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        line.MouseFilter = MouseFilterEnum.Pass;
        _lines.AddChild(line);
        line.Text = Line(entry, _perspective);
        line.TooltipText = Tooltip(entry);

        var lines = _lines.GetChildren().Where(node => node.IsQueuedForDeletion() is false).ToList();
        foreach (var oldest in lines.Take(lines.Count - MaxLogLines))
            oldest.QueueFree();

        Callable.From(ScrollToBottom).CallDeferred();
    }

    private void ScrollToBottom() => _scroll.ScrollVertical = (int)_scroll.GetVScrollBar().MaxValue;
}
