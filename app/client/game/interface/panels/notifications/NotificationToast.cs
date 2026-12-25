using Godot;
using LowAgeCommon.Extensions;

/// <summary>
/// One happening told as it happens (<see cref="NotificationPanel"/>): its brief line, its details when hovered; it
/// lingers, stays while hovered, then fades away.
/// </summary>
public partial class NotificationToast : Control
{
    private const string ScenePath = @"res://app/client/game/interface/panels/notifications/NotificationToast.tscn";
    private static NotificationToast Instance() => CachedResources.Instantiate<NotificationToast>(ScenePath);
    public static NotificationToast InstantiateAsChild(Core.EventLogEntry entry, Node parentNode)
    {
        var toast = Instance();
        parentNode.AddChild(toast);
        toast.Initialize(entry);
        return toast;
    }

    private const double LingerSeconds = 10;
    private const double FadeSeconds = 0.5;

    private double _remaining = LingerSeconds;
    private bool _hovered;

    public override void _Ready()
    {
        base._Ready();

        MouseEntered += OnMouseEntered;
        MouseExited += OnMouseExited;
    }

    public override void _ExitTree()
    {
        MouseEntered -= OnMouseEntered;
        MouseExited -= OnMouseExited;

        base._ExitTree();
    }

    public override void _Process(double delta)
    {
        base._Process(delta);

        if (_hovered)
        {
            _remaining = LingerSeconds;
            Modulate = Colors.White;
            return;
        }

        _remaining -= delta;
        if (_remaining <= 0)
        {
            QueueFree();
            return;
        }

        if (_remaining < FadeSeconds)
            Modulate = new Color(Colors.White, (float)(_remaining / FadeSeconds));
    }

    private void Initialize(Core.EventLogEntry entry)
    {
        GetNode<Text>(nameof(Text)).Text = NotificationPanel.Line(entry, this.GetGameContext().Game.Perspective);
        TooltipText = NotificationPanel.Tooltip(entry);
    }

    private void OnMouseEntered() => _hovered = true;

    private void OnMouseExited() => _hovered = false;
}
