using DijkstraMap;
using DijkstraMap.Methods;
using LowAgeCommon;

namespace MultipurposePathfinding;

/// <summary>
/// <para>
/// Extends <see cref="DijkstraMap.Dijkstra"/> with additional dimensions: size, team. Manages the resulting
/// multiple <see cref="DijkstraMap.Dijkstra"/>s and <see cref="Point"/>s within.
/// </para>
/// <para>
/// "Main" graph implies a size of 1 and *any* team.
/// </para>
/// </summary>
internal class Graph
{
    public IList<Team> SupportedTeams { get; } = new List<Team>();
    public IList<PathfindingSize> SupportedSizes { get; } = new List<PathfindingSize>();
    public IList<LowHighGroundConnector> SupportedConnectors { get; } = new List<LowHighGroundConnector>();

    private Configuration Config { get; set; } = new();

    private class PointById : Dictionary<int, Point>;
    private class PointByIdBySize : Dictionary<PathfindingSize, PointById>;
    private class PointByIdBySizeByTeam : Dictionary<Team, PointByIdBySize>;
    private Dictionary<LowHighGroundConnector, PointByIdBySizeByTeam> 
        PointByIdBySizeByTeamByConnector { get; } = new();

    private class PointIdByPosition : Dictionary<(Vector2Int, bool), int>;
    private class PointIdByPositionBySize : Dictionary<PathfindingSize, PointIdByPosition>;
    private class PointIdByPositionBySizeByTeam : Dictionary<Team, PointIdByPositionBySize>;
    private Dictionary<LowHighGroundConnector, PointIdByPositionBySizeByTeam> 
        PointIdByPositionBySizeByTeamByConnector { get; } = new();

    private class DijkstraMapBySize : Dictionary<PathfindingSize, Dijkstra>;
    private class DijkstraMapBySizeByTeam : Dictionary<Team, DijkstraMapBySize>;
    private Dictionary<LowHighGroundConnector, DijkstraMapBySizeByTeam> 
        DijkstraMapBySizeByTeamByConnector { get; } = new();
        
    private Dijkstra MainDijkstraMap(LowHighGroundConnector connector, Team team)
        => DijkstraMapBySizeByTeamByConnector[connector][team][1];

    private Dictionary<PathfindingSize, Dijkstra> NonMainDijkstraMaps(LowHighGroundConnector connector, Team team)
        => DijkstraMapBySizeByTeamByConnector[connector][team]
            .OrderBy(pair => pair.Key)
            .Skip(1)
            .ToDictionary(pair => pair.Key, pair => pair.Value);

    #region Initialization

    public void Initialize(Configuration configuration)
    {
        Config = configuration;

        Config.TerrainWeights[Config.ImpassableIndex] = float.PositiveInfinity;
        Config.TerrainWeights[Config.HighGroundIndex] = 1.0f;

        foreach (var connector in Config.SupportedConnectors.ToHashSet())
        {
            SupportedConnectors.Add(connector);
        }

        for (var team = 1; team <= Config.MaxNumberOfTeams.Value; team++)
        {
            SupportedTeams.Add(team);
        }
            
        for (var size = 1; size <= Config.MaxSizeForPathfinding.Value; size++)
        {
            SupportedSizes.Add(size);
        }

        foreach (var connector in SupportedConnectors)
        {
            PointByIdBySizeByTeamByConnector[connector] = new PointByIdBySizeByTeam();
            PointIdByPositionBySizeByTeamByConnector[connector] = new PointIdByPositionBySizeByTeam();
            DijkstraMapBySizeByTeamByConnector[connector] = new DijkstraMapBySizeByTeam();
                
            foreach (var team in SupportedTeams)
            {
                PointByIdBySizeByTeamByConnector[connector][team] = new PointByIdBySize();
                PointIdByPositionBySizeByTeamByConnector[connector][team] = new PointIdByPositionBySize();
                DijkstraMapBySizeByTeamByConnector[connector][team] = new DijkstraMapBySize();
                
                foreach (var size in SupportedSizes)
                {
                    PointByIdBySizeByTeamByConnector[connector][team][size] = new PointById();
                    PointIdByPositionBySizeByTeamByConnector[connector][team][size] = new PointIdByPosition();

                    var dijkstraMap = new Dijkstra();
                    DijkstraMapBySizeByTeamByConnector[connector][team][size] = dijkstraMap;
                }
            }
        }
    }

    /// <summary>
    /// Creates a square grid of points for all teams and entity sizes, and returns all points and their IDs (which
    /// are same across all graphs for all teams and entity sizes). Uses <see cref="Configuration.BaseTerrain"/>
    /// to set all the points terrain to initially.
    /// </summary>
    public Dictionary<Vector2Int, int> InitializeSquareGrid()
    {
        var pointIdByPositionResult = new Dictionary<Vector2Int, int>();
        var terrainIndex = Config.BaseTerrain;

        foreach (var connector in SupportedConnectors)
        {
            foreach (var team in SupportedTeams)
            {
                var mainDijkstraMap = MainDijkstraMap(connector, team);
                var graph = mainDijkstraMap.AddSquareGrid(
                    Config.MapSize.X,
                    Config.MapSize.Y,
                    initialOffset: new Vector2Int(),
                    defaultTerrain: terrainIndex,
                    orthogonalCost: 1.0f,
                    diagonalCost: Config.DiagonalCost);
                pointIdByPositionResult = SetBasePoints(connector, team, 1, graph, 
                    terrainIndex);
                
                foreach (var nonMainDijkstraMap in NonMainDijkstraMaps(connector, team))
                {
                    nonMainDijkstraMap.Value.DuplicateGraphFrom(mainDijkstraMap);
                    SetBasePoints(connector, team, nonMainDijkstraMap.Key, graph, terrainIndex);
                }
            }
        }

        return pointIdByPositionResult;
    }

    private Dictionary<Vector2Int, int> SetBasePoints(LowHighGroundConnector connector, Team team, 
        PathfindingSize size, Dictionary<Vector2Int, PointId> graph, int basePointTerrainIndex)
    {
        var pointIdByPosition = new Dictionary<Vector2Int, int>();

        foreach (var (position, pointId) in graph)
        {
            var id = pointId.Value;
            var point = new Point
            {
                Id = id,
                Position = position,
                IsHighGround = false,
                HighGroundAscensionLevel = 0,
                ConnectedToLowGround = false,
                OriginalTerrainIndex = basePointTerrainIndex,
                IsImpassable = false,
                Configuration = Config
            };

            PointByIdBySizeByTeamByConnector[connector][team][size][id] = point;
            PointIdByPositionBySizeByTeamByConnector[connector][team][size][(position, false)] = id;
            pointIdByPosition[position] = id;
        }

        return pointIdByPosition;
    }

    #endregion

    public bool IsSupported(LowHighGroundConnector connector, Team team, PathfindingSize size) 
        => SupportedConnectors.Contains(connector) && SupportedTeams.Contains(team) && SupportedSizes.Contains(size);

    #region Terrain

    public void SetTerrainForPoint(Vector2Int coordinates, Terrain terrainIndex, 
        Vector2Int lowerBounds, Vector2Int upperBounds, bool resetImpassable = false)
    {
        if (TryGetMainPointId(coordinates, out _, false) is false)
            return;

        foreach (var connector in SupportedConnectors)
        {
            foreach (var team in SupportedTeams)
            {
                foreach (var size in SupportedSizes)
                {
                    var from = coordinates - Vector2Int.One * size.Value + Vector2Int.One;
                    var to = coordinates + Vector2Int.One;
                    var dilatedPositions = IterateVector2Int.Positions(
                        from.ClampBetween(lowerBounds, upperBounds),
                        to.ClampBetween(lowerBounds, upperBounds));
                    
                    foreach (var position in dilatedPositions)
                    {
                        if (TryGetPointId(position, connector, team, size, out var pointId) is false)
                            continue;

                        var point = GetPoint(pointId, connector, team, size);
                        
                        var isOnBoundary = position.X == Config.MapSize.X - size.Value + 1
                                           || position.Y == Config.MapSize.Y - size.Value + 1;
                        point.OriginalTerrainIndex = isOnBoundary 
                            ? Config.ImpassableIndex 
                            : terrainIndex.Value;
                        
                        if (resetImpassable)
                            point.IsImpassable = false;
                        
                        DijkstraMapBySizeByTeamByConnector[connector][team][size].SetTerrainForPoint(
                            point.Id, point.OriginalTerrainIndex);
                    }
                }
            }
        }
    }

    /// <summary>
    /// Sets points as impassable for all <see cref="SupportedTeams"/> and <see cref="SupportedSizes"/>.
    /// </summary>
    public void SetPointsImpassable(bool to, IEnumerable<Point> points)
    {
        foreach (var originPoint in points)
        {
            foreach (var connector in SupportedConnectors)
            {
                foreach (var team in SupportedTeams)
                {
                    foreach (var size in SupportedSizes)
                    {
                        var dilatedPositions = IterateVector2Int.Positions(
                            originPoint.Position - Vector2Int.One * size.Value + Vector2Int.One,
                            originPoint.Position + Vector2Int.One);

                        foreach (var position in dilatedPositions)
                        {
                            if (TryGetPointId(position, connector, team, size, out var pointId) is false)
                                continue;

                            SetPointImpassable(to, pointId, connector, team, size);
                        }
                    }
                }
            }
                
        }
    }

    public void SetPointImpassable(bool to, int pointId, LowHighGroundConnector connector, Team team, 
        PathfindingSize size)
    {
        var point = GetPoint(pointId, connector, team, size);
            
        point.IsImpassable = to;
        DijkstraMapBySizeByTeamByConnector[connector][team][size]
            .SetTerrainForPoint(point.Id, point.CalculatedTerrainIndex);
    }

    public void UpdateDiagonalConnection(Vector2Int position)
    {
        var diagonalPosition = position + Vector2Int.One;
        if (diagonalPosition.IsInBoundsOf(Config.MapSize) is false)
            return;

        var rightPosition = position + Vector2Int.Right;
        var bottomPosition = position + Vector2Int.Down;

        foreach (var connector in SupportedConnectors)
        {
            foreach (var team in SupportedTeams)
            {
                foreach (var size in SupportedSizes)
                {
                    var point = GetHighestPoint(position, connector, team, size);
                    var rightNeighbour = GetHighestPoint(rightPosition, connector, team, size);
                    var bottomNeighbour = GetHighestPoint(bottomPosition, connector, team, size);
                    var diagonalNeighbour = GetHighestPoint(diagonalPosition, connector, team, size);

                    ApplyDiagonalConnectionsForPoints(
                        point,
                        diagonalNeighbour,
                        rightNeighbour,
                        bottomNeighbour,
                        connector,
                        team,
                        size);
                }
            }
        }
            
    }

    private void ApplyDiagonalConnectionsForPoints(Point point, Point diagonalNeighbour, Point rightNeighbour,
        Point bottomNeighbour, LowHighGroundConnector connector, Team team, PathfindingSize size)
    {
        // .x
        // x.
        ConnectPoints(
            point, 
            diagonalNeighbour, 
            PointsShouldBeDiagonallyConnected(
                point, 
                diagonalNeighbour,
                rightNeighbour, 
                bottomNeighbour,
            connector, team, size, IsImpassable), connector, team, size);

        // x.
        // .x
        ConnectPoints(
            rightNeighbour, 
            bottomNeighbour, 
            PointsShouldBeDiagonallyConnected(
                rightNeighbour, 
                bottomNeighbour, 
                point, 
                diagonalNeighbour,
            connector, team, size, IsImpassable), connector, team, size);
    }

    private static bool IsImpassable(Point point) => point.IsImpassable;

    /// <summary>
    /// The weight the diagonal connection from <paramref name="from"/> to <paramref name="to"/> (the highest points
    /// at their positions) would have if each point were impassable as <paramref name="isImpassable"/> says: the
    /// corner rule (<see cref="PointsShouldBeDiagonallyConnected"/>) read with it, at the diagonal's cost (infinite
    /// where it isn't allowed).
    /// </summary>
    public float GetDiagonalConnectionWeight(Point from, Point to, LowHighGroundConnector connector, Team team,
        PathfindingSize size, Func<Point, bool> isImpassable)
    {
        var crossA = GetHighestPoint(new Vector2Int(from.Position.X, to.Position.Y), connector, team, size);
        var crossB = GetHighestPoint(new Vector2Int(to.Position.X, from.Position.Y), connector, team, size);
        var allowed = PointsShouldBeDiagonallyConnected(from, to, crossA, crossB, connector, team, size,
            isImpassable);
        var cost = GetOneDirectionalCostBetweenPoints(from, to, allowed, connector);
        return cost == int.MaxValue ? float.PositiveInfinity : cost * Config.DiagonalCost;
    }

    /// <summary>
    /// Returns true if <see cref="pointA"/> and <see cref="pointB"/> should be diagonally connected, when checked
    /// against the cross points (each impassable as <paramref name="isImpassable"/> says), in a pattern like so
    /// (. - point, x - cross point):
    /// <code>
    /// .x
    /// x.
    /// </code>
    /// Note: this method assumes that all given points and cross points are the highest possible points (high
    /// ground, if possible). 
    /// </summary>
    private bool PointsShouldBeDiagonallyConnected(Point pointA, Point pointB, Point crossPointA, Point crossPointB, 
        LowHighGroundConnector connector, Team team, PathfindingSize size, Func<Point, bool> isImpassable)
    {
        if (isImpassable(crossPointA) && isImpassable(crossPointB)
            && isImpassable(pointA) is false && isImpassable(pointB) is false)
            return false;

        if (pointA.IsHighGround && pointB.IsHighGround)
        {
            if (crossPointA.IsLowGround
                && crossPointB.IsLowGround
                && HighGroundPointHasLowGroundConnections(pointA, connector, team, size) is false
                && HighGroundPointHasLowGroundConnections(pointB, connector, team, size) is false)
                return false;

            if ((crossPointA.IsLowGround && crossPointB.IsHighGround && isImpassable(crossPointB))
                || (crossPointB.IsLowGround && crossPointA.IsHighGround && isImpassable(crossPointA)))
                return false;
        }

        if (pointA.IsHighGround && pointB.IsLowGround)
        {
            if (HighGroundPointHasLowGroundConnections(pointA, connector, team, size) is false)
                return false;
        }

        if (pointA.IsLowGround && pointB.IsHighGround)
        {
            if (HighGroundPointHasLowGroundConnections(pointB, connector, team, size) is false)
                return false;
        }

        if (pointA.IsLowGround && pointB.IsLowGround && crossPointA.IsHighGround && crossPointB.IsHighGround)
        {
            if (HighGroundPointHasLowGroundConnections(crossPointA, connector, team, size) is false
                && HighGroundPointHasLowGroundConnections(crossPointB, connector, team, size) is false)
                return false;
        }

        return true; 
    }

    public bool HighGroundPointHasLowGroundConnections(Point point, LowHighGroundConnector connector, 
        Team team, PathfindingSize size)
    {
        if (point.IsLowGround)
            return false;

        var result = point.Position.AdjacentPositions()
            .Where(adjacentPosition => ContainsPoint(adjacentPosition, connector, team, size, false))
            .Select(adjacentPosition => GetPoint(adjacentPosition, connector, team, size, false))
            .Any(adjacentPoint => HasConnection(point, adjacentPoint, connector, team, size) 
                                  && HasInfiniteConnectionWeight(point, adjacentPoint, connector, team, size) is false
                                  && HasInfiniteConnectionWeight(adjacentPoint, point, connector, team, size) is false);
            
        return result;
    }
    
    public bool HighGroundPointHasLowGroundConnection(Point highGroundPoint, Point lowGroundPoint, 
        LowHighGroundConnector connector, Team team, PathfindingSize size)
    {
        if (highGroundPoint.IsLowGround)
            return false;

        if (highGroundPoint is { IsHighGround: true, ConnectedToLowGround: false })
            return false;

        return IsTraversable(highGroundPoint, lowGroundPoint, connector, team, size)
               && IsTraversable(lowGroundPoint, highGroundPoint, connector, team, size);
    }

    #endregion

    #region Points

    /// <summary>
    /// Gets all terrain (low ground) points from the main (1x1) graph. Can be used to get actual terrain of a point.
    /// Terrain is the same for all teams and for all connectors.
    /// </summary>
    public IEnumerable<Point> GetTerrainPoints() 
        => PointByIdBySizeByTeamByConnector[LowHighGroundConnector.Default][1][1]
            .Values.Where(x => x.IsLowGround);

    /// <summary>
    /// Returned <see cref="Point"/> can be null.
    /// </summary>
    public Point? GetTerrainPoint(int id)
    {
        var point = GetPoint(id, LowHighGroundConnector.Default, 1, 1);
        if (point.IsHighGround)
            return null;
        return point;
    }

    /// <summary>
    /// Resets the points to the initial terrain and adds connections to all points for all pathfinding sizes and
    /// teams. Removes high ground points in the process.
    /// </summary>
    public void ResetToTerrainPoints(Vector2Int lowerBounds, Vector2Int upperBounds)
    {
        var positionsByTerrain = new Dictionary<Terrain, IList<Vector2Int>>();
        foreach (var terrain in Config.TerrainsInAscendingWeights)
        {
            positionsByTerrain[terrain] = new List<Vector2Int>();
        }
            
        var boundsOffset = Vector2Int.One * Config.MaxSizeForPathfinding.Value;
        foreach (var position in IterateVector2Int.Positions(lowerBounds, upperBounds + boundsOffset))
        {
            var isWithinBounds = position.IsInBoundsOf(lowerBounds, upperBounds);
                
            var highGroundPointExists = TryGetMainPointId(position, 
                out var highGroundPointId, true);
            if (highGroundPointExists && isWithinBounds)
                RemoveAllPoints(highGroundPointId);

            var lowGroundPointExists = TryGetMainPointId(position, 
                out var lowGroundPointId, false);
            if (lowGroundPointExists is false)
                continue;

            var point = GetMainPoint(lowGroundPointId);
            positionsByTerrain[point.OriginalTerrainIndex].Add(point.Position);

            if (isWithinBounds is false)
                continue;
                
            foreach (var adjacentPosition in point.Position.AdjacentPositions())
            {
                var adjacentPointExists = TryGetMainPointId(adjacentPosition, 
                    out var adjacentPointId, false);
                if (adjacentPointExists is false)
                    continue;

                var adjacentPoint = GetMainPoint(adjacentPointId);
                ConnectPoints(point, adjacentPoint);
            }
        }

        foreach (var terrain in Config.TerrainsInAscendingWeights)
        {
            foreach (var position in positionsByTerrain[terrain])
            {
                SetTerrainForPoint(position, terrain, 
                    lowerBounds, upperBounds, true);
            }
        }
    }

    public Point GetPoint(int id, LowHighGroundConnector connector, Team team, PathfindingSize size) 
        => PointByIdBySizeByTeamByConnector[connector][team][size][id];

    public Point GetPoint(Vector2Int position, LowHighGroundConnector connector, Team team, PathfindingSize size, 
        bool isHighGround) 
        => GetPoint(GetPointId(position, connector, team, size, isHighGround), connector, team, size);

    public Point GetMainPoint(Vector2Int position, bool isHighGround, LowHighGroundConnector? connector = null, 
        Team? team = null)
        => GetPoint(position, connector ?? LowHighGroundConnector.Default, team ?? new Team(1), 1, 
            isHighGround);

    public Point GetMainPoint(int id, LowHighGroundConnector? connector = null, Team? team = null) 
        => GetPoint(id, connector ?? LowHighGroundConnector.Default, team ?? new Team(1), 1);

    /// <summary>
    /// Will throw exception if invalid position, team or size is inputted, these should be validated
    /// before calling this endpoint.
    /// </summary>
    public Point GetHighestPoint(Vector2Int position, LowHighGroundConnector connector, Team team, 
        PathfindingSize size)
    {
        if (ContainsPoint(position, connector, team, size, true))
        {
            return GetPoint(position, connector, team, size, true);
        }

        return GetPoint(position, connector, team, size, false);
    }

    public bool ContainsMainPoint(Vector2Int position, bool isHighGround, LowHighGroundConnector? connector = null,
        Team? team = null)
        => ContainsPoint(position, connector ?? LowHighGroundConnector.Default, team ?? new Team(1), 1, 
            isHighGround);

    public bool ContainsPoint(Vector2Int position, LowHighGroundConnector connector, Team team, 
        PathfindingSize size, bool isHighGround)
        => PointIdByPositionBySizeByTeamByConnector[connector][team][size].ContainsKey((position, isHighGround));

    public bool TryGetPointId(Vector2Int position, LowHighGroundConnector connector, Team team, 
        PathfindingSize size, out int id, bool isHighGround = false)
    {
        id = -1;

        if (IsSupported(connector, team, size) is false)
            return false;

        var result = PointIdByPositionBySizeByTeamByConnector[connector][team][size]
            .TryGetValue((position, isHighGround), out var idResult);

        id = idResult;
        return result;
    }

    public int GetPointId(Vector2Int position, LowHighGroundConnector connector, Team team, PathfindingSize size, 
        bool isHighGround = false)
        => PointIdByPositionBySizeByTeamByConnector[connector][team][size][(position, isHighGround)];

    public int GetMainPointId(Vector2Int position, bool isHighGround = false, 
        LowHighGroundConnector? connector = null, Team? team = null)
        => GetPointId(position, connector ?? LowHighGroundConnector.Default, team ?? new Team(1), 1, 
            isHighGround);

    public bool TryGetMainPointId(Vector2Int position, out int id, bool isHighGround, 
        LowHighGroundConnector? connector = null, Team? team = null) 
        => TryGetPointId(position, connector ?? LowHighGroundConnector.Default, team ?? new Team(1), 1, 
            out id, isHighGround);

    public Point AddPoint(Vector2Int position, bool isHighGround, bool connectedToLowGround, 
        int highGroundAscensionLevel, int? terrainIndex = null)
    {
        foreach (var connector in SupportedConnectors)
        {
            foreach (var team in SupportedTeams)
            {
                foreach (var size in SupportedSizes)
                {
                    var originalTerrainIndex = isHighGround
                        ? Config.HighGroundIndex
                        : terrainIndex ?? Config.ImpassableIndex;
                    var point = new Point
                    {
                        Id = GetNewPointId(position.X, position.Y, isHighGround),
                        Position = position,
                        IsHighGround = isHighGround,
                        ConnectedToLowGround = connectedToLowGround,
                        HighGroundAscensionLevel = highGroundAscensionLevel,
                        OriginalTerrainIndex = originalTerrainIndex,
                        IsImpassable = false,
                        Configuration = Config
                    };

                    PointByIdBySizeByTeamByConnector[connector][team][size][point.Id] 
                        = point;
                    PointIdByPositionBySizeByTeamByConnector[connector][team][size][(point.Position, point.IsHighGround)] 
                        = point.Id;

                    DijkstraMapBySizeByTeamByConnector[connector][team][size]
                        .AddPoint(point.Id, point.CalculatedTerrainIndex);
                }
            }
        }
            
        return GetMainPoint(position, isHighGround);
    }

    private int GetNewPointId(int x, int y, bool isHighGround)
    {
        var offset = isHighGround 
            ? Config.MapSize.X * Config.MapSize.Y 
            : 0;
        return offset + x * Config.MapSize.Y + y + 1;
    }

    /// <summary>
    /// Removes point for all connectors, all teams and all sizes.
    /// </summary>
    /// <param name="id">Point ID</param>
    public void RemoveAllPoints(int id)
    {
        foreach (var connector in SupportedConnectors)
        {
            foreach (var team in SupportedTeams)
            {
                foreach (var size in SupportedSizes)
                {
                    RemovePoint(id, connector, team, size);
                }
            }
        }
    }

    /// <summary>
    /// Removes point for all connectors and all teams in the specified size graph.
    /// </summary>
    /// <param name="id">Point ID</param>
    /// <param name="size">Size graph</param>
    public void RemovePoint(int id, PathfindingSize size)
    {
        foreach (var connector in SupportedConnectors)
        {
            foreach (var team in SupportedTeams)
            {
                RemovePoint(id, connector, team, size);
            }
        }
    }

    /// <summary>
    /// Removes point for specified team and size graph.
    /// </summary>
    /// <param name="id">Point ID</param>
    /// <param name="connector">Connector graph</param>
    /// <param name="team">Team graph</param>
    /// <param name="size">Size graph</param>
    public void RemovePoint(int id, LowHighGroundConnector connector, Team team, PathfindingSize size)
    {
        var point = PointByIdBySizeByTeamByConnector[connector][team][size][id];

        PointByIdBySizeByTeamByConnector[connector][team][size].Remove(point.Id);
        PointIdByPositionBySizeByTeamByConnector[connector][team][size].Remove((point.Position, point.IsHighGround));

        DijkstraMapBySizeByTeamByConnector[connector][team][size].RemovePoint(point.Id);
    }

    #endregion

    #region Path

    public void Recalculate(Vector2Int from, float range, bool isOnHighGround, 
        LowHighGroundConnector connector, Team team, PathfindingSize size)
    {
        var point = GetPoint(from, connector, team, size, isOnHighGround);
        Recalculate(point.Id, range, connector, team, size);
    }

    public void Recalculate(int pointId, float range, 
        LowHighGroundConnector connector, Team team, PathfindingSize size)
    {
        DijkstraMapBySizeByTeamByConnector[connector][team][size].Recalculate(pointId,
            maximumCost: range,
            terrainWeights: Config.TerrainWeights,
            inputIsDestination: false);
    }

    public IEnumerable<Point> GetAllPointsWithCostBetween(float min, float max, 
        LowHighGroundConnector connector, Team team, PathfindingSize size)
    {
        var pointIds = DijkstraMapBySizeByTeamByConnector[connector][team][size]
            .GetAllPointsWithCostBetween(min, max);
        var points = pointIds.Select(id => GetPoint(id.Value, connector, team, size));
        return points;
    }

    /// <summary>
    /// The steps from the point and what each costs, the same costs <see cref="Recalculate(int, float,
    /// LowHighGroundConnector, Team, PathfindingSize)"/> adds up (infinite where it can't be taken).
    /// </summary>
    public IEnumerable<(Point To, float Cost)> GetSteps(Point from, LowHighGroundConnector connector, Team team,
        PathfindingSize size)
        => DijkstraMapBySizeByTeamByConnector[connector][team][size]
            .GetStepsFrom(from.Id, Config.TerrainWeights)
            .Select(step => (GetPoint(step.To.Value, connector, team, size), step.Cost.Value));

    public bool TryGetPoint(int id, LowHighGroundConnector connector, Team team, PathfindingSize size,
        out Point point)
        => PointByIdBySizeByTeamByConnector[connector][team][size].TryGetValue(id, out point!);

    public IEnumerable<Point> GetShortestPathFromPoint(int pointId,
        LowHighGroundConnector connector, Team team, PathfindingSize size)
    {
        var pointIds = DijkstraMapBySizeByTeamByConnector[connector][team][size]
            .GetShortestPathFromPoint(pointId);
        var points = pointIds.Select(id => GetPoint(id.Value, connector, team, size));
        return points;
    }

    #endregion

    #region Connections

    public bool HasConnection(Point pointA, Point pointB, 
        LowHighGroundConnector connector, Team team, PathfindingSize size)
        => DijkstraMapBySizeByTeamByConnector[connector][team][size]
            .HasConnection(pointA.Id, pointB.Id);

    public bool HasInfiniteConnectionWeight(Point pointA, Point pointB,
        LowHighGroundConnector connector, Team team, PathfindingSize size)
        => HasConnection(pointA, pointB, connector, team, size)
           && float.IsPositiveInfinity(DijkstraMapBySizeByTeamByConnector[connector][team][size]
               .GetConnectionWeight(pointA.Id, pointB.Id));

    /// <summary>
    /// True if the connection from <paramref name="from"/> to <paramref name="to"/> exists with a finite weight in
    /// that direction.
    /// </summary>
    public bool IsTraversable(Point from, Point to, LowHighGroundConnector connector, Team team, PathfindingSize size)
        => HasConnection(from, to, connector, team, size) 
           && HasInfiniteConnectionWeight(from, to, connector, team, size) is false;

    /// <summary>
    /// The one-directional weight of the connection from <paramref name="from"/> to <paramref name="to"/>: infinite
    /// without one.
    /// </summary>
    public float GetConnectionWeight(Point from, Point to, LowHighGroundConnector connector, Team team, 
        PathfindingSize size)
        => HasConnection(from, to, connector, team, size)
            ? DijkstraMapBySizeByTeamByConnector[connector][team][size].GetConnectionWeight(from.Id, to.Id)
            : float.PositiveInfinity;

    public bool HasMainConnection(Point pointA, Point pointB, 
        LowHighGroundConnector? connector = null, Team? team = null)
        => HasConnection(pointA, pointB, connector ?? LowHighGroundConnector.Default, team ?? new Team(1), 1);
        
    /// <summary>
    /// Connects points for all <see cref="SupportedSizes"/>, <see cref="SupportedTeams"/> and
    /// <see cref="SupportedConnectors"/>.
    /// </summary>
    public void ConnectPoints(Point pointA, Point pointB)
    {
        foreach (var connector in SupportedConnectors)
        {
            foreach (var team in SupportedTeams)
            {
                foreach (var size in SupportedSizes)
                {
                    ConnectPoints(pointA, pointB, true, connector, team, size);
                }
            }
        }
    }

    /// <summary>
    /// Connects points for specified <see cref="PathfindingSize"/> and <see cref="Team"/>.
    /// </summary>
    public void ConnectPoints(Point pointA, Point pointB, bool connectionAllowed,
        LowHighGroundConnector connector, Team team, PathfindingSize size)
    {
        var baseCostAToB = GetOneDirectionalCostBetweenPoints(pointA, pointB, connectionAllowed, connector);
        var baseCostBToA = GetOneDirectionalCostBetweenPoints(pointB, pointA, connectionAllowed, connector);
        var multiplier = pointA.Position.IsDiagonalTo(pointB.Position) ? Config.DiagonalCost : 1f;
        
        DijkstraMapBySizeByTeamByConnector[connector][team][size].ConnectPoints(
            pointA.Id,
            pointB.Id,
            baseCostAToB == int.MaxValue 
                ? float.PositiveInfinity 
                : baseCostAToB * multiplier,
            false);
        
        DijkstraMapBySizeByTeamByConnector[connector][team][size].ConnectPoints(
            pointB.Id,
            pointA.Id,
            baseCostBToA == int.MaxValue 
                ? float.PositiveInfinity 
                : baseCostBToA * multiplier,
            false);
    }

    private int GetOneDirectionalCostBetweenPoints(Point pointA, Point pointB, bool connectionAllowed,
        LowHighGroundConnector connector)
    {
        const int baseCost = 1;
        
        if (pointA is { IsHighGround: true, ConnectedToLowGround: false }
            && pointB is { IsLowGround: true })
        {
            if (connector.DownCost == int.MaxValue)
                return int.MaxValue;
            
            return baseCost + connector.DownCost;
        }

        if (pointA is { IsLowGround: true }
            && pointB is { IsHighGround: true, ConnectedToLowGround: false })
        {
            if (connector.UpCost == int.MaxValue)
                return int.MaxValue;
            
            return baseCost + connector.UpCost;
        }

        if (connectionAllowed is false)
            return int.MaxValue;

        return baseCost;
    }

    #endregion
}