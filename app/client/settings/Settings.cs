using System;
using System.Collections.Generic;
using Godot;

public partial class Settings : Control
{
    public const string ScenePath = @"res://app/client/settings/Settings.tscn";
    public static Settings Instance() => CachedResources.Instantiate<Settings>(ScenePath);
    
    public event Action<FactionId> FactionSelected = delegate { };

    private const int DoubleScale = 2;
    
    private FactionSelection _factionSelection = null!;
    private OptionButton _animationSelection = null!;
    private OptionButton _aiSpeedSelection = null!;
    private OptionButton _interfaceScaleSelection = null!;
    private CheckBox _bigCursorToggle = null!;
    private CheckBox _showHintsToggle = null!;
    private CheckBox _connectTerrain = null!;
    
    private CheckBox _researchToggle = null!;
    private CheckBox _sameTeamCombat = null!;
    private CheckBox _deterministicInitiative = null!;
    private CheckBox _lineOfSight = null!;
    private OptionButton _startingSetup = null!;

    private Button _defaultGameplay = null!;
    private Button _backButton = null!;
    
    public override void _Ready()
    {
        _factionSelection = (FactionSelection)FindChild("Faction")!;
        _animationSelection = (OptionButton)FindChild("Animation")!; 
        _aiSpeedSelection = (OptionButton)FindChild("Ai")!;
        _interfaceScaleSelection = (OptionButton)FindChild("Scale")!;
        _bigCursorToggle = (CheckBox)FindChild("BigCursor")!;
        _showHintsToggle = (CheckBox)FindChild("ShowHints")!;
        _connectTerrain = (CheckBox)FindChild("ConnectTerrain")!;
        
        _researchToggle = (CheckBox)FindChild("Research")!;
        _sameTeamCombat = (CheckBox)FindChild("AllowSameTeamCombat")!;
        _deterministicInitiative = (CheckBox)FindChild("DeterministicInitiative")!;
        _lineOfSight = (CheckBox)FindChild("LineOfSight")!;
        _startingSetup = (OptionButton)FindChild("Setup")!;
        
        _defaultGameplay = (Button)FindChild("DefaultGameplay")!;
        _backButton = (Button)FindChild("Back")!;

        _factionSelection.FactionSelected += OnFactionSelected;
        _animationSelection.Connect("item_selected", new Callable(this, nameof(OnAnimationSpeedSelected)));
        _aiSpeedSelection.Connect("item_selected", new Callable(this, nameof(OnAiSpeedSelected)));
        _interfaceScaleSelection.Connect("item_selected", new Callable(this, nameof(OnInterfaceScaleSelected)));
        _bigCursorToggle.Connect(nameof(_bigCursorToggle.Pressed).ToLower(), new Callable(this, nameof(OnCursorSizeToggled)));
        _showHintsToggle.Connect(nameof(_showHintsToggle.Pressed).ToLower(), new Callable(this, nameof(OnShowHintsToggled)));
        _connectTerrain.Connect(nameof(_connectTerrain.Pressed).ToLower(), new Callable(this, nameof(OnConnectTerrainToggled)));
        
        _researchToggle.Connect(nameof(_researchToggle.Pressed).ToLower(), new Callable(this, nameof(OnResearchToggled)));
        _sameTeamCombat.Connect(nameof(_sameTeamCombat.Pressed).ToLower(), new Callable(this, nameof(OnSameTeamCombatToggled)));
        _deterministicInitiative.Connect(nameof(_deterministicInitiative.Pressed).ToLower(), new Callable(this, nameof(OnDeterministicInitiativeToggled)));
        _lineOfSight.Connect(nameof(_lineOfSight.Pressed).ToLower(), new Callable(this, nameof(OnLineOfSightToggled)));
        _startingSetup.Connect("item_selected", new Callable(this, nameof(OnStartingSetupSelected)));

        _defaultGameplay.Connect(nameof(_defaultGameplay.Pressed).ToLower(), new Callable(this, nameof(OnDefaultGameplayPressed)));
        _backButton.Connect(nameof(_backButton.Pressed).ToLower(), new Callable(this, nameof(OnBackPressed)));
        
        _factionSelection.SetSelectedFaction(Config.Instance.StartingFaction);
        _animationSelection.Selected = (int)Config.Instance.AnimationSpeed;
        _aiSpeedSelection.Selected = (int)Config.Instance.AiSpeed;
        _interfaceScaleSelection.Selected = _interfaceScaleSelection.GetItemIndex(Config.Instance.InterfaceScale);
        _bigCursorToggle.ButtonPressed = Config.Instance.LargeCursor;
        _showHintsToggle.ButtonPressed = Config.Instance.ShowHints;
        _connectTerrain.ButtonPressed = Config.Instance.ConnectTerrain;

        foreach (var setup in StartingSetups)
        {
            _startingSetup.AddItem(setup.DisplayName);
            _startingSetup.SetItemTooltip(_startingSetup.ItemCount - 1, setup.Description);
        }

        InitializeGameplaySettings();

        InterfaceScaler.Instance.ScaleChanged += ShowInterfaceScale;
        ShowInterfaceScale();
    }

    /// <summary>The setups a game can start with: every faction has the same ones.</summary>
    private static IList<StartingSetup> StartingSetups => ContentData.Instance.Blueprint.Factions[0].StartingSetups;

    public override void _ExitTree()
    {
        _factionSelection.FactionSelected -= OnFactionSelected;
        InterfaceScaler.Instance.ScaleChanged -= ShowInterfaceScale;
    }

    private void InitializeGameplaySettings()
    {
        _researchToggle.ButtonPressed = Config.Instance.ResearchEnabled;
        _sameTeamCombat.ButtonPressed = Config.Instance.AllowSameTeamCombat;
        _deterministicInitiative.ButtonPressed = Config.Instance.DeterministicInitiative;
        _lineOfSight.ButtonPressed = Config.Instance.UseLineOfSight;
        _startingSetup.Selected = StartingSetups.IndexOf(
            ContentData.Instance.Blueprint.Factions[0].GetStartingSetup(Config.Instance.StartingSetup));
    }

    private void OnAnimationSpeedSelected(int index) => Config.Instance.AnimationSpeed = (Config.AnimationSpeeds)index;

    private void OnAiSpeedSelected(int index) => Config.Instance.AiSpeed = (Config.AiSpeeds)index;

    private void OnInterfaceScaleSelected(int index)
    {
        Config.Instance.InterfaceScale = _interfaceScaleSelection.GetItemId(index);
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

    private void OnCursorSizeToggled() => Config.Instance.LargeCursor = _bigCursorToggle.IsPressed();
    
    private void OnShowHintsToggled() => Config.Instance.ShowHints = _showHintsToggle.IsPressed();
    
    private void OnConnectTerrainToggled() => Config.Instance.ConnectTerrain = _connectTerrain.IsPressed();
    
    private void OnResearchToggled() => Config.Instance.ResearchEnabled = _researchToggle.IsPressed();
    
    private void OnSameTeamCombatToggled() => Config.Instance.AllowSameTeamCombat = _sameTeamCombat.IsPressed();
    
    private void OnDeterministicInitiativeToggled() => Config.Instance.DeterministicInitiative = _deterministicInitiative.IsPressed();
    
    private void OnLineOfSightToggled() => Config.Instance.UseLineOfSight = _lineOfSight.IsPressed();

    private void OnStartingSetupSelected(int index) => Config.Instance.StartingSetup = StartingSetups[index].Id;

    private void OnDefaultGameplayPressed()
    {
        Config.Instance.SetGameplayDefaults();
        InitializeGameplaySettings();
    }
    
    private void OnBackPressed()
    {
        Config.Instance.Save();
        Visible = false;
    }

    private void OnFactionSelected(FactionId faction) => FactionSelected(faction);
}
