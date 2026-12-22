using System.Collections.Generic;
using System.Linq;
using LowAgeCommon;
using LowAgeVisualData;

/// <summary>
/// Draws the previews of the visual data: an ability's around the hovered tile while the local player aims it, then
/// around its target until it executes or is cancelled (only for that player); a behaviour's around its entity while
/// the behaviour lasts, for everyone who sees the entity. The core computes each layer's area (<see cref="Core.Areas"/>)
/// from the rules objects the visual data names.
/// </summary>
public class MapPreviews
{
    private readonly Core.Game _game;
    private readonly Tiles _tiles;
    private IList<(object Source, Core.Tile Centre, Vector2Int Size)> _lastingShown = [];
    private int _eventsWhenShown = -1;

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
            LayersOf(new PreviewAt(ability, preview, at, Vector2Int.One, ability.Owner.Player, ability.Owner)));
    }

    public void ClearAim() => Elevatable.ClearPreviews(ElevatableTiles.PreviewKind.Aimed);

    /// <summary>
    /// Shows the lasting previews anew when they could have changed: another game event was applied, or the local
    /// player's targets or the behaviours seen changed (abilities are aimed and cancelled without a game event).
    /// </summary>
    public void Update()
    {
        var lasting = LastingPreviews().ToList();
        var shown = lasting.Select(preview => (preview.Source, preview.Centre, preview.Size)).ToList();
        var events = _game.Events.Events.Count;
        if (events == _eventsWhenShown && shown.SequenceEqual(_lastingShown))
            return;

        _eventsWhenShown = events;
        _lastingShown = shown;
        Elevatable.SetPreviews(ElevatableTiles.PreviewKind.Lasting, lasting.SelectMany(LayersOf));
    }

    /// <summary>A preview shown around a tile.</summary>
    /// <param name="Source">What shows it: an ability (being aimed), an ability's target or a behaviour.</param>
    /// <param name="Centre">The tile it is shown around.</param>
    /// <param name="Size">The size of what is at its centre (for searches around it).</param>
    /// <param name="Player">The player a search would find entities for.</param>
    /// <param name="Initiator">The entity a search would be made by.</param>
    private sealed record PreviewAt(object Source, IList<PreviewArea> Preview, Core.Tile Centre, Vector2Int Size,
        Player Player, Core.Entity Initiator);

    /// <summary>By instance id, so the layers are drawn in the same order every time.</summary>
    private IEnumerable<PreviewAt> LastingPreviews()
    {
        var perspective = _game.Perspective;
        foreach (var entity in _game.Entities.All.OrderBy(entity => entity.InstanceId))
        {
            if (entity is Core.Actor actor && actor.Player.Equals(perspective))
            {
                foreach (var target in actor.Abilities.OfType<Core.Target>())
                {
                    if (VisualData.Instance.Of(target.Blueprint.Id)?.Preview is not { } preview)
                        continue;

                    foreach (var focus in target.FocusQueue
                                 .Where(focus => focus.Reservation.PlayerStableId == perspective!.StableId))
                    {
                        if (CentreOf(focus) is { } centre)
                            yield return new PreviewAt(focus, preview, centre.Tile, centre.Size, actor.Player, actor);
                    }
                }
            }

            var previewed = entity.Behaviours
                .Select(behaviour => (Behaviour: behaviour, VisualData.Instance.Of(behaviour.Blueprint.Id)?.Preview))
                .Where(behaviour => behaviour.Preview is not null)
                .ToList();
            if (previewed.Count == 0 
                || (perspective is not null && _game.Vision.IsVisibleTo(entity, perspective) is false)
                || _game.Areas.PlacedTileOf(entity) is not { } placed)
                continue;

            foreach (var (behaviour, preview) in previewed)
                yield return new PreviewAt(behaviour, preview!, placed, entity.Size, entity.Player, entity);
        }
    }

    private (Core.Tile Tile, Vector2Int Size)? CentreOf(Core.TargetFocus focus)
    {
        if (focus.TargetTile is { } point && _game.Map!.Grid.GetTile(point) is { } tile)
            return (tile, Vector2Int.One);

        if (focus.TargetEntity is { } id && _game.Entities.GetById(id) is { } entity
                                         && _game.Areas.PlacedTileOf(entity) is { } placed)
            return (placed, entity.Size);

        return null;
    }

    private IEnumerable<(int Layer, IEnumerable<Tiles.TileInstance> Tiles)> LayersOf(PreviewAt preview)
        => preview.Preview.Select((area, layer) => (layer, TilesOf(area, preview).Select(_tiles.GetInstance)));

    private IEnumerable<Core.Tile> TilesOf(PreviewArea area, PreviewAt preview)
    {
        var areas = _game.Areas;
        switch (area)
        {
            case EntityArea entityArea:
                return areas.OfEntity(entityArea.Entity, preview.Centre, entityArea.With);
            case ShapeArea shapeArea:
                return areas.OfShape(shapeArea.Shape, preview.Centre);
            case SearchArea searchArea:
                var (searched, found) = areas.OfSearch(searchArea.Search, preview.Centre, preview.Size,
                    preview.Player, preview.Initiator);
                return searchArea.OnlyFound ? found.SelectMany(areas.Of).Distinct() : searched;
            default:
                return [];
        }
    }
}
