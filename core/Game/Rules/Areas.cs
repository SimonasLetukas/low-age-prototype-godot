using LowAgeCommon;

namespace LowAgeCore;

/// <summary>
/// The tiles something of the rules would cover around a position, computed by the rules' own code: an entity placed
/// there (optionally resized by a behaviour), a shape, or where a search effect would look and whom it would find
/// there. The position may be off the map, what is covered is cut at the map's edges. Nothing changes: these are
/// answers for showing what an ability will do.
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
    /// The tiles an entity of the kind covers when placed at the position, with the size changes of the behaviour if
    /// given: a doodad on low ground around it; a unit or structure from it, on high ground if asked for and there.
    /// </summary>
    public IList<Tile> OfEntity(EntityId entity, Vector2Int at, bool onHighGround, BehaviourId? resizedBy = null)
    {
        var sizeChanges = resizedBy is null ? [] : SizeChangesOf(resizedBy).ToList();
        return _world.EntityBlueprint(entity) switch
        {
            Data.Doodad doodad => OnTheMap(Doodad.AreaAround(at, 
                    Math.Max(Stat.ModifiedMax(doodad.Size, sizeChanges), 1), Vector2Int.Max).ToList())
                .Select(position => Grid.GetTile(position, false)).OfType<Tile>().ToList(),
            Data.Unit unit => AtHeight(onHighGround, new Area(at, Vector2Int.One * unit.Size).ToList()),
            Data.Structure structure => AtHeight(onHighGround, new Area(at, structure.Size).ToList()),
            _ => []
        };
    }

    /// <summary>The tiles of the shape around the position, on high ground if asked for and there.</summary>
    public IList<Tile> OfShape(IShape shape, Vector2Int at, bool onHighGround)
        => AtHeight(onHighGround, shape.ToPositions(at, Grid.Size));

    /// <summary>
    /// Where the search effect would look around a centre of the size (at its own height; none for a search of the
    /// whole map), and the entities it would find there with its filters, for the player and the entity searching.
    /// Nothing when the effect is no search.
    /// </summary>
    public (IList<Tile> Searched, IList<Entity> Found) OfSearch(EffectId search, Vector2Int centre, Vector2Int size,
        Player player, Entity? initiator, IsometricRotation rotation = IsometricRotation.BottomRight)
    {
        if (new EffectChain(_world.GetEffects(), search, [], player, initiator).Last is not Search effect)
            return ([], []);

        var (tiles, found) = effect.LookAround(centre, size, rotation);
        return (tiles.ToList(), found);
    }

    /// <summary>As <see cref="OfSearch"/>, around the entity running the search, turned with it.</summary>
    public (IList<Tile> Searched, IList<Entity> Found) OfSearchAround(Entity entity, EffectId search)
        => OfSearch(search, entity.PrimaryPosition, entity.Size, entity.Player, entity,
            entity is Actor actor ? actor.Rotation : IsometricRotation.BottomRight);

    /// <summary>The positions the search effect looks on around the entity running it, at any height.</summary>
    public IReadOnlyCollection<Vector2Int> OfSearchBy(Entity entity, EffectId search)
        => OfSearchAround(entity, search).Searched
            .Select(tile => tile.Position)
            .ToHashSet();

    /// <summary>
    /// Whether the search, made by the player and entity, is laid from them towards where it is aimed (see
    /// <see cref="Search.IsLaidFromInitiator"/>): its area depends on where they stand, so it sits where it looks rather
    /// than anchored on its tile.
    /// </summary>
    public bool IsLaidFromInitiator(EffectId search, Player player, Entity? initiator)
        => new EffectChain(_world.GetEffects(), search, [], player, initiator).Last is Search
        {
            IsLaidFromInitiator: true
        };

    /// <summary>The tiles an entity covers.</summary>
    public IList<Tile> Of(Entity entity) => Grid.GetOccupiedTiles(entity);

    /// <summary>The tile at an entity's primary position, at its height.</summary>
    public Tile? PrimaryTileOf(Entity entity)
        => Grid.GetTileOf(entity) ?? Grid.GetHighestTile(entity.PrimaryPosition);

    private IEnumerable<SizeModification> SizeChangesOf(BehaviourId behaviour)
        => _world.Content.Behaviours.FirstOrDefault(blueprint => blueprint.Id.Equals(behaviour)) is Data.Buff buff
            ? Buff.SizeChangesOf(buff)
            : [];

    private IEnumerable<Vector2Int> OnTheMap(IEnumerable<Vector2Int> positions)
        => positions.Where(position => position.IsInBoundsOf(Grid.Size));

    /// <summary>On high ground where asked for and there is a tile there, otherwise the highest tile.</summary>
    private IList<Tile> AtHeight(bool onHighGround, IEnumerable<Vector2Int> positions) => OnTheMap(positions)
        .Select(position => Grid.GetTile(position, onHighGround) ?? Grid.GetHighestTile(position))
        .OfType<Tile>()
        .Distinct()
        .ToList();
}
