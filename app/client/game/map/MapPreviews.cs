using System.Collections.Generic;
using System.Linq;
using LowAgeCommon;
using LowAgeVisualData;

/// <summary>
/// Draws the previews of the visual data: an ability's at the hovered tile while the local player aims it, then at its
/// target until it executes or is cancelled, and while its owner is selected as long as the target is queued (like the
/// arrows to its targets), only for that player; that of an ability without an aim around its owner while the ability is
/// shown in the panel; and a behaviour's on its entity while the entity is selected. The aimed and lasting ones each sit
/// on their tile as <see cref="PreviewAnchoring"/> says. The core computes each layer's area
/// (<see cref="Core.Areas"/>) from the rules objects the visual data names. Below them, the masks that matter for what
/// the local player places or has selected (<see cref="Core.Masks.AreasFor"/>).
/// </summary>
public class MapPreviews
{
    private readonly Core.Game _game;
    private readonly Tiles _tiles;
    private IList<(object Source, Core.Tile Anchor)> _lastingShown = [];
    private int _eventsWhenShown = -1;
    private (Core.Entity For, bool IsCompleted, Vector2Int At, Core.IsometricRotation? Rotation, int Events)? _masksShown;

    public MapPreviews(Core.Game game, Tiles tiles)
    {
        _game = game;
        _tiles = tiles;
    }

    private ElevatableTiles Elevatable => _tiles.Elevatable;

    /// <summary>The local player aims the ability at the tile.</summary>
    public void Aim(Core.Target ability, Core.Tile at)
    {
        if (VisualData.Instance.Of(ability.Blueprint.Id)?.Preview is not { } preview)
        {
            ClearAim();
            return;
        }

        Elevatable.SetPreviews(ElevatableTiles.PreviewKind.Aimed,
            LayersOf(new PreviewAt(ability, preview, at, Vector2Int.One, ability.Owner)));
    }

    public void ClearAim() => Elevatable.ClearPreviews(ElevatableTiles.PreviewKind.Aimed);

    /// <summary>
    /// Shows the previews at the local player's targets anew when they could have changed: another game event was
    /// applied, or the targets or the selection changed (abilities are aimed and cancelled without a game event).
    /// </summary>
    /// <param name="selected">
    /// The selected entity, whose queued targets and behaviours show their previews.
    /// </param>
    /// <param name="shownAbility">Its ability shown in the panel: without an aim, its preview is around its owner.</param>
    public void Update(Core.Entity? selected, Core.Ability? shownAbility)
    {
        var lasting = PreviewsAtTargets(selected)
            .Concat(PreviewsOfBehaviours(selected))
            .Concat(PreviewAroundOwner(shownAbility))
            .ToList();
        var shown = lasting.Select(preview => (preview.Source, preview.Anchor)).ToList();
        var events = _game.Events.Events.Count;
        if (events == _eventsWhenShown && shown.SequenceEqual(_lastingShown))
            return;

        _eventsWhenShown = events;
        _lastingShown = shown;
        Elevatable.SetPreviews(ElevatableTiles.PreviewKind.Lasting, lasting.SelectMany(LayersOf));
    }

    /// <summary>
    /// Shows the masks the entity provides or needs, in the masks' own looks: what it would add strongest, the rest
    /// fainter. Shown anew when the entity, where it stands or the game changed.
    /// </summary>
    /// <param name="entity">What the local player places, or else has selected.</param>
    public void UpdateMasks(Core.Entity? entity)
    {
        var shown = entity is null || _game.Perspective is null
            ? ((Core.Entity, bool, Vector2Int, Core.IsometricRotation?, int)?)null
            : (entity, entity.Lifecycle.IsCompleted, entity.PrimaryPosition, (entity as Core.Actor)?.Rotation,
                _game.Events.Events.Count);
        if (shown.Equals(_masksShown))
            return;

        _masksShown = shown;
        Elevatable.SetPreviews(ElevatableTiles.PreviewKind.Mask, shown is null
            ? []
            : _game.Masks.AreasFor(entity!, _game.Perspective!).SelectMany(area => new[]
            {
                (MapTileSet.Instance.Of(area.Mask), 0, TilesAt(area.Added)),
                (MapTileSet.Instance.Of(area.Mask), 1, TilesAt(area.Covered))
            }));
    }

    private IEnumerable<Tiles.TileInstance> TilesAt(IEnumerable<Vector2Int> positions) => positions
        .Select(position => _game.Map!.Grid.GetHighestTile(position))
        .OfType<Core.Tile>()
        .Select(_tiles.GetInstance);

    /// <summary>A preview sitting on a tile.</summary>
    /// <param name="Source">What shows it: an ability being aimed, or an ability's target.</param>
    /// <param name="Anchor">The tile its first layer's top-most tile is on.</param>
    /// <param name="Size">The size of what is aimed at (for searches around it).</param>
    /// <param name="Initiator">The actor using the ability or the behaviour's entity (whose searches they would be).</param>
    /// <param name="IsAroundInitiator">Whether it is around the initiator itself, rather than placed on the anchor.</param>
    private sealed record PreviewAt(object Source, IList<PreviewArea> Preview, Core.Tile Anchor, Vector2Int Size,
        Core.Entity Initiator, bool IsAroundInitiator = false);

    private IEnumerable<PreviewAt> PreviewAroundOwner(Core.Ability? ability)
    {
        if (ability is null or Core.Target || VisualData.Instance.Of(ability.Blueprint.Id)?.Preview is not { } preview
            || _game.Areas.PrimaryTileOf(ability.Owner) is not { } primary)
            yield break;

        yield return new PreviewAt(ability, preview, primary, ability.Owner.Size, ability.Owner,
            IsAroundInitiator: true);
    }

    private IEnumerable<PreviewAt> PreviewsOfBehaviours(Core.Entity? selected)
    {
        if (selected is null || _game.Areas.PrimaryTileOf(selected) is not { } primary)
            yield break;

        foreach (var behaviour in selected.Behaviours)
        {
            if (VisualData.Instance.Of(behaviour.Blueprint.Id)?.Preview is { } preview)
                yield return new PreviewAt(behaviour, preview, primary, selected.Size, selected);
        }
    }

    /// <summary>By instance id, so the layers are drawn in the same order every time.</summary>
    private IEnumerable<PreviewAt> PreviewsAtTargets(Core.Entity? selected)
    {
        if (_game.Perspective is not { } perspective)
            yield break;

        foreach (var actor in _game.Entities.All.OfType<Core.Actor>()
                     .Where(actor => actor.Player.Equals(perspective))
                     .OrderBy(actor => actor.InstanceId))
        {
            foreach (var target in actor.Abilities.OfType<Core.Target>())
            {
                if (VisualData.Instance.Of(target.Blueprint.Id)?.Preview is not { } preview)
                    continue;

                foreach (var focus in target.FocusQueue
                             .Where(focus => focus.Reservation.PlayerStableId == perspective.StableId 
                                             && (target.AwaitsExecution(focus) || actor.Equals(selected))))
                {
                    if (TargetOf(focus) is { } aimedAt)
                        yield return new PreviewAt(focus, preview, aimedAt.Tile, aimedAt.Size, actor);
                }
            }
        }
    }

    private (Core.Tile Tile, Vector2Int Size)? TargetOf(Core.TargetFocus focus)
    {
        if (focus.TargetTile is { } point && _game.Map!.Grid.GetTile(point) is { } tile)
            return (tile, Vector2Int.One);

        if (focus.TargetEntity is { } id && _game.Entities.GetById(id) is { } entity
                                         && _game.Areas.PrimaryTileOf(entity) is { } primary)
            return (primary, entity.Size);

        return null;
    }

    private IEnumerable<(MapTiles Look, int Layer, IEnumerable<Tiles.TileInstance> Tiles)> LayersOf(PreviewAt preview)
    {
        var centre = CentreOf(preview);
        return preview.Preview.Select((area, layer) => (MapTileSet.Instance.Of(LookId.Preview), layer,
            TilesOf(area, preview, centre, anchoring: false).Select(_tiles.GetInstance)));
    }

    /// <summary>
    /// Where the areas are computed around so that the first one's top-most tile is on the anchor (see
    /// <see cref="PreviewAnchoring"/>), with the first area computed around the map's centre to place it; the anchor
    /// itself when it is around its initiator, or the first area is a search laid from whoever aims it (its place is where
    /// it looks).
    /// </summary>
    private Vector2Int CentreOf(PreviewAt preview)
    {
        if (preview.IsAroundInitiator)
            return preview.Anchor.Position;

        if (preview.Preview.FirstOrDefault() is SearchArea search
            && _game.Areas.IsLaidFromInitiator(search.Search, preview.Initiator.Player, preview.Initiator))
            return preview.Anchor.Position;

        var probe = _game.Map!.Grid.Size / 2;
        var first = preview.Preview.Count > 0
            ? TilesOf(preview.Preview[0], preview, probe, anchoring: true).Select(tile => tile.Position).ToList()
            : [];
        return PreviewAnchoring.Centre(preview.Anchor.Position, probe, first);
    }

    /// <param name="anchoring">
    /// Whether the tiles place the preview: a search then gives where it looks, also when it shows only what it finds.
    /// </param>
    private IEnumerable<Core.Tile> TilesOf(PreviewArea area, PreviewAt preview, Vector2Int centre, bool anchoring)
    {
        var areas = _game.Areas;
        var onHighGround = preview.Anchor.Point.IsHighGround;
        switch (area)
        {
            case EntityArea entityArea:
                return areas.OfEntity(entityArea.Entity, centre, onHighGround, entityArea.With);
            case ShapeArea shapeArea:
                return areas.OfShape(shapeArea.Shape, centre, onHighGround);
            case SearchArea searchArea:
                var (searched, found) = preview.IsAroundInitiator
                    ? areas.OfSearchAround(preview.Initiator, searchArea.Search)
                    : areas.OfSearch(searchArea.Search, centre, preview.Size, preview.Initiator.Player,
                        preview.Initiator);
                return searchArea.OnlyFound && anchoring is false ? found.SelectMany(areas.Of).Distinct() : searched;
            default:
                return [];
        }
    }
}
