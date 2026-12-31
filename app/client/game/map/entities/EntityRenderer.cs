using System;
using System.Collections.Generic;
using Godot;
using LowAgeCommon;
using LowAgeVisualData;
using Area = LowAgeCommon.Area;

public partial class EntityRenderer : Node2D, IEquatable<EntityRenderer>
{
    public enum SortTypes
    {
        Point,
        Line
    }

    public Guid InstanceId => _parentEntity?.InstanceId ?? Guid.NewGuid();
    public bool Registered { get; set; } = false;
    public bool IsDynamic { get; private set; } = false;
    public Rect2 SpriteBounds { get; private set; }
    public SortTypes SortType { get; private set; } = SortTypes.Point;
    public Vector2 SpriteSize => _sprite.Texture.GetSize();
    public int YHighGroundOffset { get; private set; } = 0;

    public readonly List<EntityRenderer> StaticDependencies = [];
    public readonly List<EntityRenderer> DynamicDependencies = [];

    private readonly Vector2 _padding = new(2, 2);
    
    private Color _outlineColorNormal = new(Constants.Palette.Highlight.Green);
    private Color _outlineColorEnemy = new(Constants.Palette.Highlight.Red);
    
    private EntityNode? _parentEntity;
    private Area _entityRelativeSize;
    
    private Vector2 _topOrigin;
    private Vector2 _bottomOrigin;

    private Node2D _debugVisuals = null!;
    private Sprite2D _topOriginSprite = null!;
    private Sprite2D _bottomOriginSprite = null!;
    private RichTextLabel _zIndexText = null!;

    private Node2D _spriteContainer = null!;
    private Sprite2D _sprite = null!;
    private Sprite2D? _overlay;
    private Vector2 _overlayAnchor;
    private bool _spriteShown;
    private bool _highlighted;
    private bool _liesOnGround;
    private bool _isAboveOverlays;
    private FrameLoop? _frames;
    private float _opacity = 1;
    private FrameLoop? _overlayFrames;
    private Tween? _transition;
    private Vector2Int _entitySize = Vector2Int.One;
    private TextureRect _icon = null!;
    private readonly Vector2 _iconOffset = new(-4, -5);

    private Area2D _area = null!;
    private Rect2 _previousSpriteBounds = new();

    private EntityNode? _entityBelow = null;
    private EntityRenderer? _clingsTo;
    private bool _isOnHighGround = false;

    public Vector2 AsPoint => SortType is SortTypes.Point 
        ? _topOrigin 
        : (_topOrigin + _bottomOrigin) / 2;

    private float SortingLineCenterHeight => SortType is SortTypes.Point
        ? _topOrigin.Y
        : (_topOrigin.Y + _bottomOrigin.Y) / 2;

    public override void _Ready()
    {
        _debugVisuals = GetNode<Node2D>($"Debug");
        _topOriginSprite = GetNode<Sprite2D>("Debug/OriginTop");
        _bottomOriginSprite = GetNode<Sprite2D>("Debug/OriginBottom");
        _zIndexText = GetNode<RichTextLabel>($"Debug/{nameof(RichTextLabel)}");
        _spriteContainer = GetNode<Node2D>($"SpriteContainer");
        _sprite = GetNode<Sprite2D>($"SpriteContainer/{nameof(Sprite2D)}");
        _icon = GetNode<TextureRect>($"Icon");
        _area = GetNode<Area2D>(nameof(Area2D));

        _icon.Texture = null;
        _debugVisuals.Visible = Log.VerboseDebugEnabled;
        SetProcess(false);

        ClientState.Instance.WhenFlattenedChanged += OnWhenFlattenedChanged;
    }

    public override void _ExitTree()
    {
        base._ExitTree();
        
        ClientState.Instance.WhenFlattenedChanged -= OnWhenFlattenedChanged;
    }

    public void Initialize(EntityNode parentEntity, bool isDynamic)
    {
        _parentEntity = parentEntity;
        ZIndex = 0;
        IsDynamic = isDynamic;

        var entityRelativeSize = parentEntity.RelativeSize;
        SortType = entityRelativeSize.Size.X == entityRelativeSize.Size.Y ? SortTypes.Point : SortTypes.Line;
        
        AdjustToRelativeSize(entityRelativeSize);
        SetSpriteVisibility(true);
    }

    public void SetSpriteVisibility(bool to)
    {
        _spriteContainer.Visible = to;
        _spriteShown = to;
        
        if (_sprite.Material is not ShaderMaterial spriteShaderMaterial) 
            return;
        UpdateOutlineDrawn();

        if (_parentEntity is null)
            return;

        var isAlly = Players.Instance.IsCurrentPlayerAllyTo(_parentEntity.Player);
        spriteShaderMaterial.SetShaderParameter("outline_color", isAlly 
            ? _outlineColorNormal 
            : _outlineColorEnemy);
    }

    public void SetIconVisibility(bool to) => _icon.Visible = to;

    public void MakeDynamic() => IsDynamic = true;
    public void MakeStatic() => IsDynamic = false;

    public void SetOutline(bool to)
    {
        _highlighted = to;
        if (_sprite.Material is not ShaderMaterial spriteShaderMaterial) 
            return;
        
        spriteShaderMaterial.SetShaderParameter("change_outline_color", to);
        UpdateOutlineDrawn();
    }

    /// <summary>
    /// It lies on the ground, like a patch: outlined only while highlighted (hovered or selected,
    /// <see cref="SetOutline"/>), and on low ground drawn on the terrain, below everything the map lays over it and every
    /// entity; on high ground above what provides it.
    /// </summary>
    /// <param name="isAboveOverlays">Whether it is drawn above all of them instead
    /// (<see cref="EntityVisual.AboveMapOverlays"/>).</param>
    public void LieOnGround(bool isAboveOverlays)
    {
        _liesOnGround = true;
        _isAboveOverlays = isAboveOverlays;
        UpdateOutlineDrawn();
        UpdateGroundZIndex();
    }

    private void UpdateGroundZIndex()
    {
        if (_liesOnGround is false)
            return;

        _spriteContainer.ZAsRelative = _isAboveOverlays is false && _isOnHighGround;
        _spriteContainer.ZIndex = _isAboveOverlays ? Constants.OnTopZIndex
            : _isOnHighGround ? 0
            : Constants.GroundZIndex;
    }

    private void UpdateOutlineDrawn() => (_sprite.Material as ShaderMaterial)?.SetShaderParameter("draw_outline",
        _spriteShown && (_liesOnGround is false || _highlighted));

    public void SetTintColor(Color color)
    {
        if (_sprite.Material is ShaderMaterial shaderMaterial)
            shaderMaterial.SetShaderParameter("tint_color", color);
    }

    public void SetTintAmount(float amount)
    {
        if (_sprite.Material is ShaderMaterial shaderMaterial)
            shaderMaterial.SetShaderParameter("tint_effect_factor", amount);
    }

    public void SetAlphaAmount(float amount) => _sprite.Modulate = new Color(Colors.White, amount);

    /// <summary>
    /// Draws the sprite's image; an animated one loops its frames from the phase (see <see cref="FrameLoop"/>), except
    /// while a saved game loads.
    /// </summary>
    public void SetSprite(Sprite sprite, int phase)
    {
        _frames = new FrameLoop(SpriteSheet.FramesOf(sprite.Image, sprite.Frames), sprite.FrameSeconds, phase);
        _opacity = sprite.Opacity;
        if (_spriteContainer.Modulate.A > 0)
            _spriteContainer.Modulate = new Color(Colors.White, _opacity);
        _sprite.Texture = _frames.Current;
        _icon.Texture = _frames.Current;

        _sprite.RegionRect = new Rect2(_padding * -1, SpriteSize + (_padding * 2));
        
        UpdateSpriteBounds();
        UpdateProcessing();
    }

    public override void _Process(double delta)
    {
        if (_parentEntity?.Context.Session.LoadingSavedGame is true)
            return;

        if (_frames?.Advance(delta) is { } frame)
            _sprite.Texture = frame;
        if (_overlay is not null && _overlayFrames?.Advance(delta) is { } overlayFrame)
            _overlay.Texture = overlayFrame;
    }

    private void UpdateProcessing() => SetProcess(_frames?.IsAnimated is true || _overlayFrames?.IsAnimated is true);

    /// <summary>Not shown until it appears (<see cref="Appear"/>).</summary>
    public void HideUntilAppearing() => _spriteContainer.Modulate = Colors.Transparent;

    /// <summary>Shows it at its sprite's opacity, fading in by the transition (at once without one, or when asked).</summary>
    public void Appear(Transition? transition, bool atOnce)
    {
        _transition?.Kill();
        var seconds = TransitionTweens.Seconds(transition);
        if (atOnce || seconds <= 0)
        {
            _spriteContainer.Modulate = new Color(Colors.White, _opacity);
            return;
        }

        _spriteContainer.Modulate = Colors.Transparent;
        _transition = CreateTween();
        TransitionTweens.Ease(_transition.TweenMethod(Callable.From<float>(opacity => 
            _spriteContainer.Modulate = new Color(Colors.White, opacity)), 0f, _opacity, seconds), transition!);
    }

    /// <summary>
    /// Its entity is gone: the sprite moves to the keeper, keeping where it is drawn and its place in the drawing order,
    /// fades out by the transition, its frames looping on, and goes. Nothing to do without a transition (the sprite goes
    /// with its entity).
    /// </summary>
    public void Disappear(Transition? transition, Node keeper)
    {
        _transition?.Kill();
        var seconds = TransitionTweens.Seconds(transition);
        if (seconds <= 0)
            return;

        var container = _spriteContainer;
        var sprite = _sprite;
        var frames = _frames;
        var zIndex = AbsoluteZIndex(container);
        var opacity = container.Modulate.A;
        container.Reparent(keeper);
        container.ZAsRelative = false;
        container.ZIndex = zIndex;

        var played = 0.0;
        var tween = container.CreateTween();
        TransitionTweens.Ease(tween.TweenMethod(Callable.From<float>(progress =>
        {
            container.Modulate = new Color(Colors.White, opacity * (1 - progress));
            var now = progress * seconds;
            if (frames?.Advance(now - played) is { } frame)
                sprite.Texture = frame;
            played = now;
        }), 0f, 1f, seconds), transition!);
        tween.TweenCallback(Callable.From(container.QueueFree));
    }

    private static int AbsoluteZIndex(CanvasItem item)
    {
        var zIndex = 0;
        for (var current = item; current is not null; current = current.GetParent() as CanvasItem)
        {
            zIndex += current.ZIndex;
            if (current.ZAsRelative is false)
                break;
        }

        return zIndex;
    }

    /// <summary>How far its sprite is moved from where it stands, to cling to another's (see <see cref="Cling"/>).</summary>
    public Vector2 ClingOffset => _spriteContainer.Position;

    /// <summary>
    /// Its sprite is moved by the offset to cling to the other renderer's sprite (drawn in front of it), or back where it
    /// stands (none).
    /// </summary>
    public void Cling(Vector2 offset, EntityRenderer? to)
    {
        _spriteContainer.Position = offset;
        _clingsTo = to;
        UpdateSpriteBounds();
    }

    /// <summary>Where a pixel of the sprite's image (counted from its top-left) is drawn, mirrored with the sprite.</summary>
    public Vector2 GlobalPositionOfPixel(Vector2Int pixel) 
        => _sprite.ToGlobal(_sprite.Offset + _padding + pixel.ToGodotVector2() + new Vector2(0.5f, 0.5f));

    /// <summary>
    /// The centre pixel of what its sprite's image shows (its opaque pixels' bounds), counted from the image's top-left.
    /// </summary>
    public Vector2Int CentrePixel() => UsedRect() is { } used
        ? new Vector2Int(used.Position.X + used.Size.X / 2, used.Position.Y + used.Size.Y / 2)
        : new Vector2Int(0, 0);

    /// <summary>
    /// The top-centre pixel of what its sprite's image shows (its opaque pixels' bounds), counted from the image's
    /// top-left: where its head is, whatever its size.
    /// </summary>
    public Vector2Int TopCentrePixel() => UsedRect() is { } used
        ? new Vector2Int(used.Position.X + used.Size.X / 2, used.Position.Y)
        : new Vector2Int(0, 0);

    private Rect2I? UsedRect()
    {
        if (_sprite.Texture is not { } texture)
            return null;

        if (UsedRects.TryGetValue(texture, out var used) is false)
            UsedRects[texture] = used = texture.GetImage().GetUsedRect();
        return used;
    }

    /// <summary>The bounds of each sprite image's opaque pixels, by texture.</summary>
    private static readonly Dictionary<Texture2D, Rect2I> UsedRects = [];

    /// <summary>
    /// A copy of its sprite as it is drawn now, on low ground and fully opaque, for showing it elsewhere (its own material,
    /// so tinting it changes nothing here). The copy's origin is where the entity's would be.
    /// </summary>
    public (Node2D Copy, Sprite2D Sprite) CopySprite()
    {
        var copy = (Node2D)_spriteContainer.Duplicate();
        copy.Position = Vector2.Zero;
        copy.Modulate = Colors.White;
        copy.Visible = true;
        var sprite = copy.GetNode<Sprite2D>(nameof(Sprite2D));
        sprite.Position = Vector2.Zero;
        sprite.Material = (Material?)_sprite.Material?.Duplicate();
        return (copy, sprite);
    }

    /// <summary>Whether its image is flipped (a structure's side, see <see cref="FlipSprite"/>).</summary>
    public bool IsFlipped => _sprite.FlipH;

    /// <summary>Whether its sprite is mirrored (as drawn, a sprite faces right).</summary>
    public bool FacesLeft => _spriteContainer.Scale.X < 0;

    /// <summary>Turns its sprite towards the point, or away from it; as it is when the point is straight above or below.</summary>
    public void Face(Vector2 point, bool away)
    {
        if (Mathf.IsEqualApprox(point.X, GlobalPosition.X))
            return;

        var left = point.X < GlobalPosition.X != away;
        if (left != FacesLeft)
            AimSprite(GlobalPosition + (left ? Vector2.Left : Vector2.Right));
    }
    
    public void UpdateSpriteOffset(Vector2Int entitySize, Vector2 centerOffset)
    {
        _entitySize = entitySize;
        _sprite.Offset = OffsetFor(centerOffset) - _padding;
        UpdateOverlayOffset();
        UpdateSpriteBounds();
    }

    public void FlipSprite(bool to)
    {
        _sprite.FlipH = to;
        _icon.FlipH = to;
        UpdateOverlayOffset();
        
        UpdateSpriteBounds();
    }

    /// <summary>
    /// A mark's sprite, drawn with the entity's sprite (below or above it) and anchored like it: the anchor pixel stands
    /// in the centre of the entity's area, mirrored with the entity's sprite.
    /// </summary>
    public void ShowOverlay(Sprite sprite, bool below, int phase)
    {
        if (_overlay is null)
        {
            _overlay = new Sprite2D { Name = "Overlay", Centered = false };
            _spriteContainer.AddChild(_overlay);
        }

        _overlayFrames = new FrameLoop(SpriteSheet.FramesOf(sprite.Image, sprite.Frames), sprite.FrameSeconds, phase);
        _overlay.Texture = _overlayFrames.Current;
        _overlayAnchor = sprite.Anchor.ToGodotVector2();
        _spriteContainer.MoveChild(_overlay, below ? 0 : -1);
        UpdateOverlayOffset();
        UpdateProcessing();
    }

    public void HideOverlay()
    {
        _overlay?.QueueFree();
        _overlay = null;
        _overlayFrames = null;
        UpdateProcessing();
    }

    private void UpdateOverlayOffset()
    {
        if (_overlay is null)
            return;

        _overlay.FlipH = _sprite.FlipH;
        _overlay.Offset = OffsetFor(_sprite.FlipH
            ? new Vector2(_overlay.Texture.GetSize().X - _overlayAnchor.X, _overlayAnchor.Y)
            : _overlayAnchor);
    }

    /// <summary>Where an image is drawn so that its anchor pixel stands in the centre of the entity's area.</summary>
    private Vector2 OffsetFor(Vector2 anchor)
    {
        const int quarterWidth = Constants.TileWidth / 4;
        const int quarterHeight = Constants.TileHeight / 4;
        var offsetFromX = (_entitySize.X - 1) * new Vector2(quarterWidth, quarterHeight);
        var offsetFromY = (_entitySize.Y - 1) * new Vector2(quarterWidth * -1, quarterHeight);
        return anchor * -1 + offsetFromX + offsetFromY;
    }

    public void AimSprite(Vector2 target)
    {
        _spriteContainer.Scale = GlobalPosition.X > target.X
            ? new Vector2(-1, _spriteContainer.Scale.Y)
            : new Vector2(1, _spriteContainer.Scale.Y);
        
        UpdateSpriteBounds();
    }

    public void AdjustToRelativeSize(Area entityRelativeSize)
    {
        _entityRelativeSize = entityRelativeSize;
        UpdateOrigins();
    }

    public void UpdateOrigins()
    {
        var position = _entityRelativeSize.Start;
        var entitySize = _entityRelativeSize.Size;
        var xBiggerThanY = entitySize.X > entitySize.Y;

        var px = position.X;
        var py = position.Y;
        var sx = entitySize.X;
        var sy = entitySize.Y;
        
        const int widthStep = Constants.TileWidth / 2;
        const int heightStep = Constants.TileHeight / 2;
        
        _topOrigin = GlobalPosition + (SortType is SortTypes.Point
            ? entitySize.X > 1 ? new Vector2(0, (entitySize.X - 1) * heightStep) : Vector2.Zero
            : new Vector2(
                (xBiggerThanY ? (sy - px) * -1 : sx - py) * widthStep, 
                ((xBiggerThanY ? sy + px : sx + py) - 1) * heightStep));
        _bottomOrigin = GlobalPosition + (SortType is SortTypes.Point 
            ? _topOrigin
            : new Vector2(
                (xBiggerThanY ? sx + px : (sy + py) * -1) * widthStep, 
                ((xBiggerThanY ? sx + px : sy + py) - 1) * heightStep));

        _topOriginSprite.GlobalPosition = _topOrigin;
        _bottomOriginSprite.GlobalPosition = _bottomOrigin;
        
        const int widthHalfStep = Constants.TileWidth / 4;
        const int heightHalfStep = Constants.TileHeight / 4;
        
        var offsetFromX = px * new Vector2(widthStep, heightHalfStep) + 
                          (sx - 1) * new Vector2(widthHalfStep, heightHalfStep);
        var offsetFromY = py * new Vector2(widthStep * -1, heightHalfStep) + 
                          (sy - 1) * new Vector2(widthHalfStep * -1, heightHalfStep);
        _icon.Position = offsetFromX + offsetFromY + _iconOffset + (SortType is SortTypes.Point 
            ? Vector2.Zero 
            : (xBiggerThanY ? px * Vector2.Down : py * Vector2.Down) * heightHalfStep);
    }

    public void UpdateSpriteBounds()
    {
        var top = _spriteContainer.Scale.X > 0 
            ? _sprite.GlobalPosition + _sprite.Offset + _padding
            : _sprite.GlobalPosition + new Vector2(-_sprite.Offset.X - SpriteSize.X - _padding.X, _sprite.Offset.Y + _padding.Y);
        var bottom = top + SpriteSize;
        SpriteBounds = new Rect2(top, SpriteSize);
        
        if (Log.VerboseDebugEnabled)
            Log.Info(nameof(EntityRenderer), nameof(UpdateSpriteBounds), 
                $"New {_parentEntity?.DisplayName} sprite bounds: {SpriteBounds}");
        
        UpdateCollisionShape();
        
        //_topOriginSprite.GlobalPosition = SpriteBounds.Position;
        //_bottomOriginSprite.GlobalPosition = SpriteBounds.End;
    }
    
    public void UpdateElevation(bool isOnHighGround, int? yHighGroundOffset, EntityNode? entityBelow)
    {
        _isOnHighGround = isOnHighGround;
        YHighGroundOffset = yHighGroundOffset ?? 0;
        _entityBelow = entityBelow;
        UpdateGroundZIndex();
    }
    
    public void ResetElevationOffset()
    {
        _sprite.Position = Vector2.Up * 0;
    }

    public void AdjustElevationOffset()
    {
        _sprite.Position = Vector2.Up * (ClientState.Instance.Flattened && _isOnHighGround
            ? Constants.FlattenedHighGroundHeight 
            : YHighGroundOffset);
        _previousSpriteBounds = new Rect2();
        UpdateSpriteBounds();
    }

    public void UpdateZIndex(int to)
    {
        if (_isOnHighGround && _entityBelow != null)
            to = _entityBelow.Renderer.ZIndex + 1;
        
        ZIndex = to;
        _zIndexText.Text = to.ToString();

        ClientState.Instance.RaiseEntityZIndexUpdated(_parentEntity!, ZIndex);
    }

    public bool ContainsSpriteAt(Vector2 globalPosition)
    {
        var localPosition = _sprite.ToLocal(globalPosition);
        var result = _sprite.IsPixelOpaque(localPosition);
        
        if (Log.VerboseDebugEnabled)
            Log.Info(nameof(EntityRenderer), nameof(ContainsSpriteAt), 
                $"{nameof(result)} '{result}' at {nameof(localPosition)} '{localPosition}', " +
                $"{nameof(globalPosition)} '{globalPosition}'");

        return result;
    }

    // A result of -1 means renderer1 is above renderer2 in physical space
    public int CompareRenderers(EntityRenderer renderer2)
    {
        var renderer1 = this;
        if (Equals(renderer1._clingsTo, renderer2))
            return -1;
        if (Equals(renderer2._clingsTo, renderer1))
            return 1;
        if (LiesUnder(renderer1, renderer2))
            return 1;
        if (LiesUnder(renderer2, renderer1))
            return -1;

        int result;
        switch (renderer1.SortType)
        {
            case SortTypes.Point when renderer2.SortType == SortTypes.Point:
                if (Log.VerboseDebugEnabled)
                    Log.Info(nameof(EntityRenderer), nameof(CompareRenderers), 
                        $"'{renderer1._parentEntity!.DisplayName}' topOrigin: '{renderer1._topOrigin}', " +
                             $"'{renderer2._parentEntity!.DisplayName}' topOrigin: '{renderer2._topOrigin}'.");
                result = renderer2._topOrigin.Y.CompareTo(renderer1._topOrigin.Y);
                break;
            case SortTypes.Line when renderer2.SortType == SortTypes.Line:
                result = CompareLineAndLine(renderer1, renderer2);
                break;
            case SortTypes.Point when renderer2.SortType == SortTypes.Line:
                result = ComparePointAndLine(renderer1._topOrigin, renderer2);
                break;
            case SortTypes.Line when renderer2.SortType == SortTypes.Point:
                result = -ComparePointAndLine(renderer2._topOrigin, renderer1);
                break;
            default:
                result = 0;
                break;
        }
        
        if (Log.VerboseDebugEnabled)
        {
            var resultText = result == 0 ? "Both the same." : result > 0 
                ? $"'{renderer2._parentEntity!.DisplayName}' at '{renderer2._parentEntity.EntityPrimaryPosition}' is on top." 
                : $"'{renderer1._parentEntity!.DisplayName}' at '{renderer1._parentEntity.EntityPrimaryPosition}' is on top.";
            Log.Info(nameof(EntityRenderer), nameof(CompareRenderers), 
                $"Renderer '{renderer1._parentEntity!.DisplayName}' at " +
                     $"'{renderer1._parentEntity!.EntityPrimaryPosition}' of type '{renderer1.SortType}' compared to " +
                     $"'{renderer2._parentEntity!.DisplayName}' at '{renderer2._parentEntity.EntityPrimaryPosition}' " +
                     $"of type '{renderer2.SortType}' with the result of {result}. " + resultText);
        }

        if (result == 0 && ((renderer1.IsDynamic && renderer2.IsDynamic is false)
                            || (renderer2.IsDynamic && renderer1.IsDynamic is false)))
        {
            result = renderer1.IsDynamic ? -1 : 1;
            if (Log.VerboseDebugEnabled)
                Log.Info(nameof(EntityRenderer), nameof(CompareRenderers), result > 0 
                    ? $"'{renderer2._parentEntity!.DisplayName}' is on top because it's dynamic."
                    : $"'{renderer1._parentEntity!.DisplayName}' is on top because it's dynamic.");
        }
        
        return result;
    }

    /// <summary>Whether it lies on the ground (on low ground) on a tile the other stands over.</summary>
    private static bool LiesUnder(EntityRenderer lying, EntityRenderer standing)
        => lying is { _liesOnGround: true, _isOnHighGround: false, _parentEntity: { } entity }
           && standing is { _liesOnGround: false, _parentEntity: { } other }
           && other.EntityOccupyingPositions.Contains(entity.EntityPrimaryPosition);

    private static int CompareLineAndLine(EntityRenderer line1, EntityRenderer line2)
    {
        var line1TopOrigin = line1._topOrigin;
        var line1BottomOrigin = line1._bottomOrigin;
        var line2TopOrigin = line2._topOrigin;
        var line2BottomOrigin = line2._bottomOrigin;
        
        var comp1 = ComparePointAndLine(line1TopOrigin, line2);
        var comp2 = ComparePointAndLine(line1BottomOrigin, line2);
        var oneVsTwo = int.MinValue;
        if (comp1 == comp2) // Both points in line 1 are above or below line2
        {
            oneVsTwo = comp1;
        }

        var comp3 = ComparePointAndLine(line2TopOrigin, line1);
        var comp4 = ComparePointAndLine(line2BottomOrigin, line1);
        var twoVsOne = int.MinValue;
        if (comp3 == comp4) // Both points in line 2 are above or below line1
        {
            twoVsOne = -comp3;
        }

        if (oneVsTwo != int.MinValue && twoVsOne != int.MinValue)
        {
            if (oneVsTwo == twoVsOne) // The two comparisons agree about the ordering
            {
                return oneVsTwo;
            }
            return CompareLineCenters(line1, line2);
        }

        if (oneVsTwo != int.MinValue)
        {
            return oneVsTwo;
        }
        
        if (twoVsOne != int.MinValue)
        {
            return twoVsOne;
        }
        
        return CompareLineCenters(line1, line2);
    }

    private static int CompareLineCenters(EntityRenderer line1, EntityRenderer line2)
    {
        return line1.SortingLineCenterHeight.CompareTo(line2.SortingLineCenterHeight);
    }

    private static int ComparePointAndLine(Vector2 point, EntityRenderer line)
    {
        var pointY = point.Y;
        if (pointY > line._topOrigin.Y && pointY > line._bottomOrigin.Y)
        {
            return -1;
        }

        if (pointY < line._topOrigin.Y && pointY < line._bottomOrigin.Y)
        {
            return 1;
        }

        var slope = (line._bottomOrigin.Y - line._topOrigin.Y) / (line._bottomOrigin.X - line._topOrigin.X);
        var intercept = line._topOrigin.Y - (slope * line._topOrigin.X);
        var yOnLineForPoint = (slope * point.X) + intercept;
        return yOnLineForPoint > point.Y ? 1 : -1;
    }

    private void UpdateCollisionShape()
    {
        var previousBounds = _previousSpriteBounds;
        _previousSpriteBounds = SpriteBounds;
        if (previousBounds.Equals(SpriteBounds))
            return;
        
        foreach (var node in _area.GetChildren()) 
            node.QueueFree();
        
        var shape = new RectangleShape2D();
        shape.Size = SpriteBounds.Size;

        var collision = new CollisionShape2D();
        collision.Shape = shape;
        
        _area.AddChild(collision);
        _area.GlobalPosition = SpriteBounds.Position + (shape.Size / 2);
    }

    private void OnWhenFlattenedChanged(bool to) => AdjustElevationOffset();

    public bool Equals(EntityRenderer? other)
    {
        if (other is null) return false;
        if (ReferenceEquals(this, other)) return true;
        return InstanceId.Equals(other.InstanceId);
    }

    public override bool Equals(object? obj)
    {
        if (obj is null) return false;
        if (ReferenceEquals(this, obj)) return true;
        if (obj.GetType() != GetType()) return false;
        return Equals((EntityRenderer)obj);
    }

    public override int GetHashCode() => InstanceId.GetHashCode();
}
