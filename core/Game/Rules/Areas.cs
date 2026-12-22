using LowAgeCommon;

namespace LowAgeCore;

/// <summary>
/// The tiles something of the rules would cover around a tile, computed by the rules' own code: an entity placed there
/// (optionally resized by a behaviour), a shape, or where a search effect would look and whom it would find there.
/// Nothing changes: these are answers for showing what an ability or a behaviour will do.
/// </summary>
public sealed class Areas
{
    private readonly GameWorld _world;

    public Areas(GameWorld world)
    {
        _world = world;
    }

    private TileGrid Grid => _world.RequiredMap.Grid;

    /// <summary>
    /// The tiles an entity of the kind covers when placed at the tile (see <see cref="Entity.PlacedAt"/>), with the
    /// size changes of the behaviour if given: a doodad on low ground around it, cut at the map's edges; a unit or
    /// structure from it, at its height.
    /// </summary>
    public IList<Tile> OfEntity(EntityId entity, Tile at, BehaviourId? resizedBy = null)
    {
        var mapSize = Grid.Size;
        var sizeChanges = resizedBy is null ? [] : SizeChangesOf(resizedBy).ToList();
        return _world.EntityBlueprint(entity) switch
        {
            Data.Doodad doodad => Grid.GetTiles(Doodad.AreaAround(at.Position,
                    Math.Max(Stat.ModifiedMax(doodad.Size, sizeChanges), 1), mapSize).ToList(), false)
                .OfType<Tile>().ToList(),
            Data.Unit unit => AtHeightOf(at, new Area(at.Position, Vector2Int.One * unit.Size).ToList()),
            Data.Structure structure => AtHeightOf(at, new Area(at.Position, structure.Size).ToList()),
            _ => []
        };
    }

    /// <summary>The tiles of the shape around the tile, at its height.</summary>
    public IList<Tile> OfShape(IShape shape, Tile at)
        => AtHeightOf(at, shape.ToPositions(at.Position, Grid.Size));

    /// <summary>
    /// Where the search effect would look around a centre of the size (at its own height; none for a search of the
    /// whole map), and the entities it would find there with its filters, for the player and the entity searching.
    /// Nothing when the effect is no search.
    /// </summary>
    public (IList<Tile> Searched, IList<Entity> Found) OfSearch(EffectId search, Tile centre, Vector2Int size,
        Player player, Entity? initiator)
    {
        if (new EffectChain(_world.GetEffects(), search, [centre], player, initiator).Last is not Search effect)
            return ([], []);

        var (tiles, found) = effect.LookAround(centre.Position, size);
        return (tiles.ToList(), found);
    }

    /// <summary>The tiles an entity covers.</summary>
    public IList<Tile> Of(Entity entity) => Grid.GetOccupiedTiles(entity);

    /// <summary>The tile an entity was placed at (see <see cref="Entity.PlacedAt"/>), at its height.</summary>
    public Tile? PlacedTileOf(Entity entity)
        => Grid.GetTile(entity.PlacedAt, entity is Unit { IsOnHighGround: true }) ?? Grid.GetHighestTile(entity.PlacedAt);

    private IEnumerable<SizeModification> SizeChangesOf(BehaviourId behaviour)
        => _world.Content.Behaviours.FirstOrDefault(blueprint => blueprint.Id.Equals(behaviour)) is Data.Buff buff
            ? Buff.SizeChangesOf(buff)
            : [];

    /// <summary>At the tile's height where there is a tile there, otherwise the highest tile.</summary>
    private IList<Tile> AtHeightOf(Tile at, IEnumerable<Vector2Int> positions) => positions
        .Where(position => position.IsInBoundsOf(Grid.Size))
        .Select(position => Grid.GetTile(position, at.Point.IsHighGround) ?? Grid.GetHighestTile(position))
        .OfType<Tile>()
        .Distinct()
        .ToList();
}
