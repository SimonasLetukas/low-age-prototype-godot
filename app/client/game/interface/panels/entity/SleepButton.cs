using Godot;

/// <summary>
/// The selected actor's sleep (<see cref="Core.LocalPlayer.SleepOf"/>), next to its name: a click changes it. It stays
/// pressed while the actor sleeps.
/// </summary>
public partial class SleepButton : BaseButton
{
    [Export] public Texture2D TextureAwake { get; set; } = null!;
    [Export] public Texture2D TextureAsleep { get; set; } = null!;

    private static readonly Color AwakeColor = new("c1d7df");
    private static readonly Color AsleepColor = new("ffd98c");

    private Label _label = null!;

    public override void _Ready()
    {
        base._Ready();

        _label = GetNode<Label>(nameof(Label));
        TextureRect.Visible = false;
    }

    public void SetSleep(Sleep sleep)
    {
        var isAsleep = sleep is not Sleep.None;
        Texture = TextureNormal = isAsleep ? TextureAsleep : TextureAwake;
        TextureClicked = isAsleep ? TextureAwake : TextureAsleep;
        _label.Text = sleep is Sleep.ForGood ? "zZZ" : "zZ";
        _label.SelfModulate = isAsleep ? AsleepColor : AwakeColor;
        TooltipText = sleep switch
        {
            Sleep.ThisTurn => "Asleep until the next planning phase. Click for it to sleep until you wake it.",
            Sleep.ForGood => "Asleep until you wake it. Click to wake it.",
            _ => "Sleep: cancels what it plans, and nobody asks about it until the next planning phase."
        };
    }
}
