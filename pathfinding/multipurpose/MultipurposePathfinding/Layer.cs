using DijkstraMap;
using DijkstraMap.Methods;
using LowAgeCommon;
using LowAgeCommon.Copying;

namespace MultipurposePathfinding;

/// <summary>
/// The graph of one kind of mover: how it climbs, its team and its size. It holds the points' states, their connections
/// and the searches over them. A point's id follows from its position and level (<see cref="IdOf"/>).
/// </summary>
internal sealed class Layer : ICopiesItself
{
    private readonly Configuration _config;
    private readonly PointStates _states;
    private readonly Point?[] _points;

    public LowHighGroundConnector Connector { get; }
    public Team Team { get; }
    public PathfindingSize Size { get; }

    /// <summary>The connections between the points.</summary>
    public Dijkstra Map { get; }

    /// <summary>A layer with every position's low ground point, connected as the grid is.</summary>
    /// <param name="map">The grid.</param>
    /// <param name="states">Its points' states.</param>
    public Layer(Configuration config, LowHighGroundConnector connector, Team team, PathfindingSize size, Dijkstra map,
        PointStates states)
    {
        _config = config;
        Connector = connector;
        Team = team;
        Size = size;
        Map = map;
        _states = states;
        _points = new Point?[Capacity(config)];
    }

    /// <summary>
    /// A copy that changes on its own from now on; it shares what neither has changed since, so it costs next to nothing.
    /// </summary>
    object ICopiesItself.CopyItself(ObjectCopier copier)
        => new Layer(_config, Connector, Team, Size, copier.CopyOf(Map)!, copier.CopyOf(_states)!);

    /// <summary>All point ids of a map are below it.</summary>
    public static int Capacity(Configuration config) => 2 * config.MapSize.X * config.MapSize.Y + 1;

    /// <summary>The point's id; 0, which no point has, for a position off the map.</summary>
    public static int IdOf(Configuration config, Vector2Int position, bool isHighGround)
        => (uint)position.X >= (uint)config.MapSize.X || (uint)position.Y >= (uint)config.MapSize.Y
            ? 0
            : (isHighGround ? config.MapSize.X * config.MapSize.Y : 0) + position.X * config.MapSize.Y + position.Y + 1;

    public int IdOf(Vector2Int position, bool isHighGround) => IdOf(_config, position, isHighGround);

    public bool Contains(int id) => _states[id].Exists;

    public bool Contains(Vector2Int position, bool isHighGround) => Contains(IdOf(position, isHighGround));

    public PointState StateOf(int id) => _states[id];

    /// <summary>The id of the high ground point at the position, or of the low ground one if there is none.</summary>
    public int HighestIdAt(Vector2Int position)
        => IdOf(position, true) is var high && Contains(high) ? high : IdOf(position, false);

    /// <summary>
    /// The point with the id: the same object as long as it is in the graph, which always tells its current state.
    /// </summary>
    public Point PointOf(int id)
    {
        if (Contains(id) is false)
            throw new KeyNotFoundException($"There is no point {id} in the graph.");

        return _points[id] ??= CreatePoint(id);
    }

    private Point CreatePoint(int id)
    {
        var lowGroundPoints = _config.MapSize.X * _config.MapSize.Y;
        var index = (id - 1) % lowGroundPoints;
        return new Point
        {
            Id = id,
            Position = new Vector2Int(index / _config.MapSize.Y, index % _config.MapSize.Y),
            IsHighGround = id > lowGroundPoints,
            HighGroundAscensionLevel = _states[id].HighGroundAscensionLevel,
            Configuration = _config,
            States = _states
        };
    }

    public void Add(int id, bool connectedToLowGround, int highGroundAscensionLevel, int originalTerrainIndex)
    {
        _states.Own(id) = new PointState
        {
            Exists = true, ConnectedToLowGround = connectedToLowGround, OriginalTerrainIndex = originalTerrainIndex,
            HighGroundAscensionLevel = highGroundAscensionLevel
        };
        _points[id] = null;
        Map.AddPoint(id, CalculatedTerrainIndexOf(id));
    }

    public void Remove(int id)
    {
        _states.Own(id).Exists = false;
        _points[id] = null;
        Map.RemovePoint(id);
    }

    public void SetImpassable(int id, bool to)
    {
        if (_states[id].IsSetImpassable != to)
            _states.Own(id).IsSetImpassable = to;
        Map.SetTerrainForPoint(id, CalculatedTerrainIndexOf(id));
    }

    public void SetConnectedToLowGround(int id)
    {
        if (_states[id].ConnectedToLowGround is false)
            _states.Own(id).ConnectedToLowGround = true;
    }

    public void SetTerrain(int id, int terrainIndex, bool resetImpassable)
    {
        var state = _states[id];
        if (state.OriginalTerrainIndex != terrainIndex)
            _states.Own(id).OriginalTerrainIndex = terrainIndex;
        if (resetImpassable && state.IsSetImpassable)
            _states.Own(id).IsSetImpassable = false;
        Map.SetTerrainForPoint(id, terrainIndex);
    }

    /// <summary>Whether the position has a low ground point and no high ground above it.</summary>
    public bool IsLowGroundAt(Vector2Int position)
        => Contains(position, false) && Contains(position, true) is false;

    /// <summary>
    /// The two diagonal connections between four low ground points in a square: a passable pair is cut off from each other
    /// when both points across are impassable (what <see cref="Graph"/> decides for any points, for the low ground).
    /// </summary>
    public void UpdateDiagonalConnectionsOnLowGround(int point, int diagonal, int right, int bottom)
    {
        var acrossOne = IsImpassable(point) && IsImpassable(diagonal);
        var acrossOther = IsImpassable(right) && IsImpassable(bottom);
        Map.ConnectPoints(point, diagonal,
            acrossOther && IsImpassable(point) is false && IsImpassable(diagonal) is false
                ? float.PositiveInfinity
                : _config.DiagonalCost);
        Map.ConnectPoints(right, bottom,
            acrossOne && IsImpassable(right) is false && IsImpassable(bottom) is false
                ? float.PositiveInfinity
                : _config.DiagonalCost);
    }

    public bool IsHighGround(int id) => id > _config.MapSize.X * _config.MapSize.Y;

    /// <summary>As <see cref="Point.IsImpassable"/>.</summary>
    public bool IsImpassable(int id) => _states[id].IsSetImpassable
                                        || float.IsPositiveInfinity(_config.TerrainWeights[CalculatedTerrainIndexOf(id)]);

    private int CalculatedTerrainIndexOf(int id) => _states[id] is var state && state.IsSetImpassable
        ? _config.ImpassableIndex
        : IsHighGround(id) ? _config.HighGroundIndex : state.OriginalTerrainIndex;
}
