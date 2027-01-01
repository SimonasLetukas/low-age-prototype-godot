using System;
using Godot;

/// <summary>
/// The player's own settings that take effect at once, also in a running game. What needs a game to load again and the
/// gameplay options are only in the main menu's <see cref="Settings"/>.
/// </summary>
public partial class PreferenceSettings : GridContainer
{
    private const int DoubleScale = 2;

    private OptionButton _animationSelection = null!;
    private OptionButton _aiSpeedSelection = null!;
    private OptionButton _interfaceScaleSelection = null!;
    private CheckBox _bigCursorToggle = null!;
    private CheckBox _showHintsToggle = null!;

    public override void _Ready()
    {
        base._Ready();

        _animationSelection = GetNode<OptionButton>("AnimationSpeed/Animation");
        _aiSpeedSelection = GetNode<OptionButton>("AiSpeed/Ai");
        _interfaceScaleSelection = GetNode<OptionButton>("InterfaceScale/Scale");
        _bigCursorToggle = GetNode<CheckBox>("CursorSize/BigCursor");
        _showHintsToggle = GetNode<CheckBox>("Hints/ShowHints");

        _animationSelection.Selected = (int)Config.Instance.AnimationSpeed;
        _aiSpeedSelection.Selected = (int)Config.Instance.AiSpeed;
        _interfaceScaleSelection.Selected = _interfaceScaleSelection.GetItemIndex(Config.Instance.InterfaceScale);
        _bigCursorToggle.ButtonPressed = Config.Instance.LargeCursor;
        _showHintsToggle.ButtonPressed = Config.Instance.ShowHints;
        ShowInterfaceScale();

        _animationSelection.ItemSelected += OnAnimationSpeedSelected;
        _aiSpeedSelection.ItemSelected += OnAiSpeedSelected;
        _interfaceScaleSelection.ItemSelected += OnInterfaceScaleSelected;
        _bigCursorToggle.Toggled += OnCursorSizeToggled;
        _showHintsToggle.Toggled += OnShowHintsToggled;
        InterfaceScaler.Instance.ScaleChanged += ShowInterfaceScale;
    }

    public override void _ExitTree()
    {
        _animationSelection.ItemSelected -= OnAnimationSpeedSelected;
        _aiSpeedSelection.ItemSelected -= OnAiSpeedSelected;
        _interfaceScaleSelection.ItemSelected -= OnInterfaceScaleSelected;
        _bigCursorToggle.Toggled -= OnCursorSizeToggled;
        _showHintsToggle.Toggled -= OnShowHintsToggled;
        InterfaceScaler.Instance.ScaleChanged -= ShowInterfaceScale;

        base._ExitTree();
    }

    private void OnAnimationSpeedSelected(long index)
        => Config.Instance.AnimationSpeed = (Config.AnimationSpeeds)index;

    private void OnAiSpeedSelected(long index) => Config.Instance.AiSpeed = (Config.AiSpeeds)index;

    private void OnInterfaceScaleSelected(long index)
    {
        Config.Instance.InterfaceScale = _interfaceScaleSelection.GetItemId((int)index);
        InterfaceScaler.Instance.Update();
        ShowInterfaceScale();
    }

    /// <summary>The chosen interface size says so when the window only has room for less.</summary>
    private void ShowInterfaceScale()
    {
        var drawn = InterfaceScaler.Instance.Scale;
        var isLimited = drawn < Config.Instance.InterfaceScale;
        _interfaceScaleSelection.SetItemText(_interfaceScaleSelection.GetItemIndex(DoubleScale), isLimited
            ? FormattableString.Invariant($"Double (window fits {drawn}x)")
            : "Double (2x)");
    }

    private void OnCursorSizeToggled(bool to) => Config.Instance.LargeCursor = to;

    private void OnShowHintsToggled(bool to) => Config.Instance.ShowHints = to;
}
