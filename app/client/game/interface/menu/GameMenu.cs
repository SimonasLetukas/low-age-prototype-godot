using System;
using Godot;

/// <summary>
/// The menu over a running game, opened and closed with <see cref="Constants.Input.Menu"/>: the settings that take
/// effect at once (<see cref="PreferenceSettings"/>) and resigning, after asking once more. The game goes on while it is
/// open, but takes no input.
/// </summary>
public partial class GameMenu : Control
{
    public event Action<bool> Toggled = delegate { };
    public event Action Resigned = delegate { };

    private Label _title = null!;
    private Control _mainPage = null!;
    private Control _settingsPage = null!;
    private Control _resignPage = null!;
    private Button _continueButton = null!;
    private Button _settingsButton = null!;
    private Button _resignButton = null!;
    private Button _settingsBackButton = null!;
    private Button _confirmResignButton = null!;
    private Button _cancelResignButton = null!;

    private Core.LocalPlayer _localPlayer = null!;
    private bool _paused = true;

    public override void _Ready()
    {
        base._Ready();

        _title = (Label)FindChild("Title")!;
        _mainPage = (Control)FindChild("MainPage")!;
        _settingsPage = (Control)FindChild("SettingsPage")!;
        _resignPage = (Control)FindChild("ResignPage")!;
        _continueButton = _mainPage.GetNode<Button>("Continue");
        _settingsButton = _mainPage.GetNode<Button>("Settings");
        _resignButton = _mainPage.GetNode<Button>("Resign");
        _settingsBackButton = _settingsPage.GetNode<Button>("Back");
        _confirmResignButton = _resignPage.GetNode<Button>("Answers/Resign");
        _cancelResignButton = _resignPage.GetNode<Button>("Answers/Cancel");
        _localPlayer = this.GetGameContext().Game.LocalPlayer!;

        _continueButton.Pressed += Close;
        _settingsButton.Pressed += ShowSettingsPage;
        _resignButton.Pressed += ShowResignPage;
        _settingsBackButton.Pressed += ShowMainPage;
        _confirmResignButton.Pressed += OnResignConfirmed;
        _cancelResignButton.Pressed += ShowMainPage;
        Visible = false;
    }

    public override void _ExitTree()
    {
        _continueButton.Pressed -= Close;
        _settingsButton.Pressed -= ShowSettingsPage;
        _resignButton.Pressed -= ShowResignPage;
        _settingsBackButton.Pressed -= ShowMainPage;
        _confirmResignButton.Pressed -= OnResignConfirmed;
        _cancelResignButton.Pressed -= ShowMainPage;

        base._ExitTree();
    }

    public override void _UnhandledInput(InputEvent inputEvent)
    {
        base._UnhandledInput(inputEvent);

        if (_paused || inputEvent.IsActionPressed(Constants.Input.Menu) is false)
            return;

        GetViewport().SetInputAsHandled();
        if (Visible)
            Close();
        else
            Open();
    }

    /// <summary>While the game is loading, the menu can't be opened.</summary>
    public void SetPaused(bool to) => _paused = to;

    /// <summary>A player lost: who can't resign any more isn't asked to.</summary>
    public void OnGameLost()
    {
        if (_mainPage.Visible || _resignPage.Visible)
            ShowMainPage();
    }

    private void Open()
    {
        ShowMainPage();
        Visible = true;
        Toggled(true);
    }

    private void Close()
    {
        SaveSettings();
        Visible = false;
        Toggled(false);
    }

    private void ShowMainPage()
    {
        SaveSettings();
        _resignButton.Visible = _localPlayer.CanResign().IsValid;
        ShowPage(_mainPage, "Menu");
    }

    private void ShowSettingsPage() => ShowPage(_settingsPage, "Settings");

    private void ShowResignPage() => ShowPage(_resignPage, "Resign");

    private void ShowPage(Control page, string title)
    {
        _title.Text = title;
        _mainPage.Visible = page == _mainPage;
        _settingsPage.Visible = page == _settingsPage;
        _resignPage.Visible = page == _resignPage;
    }

    private void SaveSettings()
    {
        if (_settingsPage.Visible)
            Config.Instance.Save();
    }

    private void OnResignConfirmed()
    {
        Close();
        Resigned();
    }
}
