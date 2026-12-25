using Godot;
using LowAgeCommon.Extensions;

/// <summary>
/// One research of the local player in the <see cref="ResearchPanel"/>: its icon, greyed out until researched, with
/// the turns it still needs while in progress; hovering shows what it is and where it stands.
/// </summary>
public partial class ResearchButton : BaseButton
{
    private const string ScenePath = @"res://app/client/game/interface/panels/research/ResearchButton.tscn";
    private static ResearchButton Instance() => CachedResources.Instantiate<ResearchButton>(ScenePath);
    public static ResearchButton InstantiateAsChild(Core.ResearchStatus status, Node parentNode)
    {
        var button = Instance();
        parentNode.AddChild(button);
        button.SetStatus(status);
        return button;
    }

    public Core.ResearchStatus Status { get; private set; } = null!;

    private Text _turnsLeft = null!;

    public override void _Ready()
    {
        base._Ready();

        _turnsLeft = GetNode<Text>(nameof(Text));
    }

    public void SetStatus(Core.ResearchStatus status)
    {
        Status = status;
        var research = status.Research;

        if (VisualData.Instance.Of(research.Id)?.Look is { } look)
            SetIcon(CachedResources.Load<Texture2D>(look.Image));

        _turnsLeft.Text = status.TurnsLeft is { } turns ? "[b]" + TurnsText(turns) : string.Empty;
        DisableVisually(status.Status is not Core.ResearchStatus.State.Researched);

        var state = status.Status switch
        {
            Core.ResearchStatus.State.Researched => "Researched",
            Core.ResearchStatus.State.InProgress => status.TurnsLeft == int.MaxValue
                ? "In progress: the current income will never finish it"
                : $"In progress: {status.TurnsLeft} turn(s) left",
            _ => "Not researched"
        };
        TooltipText = $"{research.DisplayName}\n{state}\n\n{research.Description}"
            .WrapToLines(Constants.MaxTooltipCharCount);
    }

    private static string TurnsText(int turns) => turns == int.MaxValue ? "-" : turns.ToString();
}
