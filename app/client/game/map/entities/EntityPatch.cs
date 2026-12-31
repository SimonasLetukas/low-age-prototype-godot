using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using LowAgeCommon;
using LowAgeVisualData;
using Area = LowAgeCommon.Area;

/// <summary>
/// An entity drawn as its <see cref="Patch"/>: the patch's tile look on the tiles the entity covers, connected within
/// itself. A layer of its own, in a <see cref="CanvasGroup"/> under the entity's node, so it is shown with the entity,
/// and two patches overlap. It plays the patch's transitions when it appears, resizes and disappears (see
/// <see cref="PatchChange"/>): never while a saved game loads, and a running one finishes at once when the next change
/// comes. Its group draws it as one image, so an outline can run around the patch's own shape, as around a sprite.
/// </summary>
public partial class EntityPatch : TileMapLayer
{
    private const string ShaderPath = @"res://app/shared/shaders/PatchTransition.gdshader";
    private const string OutlineShaderPath = @"res://app/shared/shaders/PatchOutline.gdshader";

    private MapTiles _tiles = null!;
    private Patch _look = null!;
    private Func<bool> _loadingSavedGame = null!;
    private Area? _shown;
    private readonly Dictionary<Area, IReadOnlyCollection<Vector2Int>> _drawnOn = [];
    private Vector2 _position;
    private Tween? _tween;
    private Action? _finish;
    private CanvasGroup _group = null!;
    private ShaderMaterial? _outline;

    /// <param name="isAboveOverlays">See <see cref="EntityVisual.AboveMapOverlays"/>.</param>
    /// <param name="loadingSavedGame">Whether a saved game is loading (its states are shown at once).</param>
    public static EntityPatch InstantiateAsChild(Patch patch, Node2D entityNode, bool isAboveOverlays,
        Func<bool> loadingSavedGame)
    {
        var instance = new EntityPatch
        {
            CollisionEnabled = false,
            NavigationEnabled = false,
            TileSet = MapTileSet.Instance.TileSet,
            _tiles = MapTileSet.Instance.Of(patch),
            _look = patch,
            _loadingSavedGame = loadingSavedGame,
            _group = new CanvasGroup
            {
                ZAsRelative = false,
                ZIndex = isAboveOverlays ? Constants.OnTopZIndex : Constants.GroundZIndex
            }
        };
        entityNode.AddChild(instance._group);
        instance._group.AddChild(instance);
        return instance;
    }

    /// <summary>
    /// Shows the entity's area (map positions; the entity's node stands at the area's start): it appears the first
    /// time, and resizes when the area is another one.
    /// </summary>
    /// <param name="tiles">The tiles it is drawn on instead of the area's, wherever they are.</param>
    public void Show(Area area, IReadOnlyCollection<Vector2Int>? tiles = null)
    {
        _position = -MapToLocal(area.Start.ToGodotVector2I());
        var isDrawnAnew = false;
        if (tiles is { Count: > 0 })
        {
            area = BoundsOf(tiles);
            isDrawnAnew = _drawnOn.TryGetValue(area, out var before) && before.ToHashSet().SetEquals(tiles) is false;
            _drawnOn[area] = tiles;
        }

        if (_shown is { } shown && shown.Equals(area))
        {
            Position = _position;
            if (isDrawnAnew)
                Draw(area);
            return;
        }

        FinishTransition();
        var change = new PatchChange(_shown, area);
        var transition = _shown is null ? _look.Appear : _look.Resize;
        _shown = area;
        Play(transition, change, () => Draw(area));
    }

    /// <summary>Outlines the patch in the colour (pulsing, like a hovered entity's outline), or not (none).</summary>
    public void SetOutline(Color? colour)
    {
        if (colour is not { } shown)
        {
            _group.Material = null;
            _outline = null;
            return;
        }

        _outline ??= new ShaderMaterial { Shader = CachedResources.Load<Shader>(OutlineShaderPath) };
        _outline.SetShaderParameter("outline_color", shown);
        UpdateOutlineWidth();
        _group.Material = _outline;
    }

    public override void _Process(double delta) => UpdateOutlineWidth();

    /// <summary>
    /// The entity is gone: the patch moves to the keeper (where it is) to disappear, then goes. At once when it isn't
    /// shown.
    /// </summary>
    public void Disappear(Node keeper)
    {
        FinishTransition();
        SetOutline(null);
        if (_shown is not { } shown || IsVisibleInTree() is false)
        {
            _group.QueueFree();
            return;
        }

        _group.Reparent(keeper);
        _position = Position;
        Play(_look.Disappear, new PatchChange(shown, null), _group.QueueFree);
    }

    /// <summary>The group's shader works in screen pixels: the outline keeps the entities' thickness at any zoom.</summary>
    private void UpdateOutlineWidth()
        => _outline?.SetShaderParameter("pixel_scale",
            GetViewport().GetCanvasTransform().Scale.X * GetWindow().ContentScaleFactor);

    private void Play(Transition? transition, PatchChange change, Action end)
    {
        Draw(change.Drawn);
        Position = _position;

        var kind = transition?.Kind ?? TransitionKind.None;
        var seconds = TransitionTweens.Seconds(transition);
        if (seconds <= 0 || _loadingSavedGame())
        {
            end();
            return;
        }

        if (kind is TransitionKind.Fade or TransitionKind.RadialReveal)
            Material = MaterialFor(change);
        Apply(kind, change, 0);

        _finish = () =>
        {
            Material = null;
            Scale = Vector2.One;
            Position = _position;
            end();
        };
        _tween = CreateTween();
        TransitionTweens.Ease(
            _tween.TweenMethod(Callable.From<float>(progress => Apply(kind, change, progress)), 0f, 1f, seconds),
            transition!);
        _tween.TweenCallback(Callable.From(FinishTransition));
    }

    private void FinishTransition()
    {
        if (_finish is not { } finish)
            return;

        _finish = null;
        _tween?.Kill();
        _tween = null;
        finish();
    }

    private void Apply(TransitionKind kind, PatchChange change, float progress)
    {
        switch (kind)
        {
            case TransitionKind.RadialReveal:
                ((ShaderMaterial)Material).SetShaderParameter("radius",
                    Mathf.Lerp(change.Radius.Start, change.Radius.End, progress));
                break;
            case TransitionKind.Fade:
                ((ShaderMaterial)Material).SetShaderParameter("opacity",
                    Mathf.Lerp(change.Opacity.Start, change.Opacity.End, progress));
                break;
            case TransitionKind.Scale:
                var scale = Mathf.Lerp(change.Scale.Start, change.Scale.End, progress);
                Scale = Vector2.One * scale;
                Position = _position + LocalPositionOf(change.Centre) * (1 - scale);
                break;
        }
    }

    private ShaderMaterial MaterialFor(PatchChange change)
    {
        var material = new ShaderMaterial { Shader = CachedResources.Load<Shader>(ShaderPath) };
        material.SetShaderParameter("origin", GlobalTransform * MapToLocal(Vector2I.Zero));
        material.SetShaderParameter("half_tile", new Vector2(Constants.TileWidth, Constants.TileHeight) / 2);
        if (change.Kept is { } kept)
        {
            material.SetShaderParameter("keep_from", kept.From);
            material.SetShaderParameter("keep_to", kept.To);
        }
        material.SetShaderParameter("centre", change.Centre);
        return material;
    }

    /// <summary>Where a point in tile coordinates lies in this layer (tile (x, y) spans to (x + 1, y + 1)).</summary>
    private Vector2 LocalPositionOf(Vector2 tile) => MapToLocal(Vector2I.Zero)
        + new Vector2((tile.X - tile.Y) * Constants.TileWidth / 2f, (tile.X + tile.Y - 1) * Constants.TileHeight / 2f);

    private void Draw(Area area)
    {
        Clear();
        _tiles.DrawConnected(this, (_drawnOn.TryGetValue(area, out var tiles) ? tiles : area.ToList().AsReadOnly())
            .Select(position => position.ToGodotVector2I()));
    }

    private static Area BoundsOf(IReadOnlyCollection<Vector2Int> tiles)
    {
        var start = new Vector2Int(tiles.Min(tile => tile.X), tiles.Min(tile => tile.Y));
        var end = new Vector2Int(tiles.Max(tile => tile.X), tiles.Max(tile => tile.Y));
        return new Area(start, end - start + Vector2Int.One);
    }
}
