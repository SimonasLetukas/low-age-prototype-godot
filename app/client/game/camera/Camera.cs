using Godot;
using System.Collections.Generic;

public partial class Camera : Camera2D
{
    [Export(PropertyHint.Range, "-200,100,5")] public int HorizontalLimitMargin { get; set; } = 30;
    [Export(PropertyHint.Range, "-200,100,5")] public int VerticalLimitMargin { get; set; } = 5;
    [Export(PropertyHint.Range, "1,10,1")] public int MapScrollMargin { get; set; } = 5;
    [Export] public bool MapScrollOnBoundaryEnabled { get; set; } = false;
    [Export(PropertyHint.Range, "100,3000,100")] public int MapScrollSpeed { get; set; } = 1800;
    [Export(PropertyHint.Range, "1,10,1")] public int MapLimitElasticity { get; set; } = 6;

    private readonly Dictionary<ZoomLevel, int> _timesPerZoomLevel = new()
    {
        { ZoomLevel.VeryClose, 8 }, { ZoomLevel.Close, 4 }, { ZoomLevel.Medium, 2 }, //{ ZoomLevel.Far, 1 }
    };
    private const ZoomLevel LastZoomLevel = ZoomLevel.Medium;
    private ZoomLevel _currentZoomLevel = ZoomLevel.Medium;
    private int _mapWidthPixels = 1;
    private int _mapHeightPixels = 2;
    private int _limitLeft;
    private int _limitRight;
    private int _limitTop;
    private int _limitBottom;
    private Vector2 _viewportSize;
    private bool _cameraIsMoving = false;
    
    private TurnFlow<Core.Actor> _turnFlow = null!;
    private bool _mouseIsOnUi;
    private bool _paused;

    public override void _Ready()
    {
        _viewportSize = GetViewportRect().Size;
        GetViewport().SizeChanged += OnViewportSizeChanged;

        Position = new Vector2((float)_mapWidthPixels / 2, (float)_mapHeightPixels / 2);
        UpdateZoom(true);
        
        if (Log.DebugEnabled)
        {
            Log.Info(nameof(Camera), nameof(_Ready), $"Map width '{_mapWidthPixels}'");
            Log.Info(nameof(Camera), nameof(_Ready), $"Map height '{_mapHeightPixels}'");
            Log.Info(nameof(Camera), nameof(_Ready), $"Camera position '{Position}'");
        }

        SetLimits();

        _turnFlow = this.GetGameContext().TurnFlow;

        _turnFlow.WhenInitiativeActionStarted += OnCoreWhenActionStarted;
    }

    public override void _ExitTree()
    {
        _turnFlow.WhenInitiativeActionStarted -= OnCoreWhenActionStarted;
        GetViewport().SizeChanged -= OnViewportSizeChanged;
        
        base._ExitTree();
    }

    // TODO force camera / map / unit positions into discrete values so that weird artifacts are avoided
    public override void _Process(double delta)
    {
        var deltaF = (float)delta;
        if (_cameraIsMoving)
        {
            return;
        }
        
        ClampPositionToBoundaries(deltaF);
        
        var moveVector = Vector2.Zero;
        var mousePos = GetViewport().GetMousePosition();
        
        if (MovedLeft(mousePos)) moveVector.X -= 1;
        if (MovedRight(mousePos)) moveVector.X += 1;
        if (MovedUp(mousePos)) moveVector.Y -= 1;
        if (MovedDown(mousePos)) moveVector.Y += 1;
            
        if (mousePos.Length() > 0) 
            GlobalTranslate((moveVector.Normalized() * deltaF * MapScrollSpeed) / Zoom.X);
    }

    public void SetMapSize(Vector2 mapSize)
    {
        _mapWidthPixels = Mathf.Max((int)mapSize.X, (int)mapSize.Y) * Constants.TileWidth;
        _mapHeightPixels = Mathf.Max((int)mapSize.X, (int)mapSize.Y) * Constants.TileHeight;
        Position = new Vector2((float)_mapWidthPixels / 2, (float)_mapHeightPixels / 2);
        SetLimits();
    }

    /// <summary>While paused, the player can't zoom; it still follows the game.</summary>
    public void SetPaused(bool to) => _paused = to;

    internal void OnMouseDragged(Vector2 by) => Position += by / Zoom;

    internal void OnMouseTakingControl(bool flag) => _cameraIsMoving = flag;

    internal void OnInterfaceMouseEntered() => _mouseIsOnUi = true;

    internal void OnInterfaceMouseExited() => _mouseIsOnUi = false;

    private void SetLimits()
    {
        _limitLeft = HorizontalLimitMargin * -1;
        _limitRight = _mapWidthPixels + HorizontalLimitMargin;
        _limitTop = (VerticalLimitMargin * -1) - 25;
        _limitBottom = _mapHeightPixels + VerticalLimitMargin;
    }
    
    /// <summary>
    /// The zoom follows the wheel only over the map: not while the mouse is on the interface, nor when the interface used
    /// the wheel (e.g. to scroll a panel).
    /// </summary>
    public override void _UnhandledInput(InputEvent inputEvent)
    {
        base._UnhandledInput(inputEvent);

        if (_paused || _mouseIsOnUi)
            return;

        if (inputEvent.IsActionPressed("ui_zoom_in") && _currentZoomLevel is not ZoomLevel.VeryClose)
            ZoomIn();
        else if (inputEvent.IsActionPressed("ui_zoom_out") && _currentZoomLevel is not LastZoomLevel)
            ZoomOut((float)GetProcessDeltaTime());
    }

    private void ZoomIn()
    {
        _currentZoomLevel++;
        UpdateZoom(true);
    }

    private void ZoomOut(float delta)
    {
        _currentZoomLevel--;
        UpdateZoom(false);
        ClampPositionToBoundaries(delta);
    }

    private void UpdateZoom(bool zoomingIn)
    {
        var targetZoom = GetTargetZoom();
        var zoomTween = CreateTween();
        zoomTween.TweenProperty(this, "zoom", targetZoom, 0.1f)
            .FromCurrent()
            .SetTrans(Tween.TransitionType.Quad)
            .SetEase(Tween.EaseType.InOut)
            .Finished += OnZoomTweenCompleted;

        if (zoomingIn is false) 
            return;

        PositionSmoothingEnabled = false;
        var targetPosition = GetGlobalMousePosition();
        var positionTween = CreateTween();
        positionTween.TweenProperty(this, "position", targetPosition, 0.1f)
            .FromCurrent()
            .SetTrans(Tween.TransitionType.Quad)
            .SetEase(Tween.EaseType.InOut);
    }

    /// <summary>The zoom level's, whatever the size of the interface (see <see cref="InterfaceScaler"/>).</summary>
    private Vector2 GetTargetZoom() => Vector2.One * _timesPerZoomLevel[_currentZoomLevel] / GetWindow().ContentScaleFactor;

    /// <summary>The window's size changed, or the interface's.</summary>
    private void OnViewportSizeChanged()
    {
        _viewportSize = GetViewportRect().Size;
        Zoom = GetTargetZoom();
    }

    private void OnZoomTweenCompleted()
    {
        _viewportSize = GetViewportRect().Size;
        PositionSmoothingEnabled = true;
    }

    private void ClampPositionToBoundaries(float delta)
    {
        var newPosition = new Vector2(Position.X, Position.Y);
        
        if (GetCurrentLeftBoundary() < _limitLeft) 
            newPosition.X += (_limitLeft - GetCurrentLeftBoundary()) * delta * MapLimitElasticity;
        else if (GetCurrentRightBoundary() > _limitRight)
            newPosition.X -= (GetCurrentRightBoundary() - _limitRight) * delta * MapLimitElasticity;
        
        if (GetCurrentTopBoundary() < _limitTop)
            newPosition.Y += (_limitTop - GetCurrentTopBoundary()) * delta * MapLimitElasticity;
        else if (GetCurrentBottomBoundary() > _limitBottom)
            newPosition.Y -= (GetCurrentBottomBoundary() - _limitBottom) * delta * MapLimitElasticity;

        Position = newPosition;
    }

    private float GetCurrentLeftBoundary() => Position.X - ((_viewportSize.X / 2) / Zoom.X);

    private float GetCurrentRightBoundary() => Position.X + ((_viewportSize.X / 2) / Zoom.X);

    private float GetCurrentTopBoundary() => Position.Y - ((_viewportSize.Y / 2) / Zoom.Y);

    private float GetCurrentBottomBoundary() => Position.Y + ((_viewportSize.Y / 2) / Zoom.Y);

    private bool MovedLeft(Vector2 mousePos)
    {
        if (GetCurrentLeftBoundary() >= _limitLeft) return false;
        if (mousePos.X < MapScrollMargin && MapScrollOnBoundaryEnabled) return true;
        return false;
    }
    
    private bool MovedRight(Vector2 mousePos)
    {
        if (GetCurrentRightBoundary() >= _limitRight) return false;
        if (mousePos.X > _viewportSize.X - MapScrollMargin && MapScrollOnBoundaryEnabled) return true;
        return false;
    }
    
    private bool MovedUp(Vector2 mousePos)
    {
        if (GetCurrentTopBoundary() >= _limitTop) return false;
        if (mousePos.Y < MapScrollMargin && MapScrollOnBoundaryEnabled) return true;
        return false;
    }
    
    private bool MovedDown(Vector2 mousePos)
    {
        if (GetCurrentBottomBoundary() >= _limitBottom) return false;
        if (mousePos.Y > _viewportSize.Y - MapScrollMargin && MapScrollOnBoundaryEnabled) return true;
        return false;
    }

    /// <summary>Moves the camera to the node.</summary>
    public void FocusOn(Node2D node)
    {
        var tween = CreateTween();
        tween.TweenProperty(this, "global_position", node.GlobalPosition, 0.1f)
            .FromCurrent()
            .SetTrans(Tween.TransitionType.Quad)
            .SetEase(Tween.EaseType.InOut);
    }

    /// <summary>The camera goes to the actor starting its action if the local player sees it (their own always).</summary>
    private void OnActionStarted(ActorNode actor)
    {
        if (actor.Context.Game.LocalPlayer!.Sees(actor.Entity) is false)
            return;

        FocusOn(actor);
    }

    private enum ZoomLevel
    {
        // Far,
        Medium,
        Close,
        VeryClose
    }

    private void OnCoreWhenActionStarted(Core.Actor actor) => OnActionStarted((ActorNode)actor.ToNode());
}
