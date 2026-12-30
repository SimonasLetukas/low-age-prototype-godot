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
    public List<Team> SupportedTeams { get; private init; } = [];
    public List<PathfindingSize> SupportedSizes { get; private init; } = [];
    public List<LowHighGroundConnector> SupportedConnectors { get; private init; } = [];

    private Configuration Config { get; set; } = new();

    /// <summary>One for each supported connector, team and size, in that order (see <see cref="LayerOf"/>).</summary>
    public Layer[] Layers { get; private set; } = [];

    private Layer MainLayer => LayerOf(LowHighGroundConnector.Default, 1, 1);

    /// <summary>Only for a supported combination (<see cref="IsSupported"/>).</summary>
    public Layer LayerOf(LowHighGroundConnector connector, Team team, PathfindingSize size)
        => Layers[(SupportedConnectors.IndexOf(connector) * SupportedTeams.Count + team.Value - 1) * SupportedSizes.Count
                  + size.Value - 1];

    /// <summary>
    /// A copy that changes on its own from now on; it shares what neither has changed since, so it costs next to nothing.
    /// </summary>
    public Graph Copy() => new()
    {
        Config = Config, SupportedTeams = [..SupportedTeams], SupportedSizes = [..SupportedSizes],
        SupportedConnectors = [..SupportedConnectors], Layers = Layers.Select(layer => layer.Copy(Config)).ToArray()
    };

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
    }

    /// <summary>
    /// Creates a square grid of points for all teams and entity sizes, and returns all points and their IDs (which
    /// are same across all graphs for all teams and entity sizes). Uses <see cref="Configuration.BaseTerrain"/>
    /// to set all the points terrain to initially.
    /// </summary>
    public Dictionary<Vector2Int, int> InitializeSquareGrid()
    {
        var grid = new Dijkstra();
        var points = grid.AddSquareGrid(
            Config.MapSize.X,
            Config.MapSize.Y,
            initialOffset: new Vector2Int(),
            defaultTerrain: Config.BaseTerrain,
            orthogonalCost: 1.0f,
            diagonalCost: Config.DiagonalCost);

        var states = new PointStates(Layer.Capacity(Config));
        foreach (var (position, id) in points)
        {
            if (id.Value != Layer.IdOf(Config, position, false))
                throw new InvalidOperationException($"The grid's point at {position} has another id than expected.");
            states.Own(id.Value) = new PointState { Exists = true, OriginalTerrainIndex = Config.BaseTerrain };
        }

        Layers = (from connector in SupportedConnectors
            from team in SupportedTeams
            from size in SupportedSizes
            select new Layer(Config, connector, team, size, grid.DuplicateGraph(), states.Copy())).ToArray();
        foreach (var layer in Layers.Where(layer => layer.Size.Equals(PathfindingSize.Default) is false))
            layer.Map.ForgetGrid();

        return points.ToDictionary(pair => pair.Key, pair => pair.Value.Value);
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

        foreach (var layer in Layers)
        {
            var size = layer.Size.Value;
            var from = coordinates - Vector2Int.One * size + Vector2Int.One;
            var to = coordinates + Vector2Int.One;
            foreach (var position in IterateVector2Int.Positions(
                         from.ClampBetween(lowerBounds, upperBounds),
                         to.ClampBetween(lowerBounds, upperBounds)))
            {
                var id = layer.IdOf(position, false);
                if (layer.Contains(id) is false)
                    continue;

                var isOnBoundary = position.X == Config.MapSize.X - size + 1
                                   || position.Y == Config.MapSize.Y - size + 1;
                layer.SetTerrain(id, isOnBoundary ? Config.ImpassableIndex : terrainIndex.Value, resetImpassable);
            }
        }
    }

    public void SetPointImpassable(bool to, int pointId, LowHighGroundConnector connector, Team team, 
        PathfindingSize size)
        => LayerOf(connector, team, size).SetImpassable(pointId, to);


    public void UpdateDiagonalConnection(Vector2Int position)
    {
        var diagonalPosition = position + Vector2Int.One;
        if (diagonalPosition.IsInBoundsOf(Config.MapSize) is false)
            return;

        var rightPosition = position + Vector2Int.Right;
        var bottomPosition = position + Vector2Int.Down;

        if (MainLayer.IsLowGroundAt(position) && MainLayer.IsLowGroundAt(rightPosition)
            && MainLayer.IsLowGroundAt(bottomPosition) && MainLayer.IsLowGroundAt(diagonalPosition))
        {
            foreach (var layer in Layers)
                layer.UpdateDiagonalConnectionsOnLowGround(layer.IdOf(position, false), layer.IdOf(diagonalPosition, false),
                    layer.IdOf(rightPosition, false), layer.IdOf(bottomPosition, false));
            return;
        }

        foreach (var layer in Layers)
            ApplyDiagonalConnectionsForPoints(
                layer.PointOf(layer.HighestIdAt(position)),
                layer.PointOf(layer.HighestIdAt(diagonalPosition)),
                layer.PointOf(layer.HighestIdAt(rightPosition)),
                layer.PointOf(layer.HighestIdAt(bottomPosition)),
                layer.Connector,
                layer.Team,
                layer.Size);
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
        => Enumerable.Range(1, Config.MapSize.X * Config.MapSize.Y).Where(MainLayer.Contains).Select(MainLayer.PointOf);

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

            positionsByTerrain[MainLayer.StateOf(lowGroundPointId).OriginalTerrainIndex].Add(position);

            if (isWithinBounds is false)
                continue;
                
            foreach (var adjacentPosition in position.AdjacentPositions())
            {
                // Two positions within the bounds meet twice: they are connected (both ways) from the first
                if (adjacentPosition.IsInBoundsOf(lowerBounds, upperBounds)
                    && (adjacentPosition.X, adjacentPosition.Y).CompareTo((position.X, position.Y)) < 0)
                    continue;

                if (TryGetMainPointId(adjacentPosition, out var adjacentPointId, false) is false)
                    continue;

                var weight = position.IsDiagonalTo(adjacentPosition) ? Config.DiagonalCost : 1f;
                foreach (var layer in Layers)
                    layer.Map.ConnectPoints(lowGroundPointId, adjacentPointId, weight);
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
        => LayerOf(connector, team, size).PointOf(id);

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
        var layer = LayerOf(connector, team, size);
        return layer.PointOf(layer.HighestIdAt(position));
    }

    public bool ContainsMainPoint(Vector2Int position, bool isHighGround, LowHighGroundConnector? connector = null,
        Team? team = null)
        => ContainsPoint(position, connector ?? LowHighGroundConnector.Default, team ?? new Team(1), 1, 
            isHighGround);

    public bool ContainsPoint(Vector2Int position, LowHighGroundConnector connector, Team team, 
        PathfindingSize size, bool isHighGround)
        => LayerOf(connector, team, size).Contains(position, isHighGround);

    public bool TryGetPointId(Vector2Int position, LowHighGroundConnector connector, Team team, 
        PathfindingSize size, out int id, bool isHighGround = false)
    {
        id = -1;

        if (IsSupported(connector, team, size) is false)
            return false;

        var layer = LayerOf(connector, team, size);
        id = layer.IdOf(position, isHighGround);
        return layer.Contains(id);
    }

    public int GetPointId(Vector2Int position, LowHighGroundConnector connector, Team team, PathfindingSize size, 
        bool isHighGround = false)
        => TryGetPointId(position, connector, team, size, out var id, isHighGround)
            ? id
            : throw new KeyNotFoundException($"There is no {(isHighGround ? "high" : "low")} point at {position}.");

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
        var id = Layer.IdOf(Config, position, isHighGround);
        var originalTerrainIndex = isHighGround
            ? Config.HighGroundIndex
            : terrainIndex ?? Config.ImpassableIndex;
        foreach (var layer in Layers)
            layer.Add(id, connectedToLowGround, highGroundAscensionLevel, originalTerrainIndex);

        return GetMainPoint(position, isHighGround);
    }

    /// <summary>
    /// Removes point for all connectors, all teams and all sizes.
    /// </summary>
    /// <param name="id">Point ID</param>
    public void RemoveAllPoints(int id)
    {
        foreach (var layer in Layers)
            layer.Remove(id);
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
        LayerOf(connector, team, size).Map.Recalculate(pointId,
            maximumCost: range,
            terrainWeights: Config.TerrainWeights,
            inputIsDestination: false);
    }

    public IEnumerable<Point> GetAllPointsWithCostBetween(float min, float max, 
        LowHighGroundConnector connector, Team team, PathfindingSize size)
    {
        var pointIds = LayerOf(connector, team, size).Map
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
        => LayerOf(connector, team, size).Map
            .StepsFrom(from.Id, Config.TerrainWeights)
            .Select(step => (GetPoint(step.To, connector, team, size), step.Cost));

    public bool TryGetPoint(int id, LowHighGroundConnector connector, Team team, PathfindingSize size,
        out Point point)
    {
        var layer = LayerOf(connector, team, size);
        var contains = layer.Contains(id);
        point = contains ? layer.PointOf(id) : null!;
        return contains;
    }

    public IEnumerable<Point> GetShortestPathFromPoint(int pointId,
        LowHighGroundConnector connector, Team team, PathfindingSize size)
    {
        var pointIds = LayerOf(connector, team, size).Map
            .GetShortestPathFromPoint(pointId);
        var points = pointIds.Select(id => GetPoint(id.Value, connector, team, size));
        return points;
    }

    #endregion

    #region Connections

    public bool HasConnection(Point pointA, Point pointB, 
        LowHighGroundConnector connector, Team team, PathfindingSize size)
        => LayerOf(connector, team, size).Map
            .HasConnection(pointA.Id, pointB.Id);

    public bool HasInfiniteConnectionWeight(Point pointA, Point pointB,
        LowHighGroundConnector connector, Team team, PathfindingSize size)
        => HasConnection(pointA, pointB, connector, team, size)
           && float.IsPositiveInfinity(LayerOf(connector, team, size).Map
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
            ? LayerOf(connector, team, size).Map.GetConnectionWeight(from.Id, to.Id)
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
        foreach (var layer in Layers)
            ConnectPoints(pointA, pointB, true, layer.Connector, layer.Team, layer.Size);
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
        
        LayerOf(connector, team, size).Map.ConnectPoints(
            pointA.Id,
            pointB.Id,
            baseCostAToB == int.MaxValue 
                ? float.PositiveInfinity 
                : baseCostAToB * multiplier,
            false);
        
        LayerOf(connector, team, size).Map.ConnectPoints(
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