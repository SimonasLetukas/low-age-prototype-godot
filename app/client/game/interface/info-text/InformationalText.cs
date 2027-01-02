using System;
using System.Linq;
using Godot;

public partial class InformationalText : Control
{
    public enum InfoTextType
    {
        Default,
        Selected,
        SelectedMovement,
        SelectedAttack,
        SelectedTarget,
        Placing,
        PlacingRotatable,
    }

    private Vector2 _textSize = new(300, 20);
    private VBoxContainer _vBoxContainer = null!;
    private bool _hintsHidden;
    
    public override void _Ready()
    {
        _vBoxContainer = GetNode<VBoxContainer>(nameof(VBoxContainer));

        UpdateHintsVisibility();
        SwitchToDefault();

        ClientState.Instance.MovementAttackOverlayChanged += OnMovementAttackOverlayChanged;
        ClientState.Instance.ValidationError += OnValidationError;
        Config.Instance.ShownPreferenceChanged += UpdateHintsVisibility;
    }

    public override void _ExitTree()
    {
        ClientState.Instance.MovementAttackOverlayChanged -= OnMovementAttackOverlayChanged;
        ClientState.Instance.ValidationError -= OnValidationError;
        Config.Instance.ShownPreferenceChanged -= UpdateHintsVisibility;

        base._ExitTree();
    }

    public override void _Process(double delta)
    {
        Position = GetGlobalMousePosition();
    }

    public void SwitchTo(InfoTextType type, EntityNode? entity = null)
    {
        Reset();

        var executionAllowed = entity is null || entity.Context.Game.LocalPlayer!.Owns(entity.Entity);
        
        switch (type)
        {
            case InfoTextType.Default:
                AddText($"Left-click: select");
                AddText($"{GetInput(Constants.Input.FocusSelection)}: focus selection");
                AddText($"{GetInput(Constants.Input.Menu)}: menu");
                break;
            case InfoTextType.Selected:
                AddText($"Left-click: select");
                AddText($"{GetInput(Constants.Input.FocusSelection)}: focus selection");
                break;
            case InfoTextType.SelectedMovement:
                AddText($"Left-click: select");
                if (executionAllowed) 
                    AddText($"Right-click: move");
                AddText($"{GetInput(Constants.Input.FocusSelection)}: focus selection");
                AddText($"{GetInput(Constants.Input.MovementAttackToggle)}: switch to attack");
                break;
            case InfoTextType.SelectedAttack:
                AddText($"Left-click: select");
                if (executionAllowed) 
                    AddText($"Right-click: attack");
                AddText($"{GetInput(Constants.Input.FocusSelection)}: focus selection");
                AddText($"{GetInput(Constants.Input.MovementAttackToggle)}: switch to movement");
                break;
            case InfoTextType.SelectedTarget:
                AddText($"Left-click: cancel");
                if (executionAllowed) 
                    AddText($"Right-click: execute");
                AddText($"{GetInput(Constants.Input.FocusSelection)}: focus selection");
                break;
            case InfoTextType.PlacingRotatable:
                AddText($"Left-click: cancel");
                if (executionAllowed) 
                    AddText($"Right-click: place");
                AddText($"{GetInput(Constants.Input.Rotate)}: rotate clockwise");
                AddText($"{GetInput(Constants.Input.RepeatPlacement)}: repeated placement");
                break;
            case InfoTextType.Placing:
                AddText($"Left-click: cancel");
                if (executionAllowed) 
                    AddText($"Right-click: place");
                AddText($"{GetInput(Constants.Input.RepeatPlacement)}: repeated placement");
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(type), type, null);
        }
        
        AddText($"{GetInput(Constants.Input.NextTurn)}: next actor or turn");
        AddText($"{GetInput(Constants.Input.Flatten)}: flat mode");
    }
    
    /// <summary>Hides the hints whatever the setting says (e.g. under the menu).</summary>
    public void SetHintsHidden(bool to)
    {
        _hintsHidden = to;
        UpdateHintsVisibility();
    }

    public void SwitchToDefault()
    {
        SwitchTo(InfoTextType.Default);
    }

    /// <summary>Only the hints: errors are shown without them too.</summary>
    private void UpdateHintsVisibility()
        => _vBoxContainer.Visible = Config.Instance.ShowHints && _hintsHidden is false;

    private void Reset()
    {
        foreach (var child in _vBoxContainer.GetChildren()) 
            child.QueueFree();
    }
    
    private static string GetInput(string id) => InputMap.ActionGetEvents(id).First().AsText();

    private void AddText(string text)
    {
        var row = Text.Instance();
        row.Text = $"[center]{text}";
        row.IsBrighter = true;
        row.HasOutline = true;
        row.CustomMinimumSize = _textSize;
        row.Size = _textSize;
        row.SetFontSize(16);
        _vBoxContainer.AddChild(row);
    }

    private void OnMovementAttackOverlayChanged(EntityNode selectedEntity) => SwitchTo(
        ClientState.Instance.AttackToggled 
            ? InfoTextType.SelectedAttack 
            : InfoTextType.SelectedMovement, 
        selectedEntity);

    private void OnValidationError(string message) => ValidationErrorText.InstantiateAsChild(message, this);
}
