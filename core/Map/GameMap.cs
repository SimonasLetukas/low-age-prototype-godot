using LowAgeCommon;
using LowAgeCommon.Extensions;
using MultipurposePathfinding;

namespace LowAgeCore;

/// <summary>
/// The map of one game: its tiles (<see cref="TileGrid"/>) and the pathfinding over them, kept in step with the
/// entities that occupy tiles and the high ground their behaviours provide.
/// </summary>
public class GameMap
{
    /// <summary>
    /// High ground was added to (or removed from) the map and pathfinding.
    /// </summary>
    public event Action<HighGroundProvider, bool> HighGroundUpdated = delegate { };

    public Vector2Int Size { get; }

    /// <summary>Each player's starting area (by stable id), as the map was created with.</summary>
    public IReadOnlyDictionary<int, Area> StartingAreas { get; set; } = new Dictionary<int, Area>();
    public TileGrid Grid { get; }
    public IPathfinding Pathfinding { get; } = new Pathfinding();

    private readonly Blueprint _content;
    private readonly IGameOptions _options;
    private readonly IReadOnlyList<Player> _players;
    private readonly int _teams;
    private readonly HashSet<(Player Player, Entity Structure)> _seenStructures = [];

    /// <summary>
    /// Whether the player has seen the structure: players remember a structure once one of its tiles was visible to
    /// them (while it stood there), even after they lose sight of it.
    /// </summary>
    public bool HasSeen(Player player, Entity structure) => _seenStructures.Contains((player, structure));

    /// <param name="teams">The highest team number of the game's players: pathfinding supports teams 1 to it.</param>
    public GameMap(Vector2Int size, Blueprint content, IGameOptions options, IReadOnlyList<Player> players)
    {
        Size = size;
        _content = content;
        _options = options;
        _players = players;
        _teams = players.Select(player => player.Team.Value).Append(1).Max();
        Grid = new TileGrid(size, content.Tiles);

        Pathfinding.PointAdded += OnPathfindingPointAdded;
        Pathfinding.PointRemoved += OnPathfindingPointRemoved;
    }

    /// <summary>Whether the map's tiles, pathfinding and the tiles' points are initialized.</summary>
    public bool IsInitialized { get; private set; }

    /// <summary>
    /// Initializes the map at once: its ground tiles, pathfinding over their terrain, then each ground tile's
    /// pathfinding point.
    /// </summary>
    public void Initialize(ICollection<(Vector2Int Position, TileId Tile)> tiles)
    {
        foreach (var (position, tile) in tiles)
            Grid.AddGroundTile(position, tile);

        InitializePathfinding(tiles);
        Pathfinding.IterateInitialization(0); // runs until pathfinding finished initializing

        foreach (var point in Pathfinding.GetTerrainPoints())
            Grid.SetPoint(point);

        IsInitialized = true;
    }

    /// <summary>
    /// Starts initializing pathfinding over the map's terrain; it continues with
    /// <see cref="IPathfinding.IterateInitialization"/> until <see cref="IPathfinding.FinishedInitializing"/>.
    /// </summary>
    public void InitializePathfinding(ICollection<(Vector2Int Position, TileId Tile)> tiles)
    {
        var initialPositionsAndTerrainIndexes = tiles
            .Select(x => (x.Position, new DijkstraMap.Terrain(_content.Tiles
                .First(y => y.Id.Equals(x.Tile)).Terrain.ToIndex())))
            .ToList();

        Pathfinding.Initialize(initialPositionsAndTerrainIndexes, new Configuration
        {
            MapSize = Size,
            TerrainWeights = _content.Tiles.ToDictionary(
                tile => tile.Terrain.ToIndex(),
                tile => tile.MovementCost),
            MaxSizeForPathfinding = _content.Entities.Units.Max(x => x.Size),
            MaxNumberOfTeams = _teams,
            DiagonalCost = MovementRules.DiagonalCost,
            SupportedConnectors = MovementRules.ClimbingConnectors(_content),
            DebugEnabled = false
        });
    }

    /// <summary>
    /// The entity occupies its tiles, and pathfinding routes around (or over) it. A doodad that doesn't occupy space
    /// only covers its tiles.
    /// </summary>
    /// <param name="entity">The entity.</param>
    /// <param name="highGroundLeavingAt">Positions whose high ground is about to leave (it doesn't count).</param>
    /// <returns>The tiles it newly occupies.</returns>
    public IList<Tile> AddOccupation(Entity entity, ICollection<Vector2Int>? highGroundLeavingAt = null)
    {
        if (entity is Doodad { OccupiesSpace: false } doodad)
            return Grid.AddDoodad(doodad);

        Pathfinding.ClearCache();

        var occupied = Grid.AddOccupation(entity, highGroundLeavingAt);
        if (entity.CountsAsStructure)
            foreach (var player in occupied.SelectMany(tile => tile.PlayersSeeing).Distinct().ToList())
                _seenStructures.Add((player, entity));

        var pathfindingEntity = new PathfindingEntity(entity.InstanceId, entity.PrimaryPosition, entity.Size,
            entity.Player.Team, entity.IsPointOnHighGround, 
            (point, team, passage) => entity.CanBeMovedThroughAt(point, team, passage),
            entity.AllowsConnectionBetweenPoints, entity.CanBeMovedOnAt)
        {
            OccupiesFootprint = entity.CountsAsUnit
        };
        Pathfinding.AddOrUpdateEntity(pathfindingEntity);
        Pathfinding.UpdateAround(entity.InstanceId);
        entity.PassRuleChanged -= OnPassRuleChanged;
        entity.PassRuleChanged += OnPassRuleChanged;

        return occupied;
    }

    /// <summary>
    /// The entity leaves its tiles and pathfinding.
    /// </summary>
    /// <returns>The tiles it occupied.</returns>
    public IList<Tile> RemoveOccupation(Entity entity)
    {
        if (entity is Doodad { OccupiesSpace: false } doodad)
            return Grid.RemoveDoodad(doodad);

        var tiles = Grid.RemoveOccupation(entity);
        entity.PassRuleChanged -= OnPassRuleChanged;
        _seenStructures.RemoveWhere(seen => seen.Structure.Equals(entity));

        Pathfinding.RemoveEntity(entity.InstanceId);
        Pathfinding.ClearCache();

        return tiles;
    }

    /// <summary>Who passes the entity changed: the pathfinding decides its points again.</summary>
    private void OnPassRuleChanged(Entity entity)
    {
        Pathfinding.ClearCache();
        Pathfinding.UpdateAround(entity.InstanceId);
    }

    /// <summary>The tiles currently held for entities coming there.</summary>
    public IReadOnlyList<Reservation> Reservations => _reservations;

    private readonly List<Reservation> _reservations = [];

    /// <summary>
    /// Holds the reservation's tiles: they count as occupied for targeting and placement, no unit can stop there and,
    /// unless it is passable, none can move through but a unit passing units when it is held for a unit.
    /// </summary>
    public void Reserve(Reservation reservation, IMapView view)
    {
        Pathfinding.ClearCache();
        _reservations.Add(reservation);
        foreach (var tile in ReservedTiles(reservation))
            tile.Reservation = reservation;

        var isHighGround = reservation.Tile.Point.IsHighGround;
        var pathfindingEntity = new PathfindingEntity(reservation.Id, reservation.Tile.Position,
            Vector2Int.One * reservation.Size, reservation.For.Player.Team, isHighGround,
            (_, _, passage) => reservation.Passable || (passage.ThroughUnits && reservation.For is Unit),
            (_, _, _) => true, (_, _) => false);
        Pathfinding.AddOrUpdateEntity(pathfindingEntity);
        Pathfinding.UpdateAround(reservation.Id);
        view.ShowReservation(reservation);
    }

    /// <summary>The reservation's tiles are free again.</summary>
    public void Release(Reservation reservation, IMapView view)
    {
        if (_reservations.Remove(reservation) is false)
            return;

        foreach (var tile in ReservedTiles(reservation).Where(tile => tile.Reservation == reservation))
            tile.Reservation = null;

        Pathfinding.RemoveEntity(reservation.Id);
        Pathfinding.ClearCache();
        view.HideReservation(reservation);
    }

    /// <summary>
    /// Whether the unit could be on the tile right away: its point is passable for its team and size, and nothing on
    /// its footprint keeps it from standing there (see <see cref="IPathfinding.CanStandOn"/>).
    /// </summary>
    public bool CanStandOn(Unit unit, Tile tile)
    {
        var team = unit.Player.Team;
        var size = unit.Size.X;
        return Pathfinding.CanStandOn(tile.Point, unit.Climbing, team, size, unit.InstanceId)
               && Pathfinding.GetPointById(tile.Point.Id, unit.Climbing, team, size).IsImpassable is false;
    }

    /// <summary>
    /// Moves the unit to the tile at once, without a path and without spending movement or an action: it leaves its
    /// tiles, is put on the tile (on high ground if the tile is), occupies its new tiles, sees from there and is
    /// reported as moved.
    /// </summary>
    public void TeleportUnit(Unit unit, Tile to, IMapView view)
    {
        var from = Grid.GetTile(unit.PrimaryPosition, unit.IsPointOnHighGround) ?? Grid.GetHighestTile(unit.PrimaryPosition)!;

        view.HideOccupation(unit, RemoveOccupation(unit));
        unit.TeleportTo(to);
        view.ShowTeleport(unit, from, to);
        view.ShowOccupation(unit, AddOccupation(unit));
        AddVision(unit, null, view);

        unit.CompleteMove(0f, Grid.GetOccupiedTiles(unit).ToList());
    }

    private IEnumerable<Tile> ReservedTiles(Reservation reservation) => IterateVector2Int
        .Positions(reservation.Tile.Position, reservation.Tile.Position + Vector2Int.One * reservation.Size)
        .Select(position => Grid.GetTile(position, reservation.Tile.Point.IsHighGround))
        .OfType<Tile>();

    /// <summary>
    /// The provider's high ground (on its owner) is added: high ground tiles exist for its positions and pathfinding
    /// can reach them.
    /// </summary>
    public void AddHighGround(HighGroundProvider provider)
    {
        foreach (var position in provider.LevelByPosition.Keys)
            Grid.EnsureHighGroundTile(position);

        Pathfinding.ClearCache();
        var entityId = provider.Owner.InstanceId;
        if (provider is Ascendable)
            Pathfinding.AddAscendableHighGround(entityId, provider.LeveledPositions);
        else
            Pathfinding.AddHighGround(entityId, provider.LevelByPosition.Keys);
        Pathfinding.UpdateAround(entityId);

        HighGroundUpdated(provider, true);
    }

    public void RemoveHighGround(HighGroundProvider provider)
    {
        Pathfinding.ClearCache();
        var entityId = provider.Owner.InstanceId;
        if (provider is Ascendable)
            Pathfinding.RemoveAscendableHighGround(entityId);
        else
            Pathfinding.RemoveHighGround(entityId);
        Pathfinding.UpdateAround(entityId);

        HighGroundUpdated(provider, false);
    }

    /// <summary>
    /// Whether a unit of the blueprint's size and the player's team, climbing so, could stand on the tile while it is
    /// not on the map yet (where an effect would create it; see <see cref="CanStandOn(Unit, Tile)"/>), as if the entity
    /// ignored, if any, weren't there (the one it would replace).
    /// </summary>
    public bool CanStandOn(Data.Unit blueprint, LowHighGroundConnector climbing, Player player, Tile tile,
        Entity? ignoring = null)
        => tile.Point is { } point
           && (ignoring is null
               ? Pathfinding.CanStandOn(point, climbing, player.Team, blueprint.Size)
               : Pathfinding.CanStandOn(point, climbing, player.Team, blueprint.Size, [ignoring.InstanceId]))
           && Pathfinding.GetPointById(point.Id, climbing, player.Team, blueprint.Size).IsImpassable is false;

    /// <summary>
    /// Whether a structure of the blueprint could stand with its primary tile at the position, turned so, while it is
    /// not on the map yet (where an effect would create it), as if the entity ignored, if any, weren't there (the one
    /// it would replace): every tile is free low ground without mountains (but those the replaced one stands on),
    /// nobody on it at any level and nothing held for an entity coming there.
    /// </summary>
    public bool CanStandOn(Data.Structure blueprint, Vector2Int at, IsometricRotation rotation, Entity? ignoring = null)
    {
        var footprint = new StructureFootprint(blueprint);
        for (var turns = IsometricRotation.BottomRight.CountTo(rotation); turns > 0; turns--)
            footprint.RotateClockwise();

        return new Area(at, footprint.Size).ToList().All(position =>
            Grid.GetTile(position, false) is { } ground
            && (ground.Terrain.Equals(Terrain.Mountains) is false
                || ignoring?.OccupyingPositions.Contains(position) is true)
            && IsFree(ground)
            && (Grid.GetTile(position, true) is not { } above
                || (IsFree(above) && Grid.EntitiesOn(above).All(entity => entity.Equals(ignoring)))));

        bool IsFree(Tile tile) => tile.Reservation is null
                                  && tile.GetOccupants().All(entity => entity.Equals(ignoring));
    }

    /// <summary>
    /// Whether something occupying space could be put on the area at the level right away (where an effect would create it):
    /// every tile of it is on the map, no mountains, nobody on it and nothing held for an entity coming there.
    /// </summary>
    public bool IsFree(Area area, bool isOnHighGround) => area.ToList().All(position =>
        Grid.GetTile(position, isOnHighGround) is { Reservation: null } tile
        && tile.Terrain.Equals(Terrain.Mountains) is false
        && tile.GetOccupants().Any() is false);

    /// <summary>
    /// Whether the unit can stand where it is (e.g. a unit being placed): its point is passable for its team and size,
    /// and nothing on its footprint keeps it from standing there (see <see cref="IPathfinding.CanStandOn"/>).
    /// </summary>
    public bool CanStandWhereItIs(Unit unit)
    {
        return Grid.GetHighestTile(unit.PrimaryPosition) is { Point: not null } tile && CanStandOn(unit, tile);
    }

    /// <summary>
    /// Moves a unit along a path of pathfinding points (as its owner chose them): it sees along the path, leaves its
    /// tiles, moves (<see cref="Unit.Move"/>) and occupies its new tiles; the other members of its body follow it at their
    /// offsets (<see cref="IPathfinding.GetBodyMemberPoints"/>) and what the body drags, if anything, follows the member
    /// it is tethered to (<see cref="IPathfinding.GetFollowerPoints"/>). Then the unit is reported as moved, with what it
    /// carried (<see cref="Unit.Dragging"/>): being carried isn't a move of the carried entity's own. The tiles each of
    /// them left are the caller's to report (<see cref="UnitMove.ReportLeftTiles"/>), once the whole move is over.
    /// </summary>
    /// <param name="body">The body the unit stands in, where it stands before the move (none: the unit alone).</param>
    /// <param name="pushed">A push (see <see cref="Movement.Push"/>): the unit spends nothing and is shown pushed.
    /// </param>
    public UnitMove MoveUnit(Unit unit, IEnumerable<int> pathPointIds, IMapView view, EntityBody? body = null,
        bool pushed = false)
    {
        var path = pathPointIds
            .Select(id => Pathfinding.GetPointById(id, unit.Climbing, unit.Player.Team, unit.Size.X))
            .ToList();
        var carried = body is null ? [] : Carried(unit, body, path);

        var passed = Grid.GetDilated(path, unit.Size.X).ToList();
        AddVision(unit, passed.Select(tile => new VisionSource(tile.Position, tile.IsHighGroundTile)), view);

        view.HideOccupation(unit, RemoveOccupation(unit));

        var tiles = path.Select(Grid.GetTile).OfType<Tile>().ToList();
        var stepWeights = path.Zip(path.Skip(1), (from, to) => Pathfinding.GetStepWeight(from, to, unit.Climbing, 
            unit.Player.Team, unit.Size.X, unit.Passage)).ToList();
        float movementSpent;
        if (pushed)
        {
            movementSpent = 0f;
            unit.MoveAlong(tiles);
            view.ShowPushed(unit, tiles);
        }
        else
        {
            movementSpent = unit.Move(tiles, stepWeights);
            view.ShowMove(unit, tiles);
        }

        view.ShowOccupation(unit, AddOccupation(unit));

        var draggedAlong = carried
            .Select(each => Drag(each.Entity, each.Tiles, view))
            .OfType<(Entity Entity, IReadOnlyList<Tile> Tiles)>()
            .ToList();

        unit.CompleteMove(movementSpent, passed, draggedAlong);

        return new UnitMove(unit, movementSpent, tiles, draggedAlong);
    }

    /// <summary>
    /// What the unit carries along the path: the other members of its body, each at its offset, then what the body
    /// drags, by the follow of the member it is tethered to; each with its tiles at every step.
    /// </summary>
    private List<(Entity Entity, IReadOnlyList<Tile> Tiles)> Carried(Unit unit, EntityBody body, IList<Point> path)
    {
        var carried = body.OthersThan(unit)
            .Select(other => (other, (IReadOnlyList<Tile>)Pathfinding
                .GetBodyMemberPoints(path, EntityBody.MemberOf(other, unit))
                .Select(Grid.GetTile).OfType<Tile>().ToList()))
            .ToList();
        if (body.Dragged?.Owner is { } dragged && body.Follower(Grid) is { } follower)
            carried.Add((dragged, Pathfinding.GetFollowerPoints(path, unit.Size.X, follower, unit.Climbing, 
                    body.For(unit))
                .Select(Grid.GetTile).OfType<Tile>().ToList()));
        return carried;
    }

    /// <summary>
    /// The entity is carried along its tiles, spending nothing (<see cref="Entity.MoveAlong"/>): it leaves its tiles,
    /// moves along them (an actor seeing along them) and occupies (or covers) its new tiles; nothing when it stays where
    /// it is (it is only shown waiting, in step with the unit, whose move may go on in another part).
    /// </summary>
    private (Entity Entity, IReadOnlyList<Tile> Tiles)? Drag(Entity entity, IReadOnlyList<Tile> tiles, IMapView view)
    {
        if (tiles.Count < 2)
            return null;

        if (tiles.All(tile => tile.Equals(tiles[0])))
        {
            view.ShowDragged(entity, tiles.ToList());
            return null;
        }

        AddVision(entity, tiles.SelectMany(tile => Grid.GetFootprint(tile, entity.Size))
            .Select(tile => new VisionSource(tile.Position, tile.IsHighGroundTile)), view);
        view.HideOccupation(entity, RemoveOccupation(entity));
        entity.MoveAlong(tiles);
        view.ShowDragged(entity, tiles.ToList());
        view.ShowOccupation(entity, AddOccupation(entity));
        return (entity, tiles);
    }

    /// <summary>
    /// An entity other than a unit (e.g. a cargo standing for its hauler) pushed along the tiles (one for each step, the
    /// first where it stands), spending nothing (<see cref="Entity.MoveAlong"/>): it leaves its tiles, moves (an actor
    /// seeing along its way) and occupies (or covers) its new tiles.
    /// </summary>
    public void PushEntity(Entity entity, IReadOnlyList<Tile> tiles, IMapView view)
    {
        AddVision(entity, tiles.SelectMany(tile => Grid.GetFootprint(tile, entity.Size))
            .Select(tile => new VisionSource(tile.Position, tile.IsHighGroundTile)), view);
        view.HideOccupation(entity, RemoveOccupation(entity));
        entity.MoveAlong(tiles);
        view.ShowPushed(entity, tiles.ToList());
        view.ShowOccupation(entity, AddOccupation(entity));
    }

    /// <summary>
    /// Vision is seen anew: every tile is hidden, then each entity (in the given order) reveals what it sees.
    /// </summary>
    public void UpdateVision(IEnumerable<Entity> entities, IMapView view)
    {
        var hidden = new List<Tile>();
        Grid.ClearVision(hidden.Add);
        view.HideVision(hidden);

        foreach (var entity in entities)
            AddVision(entity, null, view);
    }

    /// <summary>
    /// The entity reveals what it sees (also along the path it moves on, if given; see <see cref="Entity.GetVision"/>) to
    /// the players seeing with it (<see cref="Entity.GivesVisionTo"/>).
    /// </summary>
    public void AddVision(Entity entity, IEnumerable<VisionSource>? alongPath, IMapView view)
    {
        if (entity.GetVision(alongPath) is not { } vision)
            return;

        foreach (var player in _players.Where(entity.GivesVisionTo))
        {
            var revealed = new List<Tile>();
            Grid.AddVision(vision.From, vision.Range, player, _options.UseLineOfSight, revealed.Add);
            foreach (var structure in revealed.SelectMany(tile => tile.Occupants)
                         .Where(occupant => occupant.CountsAsStructure).ToList())
                _seenStructures.Add((player, structure));
            view.ShowVision(player, revealed);
        }
    }

    private void OnPathfindingPointAdded(Point point)
    {
        if (point.IsHighGround)
            Grid.OnHighGroundPointCreated(point);
    }

    private void OnPathfindingPointRemoved(Point point)
    {
        if (point.IsHighGround)
            Grid.OnHighGroundPointRemoved(point);
    }
}
