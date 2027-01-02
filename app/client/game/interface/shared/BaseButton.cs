using System;
using Godot;

public partial class BaseButton : TextureRect
{
    [Export] public Texture2D Icon { get; set; }
    [Export] public Texture2D TextureNormal { get; set; }
    [Export] public Texture2D TextureClicked { get; set; }
    
    public event Action<bool> Hovering = delegate { };
    public event Action Clicked = delegate { };
    
    public bool IsSelected { get; private set; } = false;
    public bool IsDisabled { get; private set; } = false;

    protected Color TintColor = new("e0d1bf");
    protected Color AlternativeTintColor = new("c1d7df");

    /// <summary>Of what the player can't pay for.</summary>
    private static readonly Color UnaffordableTintColor = new("ff5a4a");

    protected TextureRect TextureRect = null!;

    private bool _isTinted = true;
    private bool _isUnaffordable;
    
    public override void _Ready()
    {
        TextureRect = GetNode<TextureRect>(nameof(Godot.TextureRect));
        
        SetIcon(Icon);

        Connect("mouse_entered", new Callable(this, nameof(OnBaseButtonMouseEntered)));
        Connect("mouse_exited", new Callable(this, nameof(OnBaseButtonMouseExited)));
    }

    public override void _GuiInput(InputEvent inputEvent)
    {
        base._GuiInput(inputEvent);
        
        if (IsDisabled)
            return;
        
        if (inputEvent.IsActionPressed(Constants.Input.MouseLeft))
            SetClicked(true);
        
        if (inputEvent.IsActionReleased(Constants.Input.MouseLeft) is false) 
            return;
        
        SetClicked(false);
        Clicked();
    }

    public void SetDisabled(bool to)
    {
        IsDisabled = to;
        DisableVisually(IsDisabled);
    }
    
    public void SetSelected(bool to)
    {
        IsSelected = to;
        Highlight(IsSelected);
    }

    public bool SetHovering(bool to)
    {
        if (ClientState.Instance.UiLoading)
            return false;
        
        if (to is false)
            SetClicked(false);
        
        if (IsSelected)
            return false;
        
        Highlight(to);
        return true;
    }

    public void SetTint(bool to)
    {
        _isTinted = to;
        UpdateTint();
    }

    /// <summary>Red while the player lacks the resources for it, whatever its tint otherwise.</summary>
    protected void SetUnaffordable(bool to)
    {
        _isUnaffordable = to;
        UpdateTint();
    }

    private void UpdateTint()
    {
        TextureRect.SelfModulate = _isUnaffordable ? UnaffordableTintColor
            : _isTinted ? TintColor
            : AlternativeTintColor;
    }

    public void SetIcon(Texture2D icon)
    {
        Icon = icon;
        GetNode<TextureRect>(nameof(Godot.TextureRect)).Texture = icon;
        GetNode<TextureRect>($"{nameof(Godot.TextureRect)}/Shadow").Texture = icon;
    }
    
    protected virtual void SetClicked(bool to)
    {
        Texture = to switch
        {
            true => TextureClicked,
            false => TextureNormal
        };
    }

    protected void Highlight(bool to)
    {
        if (Material is ShaderMaterial shaderMaterial) 
            shaderMaterial.SetShaderParameter("draw_outline", to);
    }
    
    protected void DisableVisually(bool to)
    {
        if (Material is ShaderMaterial shaderMaterial) 
            shaderMaterial.SetShaderParameter("disabled", to);

        TextureRect.Modulate = new Color(Colors.White, to ? 0.5f : 1);
    }
    
    /// <summary>Leaving it is always told, also once it is selected (or the one told would think it is still hovered).</summary>
    private void SetHoveringInternal(bool to)
    {
        var success = SetHovering(to);
        if (success || to is false)
            Hovering(to);
    }

    private void OnBaseButtonMouseEntered() => SetHoveringInternal(true);

    private void OnBaseButtonMouseExited() => SetHoveringInternal(false);
}
