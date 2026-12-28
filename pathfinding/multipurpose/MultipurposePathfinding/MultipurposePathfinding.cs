using System.Diagnostics;
using DijkstraMap;
using LowAgeCommon;
using LowAgeCommon.Extensions;
using NetTopologySuite.Geometries;
using NetTopologySuite.Index.Quadtree;
using Newtonsoft.Json;

namespace MultipurposePathfinding
{
    #region Interface
    
    /// <summary>
    /// Multipurpose pathfinding features:
    /// <list type="bullet">
    /// <item>
    /// Easy setup of a square grid filled with graph nodes and their connections;
    /// </item>
    /// <item>
    /// Algorithms to calculate available points and paths;
    /// </item>
    /// <item>
    /// Adding occupation: places where pathing is temporarily blocked;
    /// </item>
    /// <item>
    /// Support of different pathfinding graphs depending on the teams (useful when allies should be able to path
    /// through each other, while pathing through enemies is blocked);
    /// </item>
    /// <item>
    /// Support of pathfinding for MxM sized entities;
    /// </item>
    /// <item>
    /// Support for setting up a second layer of pathfinding on a high-ground and navigating between the different
    /// ground levels;
    /// </item>
    /// <item>
    /// Automatically keeping track of the interactions between occupation, high-grounds, sizes, teams.
    /// </item>
    /// </list>
    /// </summary>
    public interface IPathfinding
    {
        /// <summary>
        /// Invoked when the pathfinding has finished initializing.
        /// </summary>
        event Action FinishedInitializing;

        /// <summary>
        /// Invoked when there's a new point added to the pathfinding graph. 
        /// </summary>
        event Action<Point> PointAdded;

        /// <summary>
        /// Invoked when there's an existing point removed from the pathfinding graph. 
        /// </summary>
        event Action<Point> PointRemoved;

        /// <summary>
        /// Initializes the pathfinding graph and prepares it for iterations. <see cref="IterateInitialization"/>
        /// should be called afterward, until the pathfinding graph has <see cref="FinishedInitializing"/>.
        /// </summary>
        /// <param name="initialPositionsAndTerrainIndexes">Positions and their terrain indexes to initialize.</param>
        /// <param name="configuration">Configuration of the pathfinding graph. If null, default values will be
        /// used.</param>
        void Initialize(IEnumerable<(Vector2Int, Terrain)> initialPositionsAndTerrainIndexes,
            Configuration? configuration = null);

        /// <summary>
        /// Runs the next iterations for initializing the pathfinding graph. Invokes the event
        /// <see cref="FinishedInitializing"/> when done.
        /// </summary>
        /// <param name="deltaTime">Time in seconds that the next initialization iteration should run for.</param>
        void IterateInitialization(double deltaTime);

        /// <summary>
        /// Retrieves <see cref="Point"/> by ID.
        /// </summary>
        /// <param name="pointId">Point ID.</param>
        /// <param name="connector">Costs for non-ascendable (direct) navigation of up to high-ground and down
        /// to low-ground.</param>
        /// <param name="team">Which team is pathfinding.</param>
        /// <param name="pathfindingSize">What is the MxM size of the pathfinding entity.</param>
        /// <returns><see cref="Point"/></returns>
        Point GetPointById(int pointId, LowHighGroundConnector connector, Team team, PathfindingSize pathfindingSize);

        /// <summary>
        /// Recalculates the graph and returns all available points within range. 
        /// </summary>
        /// <param name="from">Position from which all available points are calculated.</param>
        /// <param name="range">Maximum cost of movement allowed to be searched.</param>
        /// <param name="lookingFromHighGround">Should be true if the '<see cref="from"/>' position is on the
        /// high-ground.</param>
        /// <param name="connector">Costs for non-ascendable (direct) navigation of up to high-ground and down
        /// to low-ground.</param>
        /// <param name="team">Which team is pathfinding.</param>
        /// <param name="pathfindingSize">What is the MxM size of the pathfinding entity.</param>
        /// <param name="temporary">If true, the calculation will not be cached. False by default.</param>
        /// <param name="follower">What the entity drags along, if anything: then only the points where some path
        /// within range leaves the follower where it can end (see <see cref="Follower.OccupiesSpace"/>) and lets the
        /// entity end there (see <see cref="Follower"/>).</param>
        /// <param name="passage">What the entity passes beyond what lets its team through (see
        /// <see cref="Passage"/>): it is searched on its team's graphs with steps of its own, the points they have
        /// impassable decided again for it. Points it can only pass are available, as its allies' are.</param>
        /// <param name="body">The other members of the body the entity stands in, if any (see <see cref="Body"/>):
        /// then the body's footprint is searched, at its size and costs, with the steps every member can take; the
        /// points are the entity's own where the body's footprint is available. A follower then follows the member it
        /// names as its source.</param>
        /// <returns>All points available for pathfinding.</returns>
        IEnumerable<Point> GetAvailablePoints(Vector2Int from, float range, bool lookingFromHighGround,
            LowHighGroundConnector connector, Team team, PathfindingSize pathfindingSize, bool temporary = false,
            Follower? follower = null, Passage passage = default, Body? body = null);

        /// <summary>
        /// Clears the cached calculation that was done during <see cref="GetAvailablePoints"/>.
        /// </summary>
        void ClearCache();

        /// <summary>
        /// Returns the shortest path from the point used to <see cref="GetAvailablePoints"/> to the given point.
        /// </summary>
        /// <param name="to">Destination point.</param>
        /// <param name="connector">Costs for non-ascendable (direct) navigation of up to high-ground and down
        /// to low-ground.</param>
        /// <param name="team">Which team is pathfinding.</param>
        /// <param name="pathfindingSize">What is the MxM size of the pathfinding entity.</param>
        /// <param name="follower">What the entity drags along, as given to <see cref="GetAvailablePoints"/>: then the
        /// cheapest path that leaves the follower where it can end and lets the entity end there (not necessarily
        /// the shortest path to the point), or none.</param>
        /// <param name="passage">What the entity passes, as given to <see cref="GetAvailablePoints"/>.</param>
        /// <param name="body">The other members of its body, as given to <see cref="GetAvailablePoints"/>: then the
        /// entity's own points along the body's path.</param>
        /// <returns>Points along the shortest path.</returns>
        IEnumerable<Point> FindPath(Point to, LowHighGroundConnector connector, Team team,
            PathfindingSize pathfindingSize, Follower? follower = null, Passage passage = default, Body? body = null);

        /// <summary>
        /// Returns where the follower is while the entity it follows is at each point of the path (e.g. one
        /// <see cref="FindPath"/> returned), by the follow (see <see cref="Follower"/>): the first is where it stands,
        /// then one point for each step (the same point where it stays). Empty if a point is missing from the
        /// follower's graph.
        /// </summary>
        /// <param name="path">The points the entity it follows moves along, from where it stands.</param>
        /// <param name="sourceSize">What is the MxM size of the entity it follows.</param>
        /// <param name="follower">The follower, where it stands before the move.</param>
        /// <param name="connector">The connector of the follower's points.</param>
        /// <param name="body">The other members of the body the entity moving along the path stands in, if any: the
        /// follower follows the member it names as its source (see <see cref="GetBodyMemberPoints"/>).</param>
        IList<Point> GetFollowerPoints(IList<Point> path, PathfindingSize sourceSize, Follower follower,
            LowHighGroundConnector connector, Body? body = null);

        /// <summary>
        /// Returns where a member of a body stands while the member the body is given with is at each point of the
        /// path (e.g. one <see cref="FindPath"/> returned for it): at its offset, as a point of its own graph, on the
        /// level of that point where the two share their corner, otherwise on the highest level there (as an entity's
        /// footprint is, see <see cref="CanStandOn(Point, LowHighGroundConnector, Team, PathfindingSize, Guid?)"/>).
        /// Empty if a point is missing from its graph.
        /// </summary>
        IList<Point> GetBodyMemberPoints(IList<Point> path, BodyMember member);
        /// <summary>
        /// Returns where a push takes an entity of the team and size: one step at a time towards the direction (to the
        /// neighbouring position, diagonally too), stopping before the first step it can't take. A step is taken when
        /// it connects the points for the connector (on the entity's level, along an ascendable, up or down high ground
        /// only where the connector climbs, the corner rule for diagonals; where both levels are at the position, its
        /// own level first), the entity can stand on the point it enters (see <see cref="CanStandOn(Point,
        /// LowHighGroundConnector, Team, PathfindingSize, Guid?)"/>), its follower, following, can end where the
        /// follow puts it (see <see cref="Follower.OccupiesSpace"/>, <see cref="Follower"/>), and, tethered to a
        /// source, it stays within its leash of the source.
        /// </summary>
        /// <param name="from">The point the entity stands on.</param>
        /// <param name="direction">Where it is pushed: each axis by its sign (none when both are 0).</param>
        /// <param name="length">How many steps it is pushed.</param>
        /// <param name="connector">Costs for non-ascendable (direct) navigation of up to high-ground and down
        /// to low-ground: where it doesn't climb, high ground stops the push.</param>
        /// <param name="team">Which team the entity is in.</param>
        /// <param name="pathfindingSize">What is the MxM size of the entity.</param>
        /// <param name="entityId">The entity itself, if it is on the map: it doesn't block itself.</param>
        /// <param name="follower">What the entity drags along, if anything.</param>
        /// <param name="leash">The source the entity is tethered to, if any.</param>
        /// <param name="moved">Entities standing elsewhere than the pathfinding has them (see
        /// <see cref="MovedEntity"/>).</param>
        /// <param name="body">The other members of the body the entity stands in, if any: the body is pushed as one
        /// (each step one of the body's, see <see cref="Body"/>, without passages, every member standing where it
        /// comes); the points are the entity's own, and the follower follows the member it names as its source.
        /// </param>
        PushPath GetPushPath(Point from, Vector2Int direction, int length, LowHighGroundConnector connector, Team team,
            PathfindingSize pathfindingSize, Guid? entityId = null, Follower? follower = null, Leash? leash = null,
            IReadOnlyCollection<MovedEntity>? moved = null, Body? body = null);

        /// <summary>
        /// Returns true if an entity of the team and size can stand on the point (e.g. one of
        /// <see cref="GetAvailablePoints"/>, which also has the points it can only pass through, e.g. where its
        /// allies stand): every entity on its footprint lets it stand there (<see cref="PathfindingEntity"/>). The
        /// footprint is the point and the highest point at each of its other positions, so a larger entity can stand
        /// partly on an ascendable high ground.
        /// </summary>
        /// <param name="point">The point the entity would stand on.</param>
        /// <param name="connector">Costs for non-ascendable (direct) navigation of up to high-ground and down
        /// to low-ground.</param>
        /// <param name="team">Which team the entity is in.</param>
        /// <param name="pathfindingSize">What is the MxM size of the entity.</param>
        /// <param name="standingEntityId">The entity itself, if it is already on the map: it doesn't block itself.
        /// </param>
        bool CanStandOn(Point point, LowHighGroundConnector connector, Team team, PathfindingSize pathfindingSize, 
            Guid? standingEntityId = null);

        /// <summary>
        /// <see cref="CanStandOn(Point, LowHighGroundConnector, Team, PathfindingSize, Guid?)"/>, where none of the
        /// given entities keeps it from standing (e.g. the entity itself and its <see cref="Follower"/>, which moves
        /// away from where it stands when it is dragged).
        /// </summary>
        bool CanStandOn(Point point, LowHighGroundConnector connector, Team team, PathfindingSize pathfindingSize,
            IReadOnlyCollection<Guid> ignoredEntityIds);

        /// <summary>
        /// Whether a body could stand with the entity on the point: every member can stand where it would be (see
        /// <see cref="CanStandOn(Point, LowHighGroundConnector, Team, PathfindingSize, Guid?)"/>, by its team and
        /// size), none of the members keeping the others from standing.
        /// </summary>
        /// <param name="body">The body's other members (see <see cref="Body"/>).</param>
        /// <param name="alsoIgnoredEntityIds">Entities that don't keep the members from standing either (e.g. the
        /// follower of a member, which moves off its tile when the body moves).</param>
        bool CanStandOn(Point point, LowHighGroundConnector connector, Team team, PathfindingSize pathfindingSize,
            Body body, IReadOnlyCollection<Guid>? alsoIgnoredEntityIds = null);

        /// <summary>
        /// Returns the points an entity of the team and size standing on the point reaches within the distance (e.g.
        /// with a melee attack): from each point of its footprint (see <see cref="CanStandOn"/>) along the
        /// traversable connections from one point to its neighbour (diagonals included), one step per neighbour,
        /// going on only through points its team can pass. A reached point may be one it can't pass (e.g. where an
        /// enemy stands). So it reaches the levels its footprint is connected to, e.g. both the low ground and the
        /// high ground from an ascendable step, or the low ground below the high ground it can climb down from, but
        /// not past a structure or an enemy. Its footprint is not included.
        /// </summary>
        /// <param name="point">The point the entity stands on.</param>
        /// <param name="connector">Costs for non-ascendable (direct) navigation of up to high-ground and down
        /// to low-ground: a direction it can't climb is out of reach.</param>
        /// <param name="team">Which team the entity is in (e.g. a closed ascendable connects only its allies).</param>
        /// <param name="pathfindingSize">What is the MxM size of the entity.</param>
        /// <param name="distance">How many steps it reaches.</param>
        /// <param name="passage">What the entity passes (see <see cref="Passage"/>): it goes on through the points
        /// it can pass.</param>
        IEnumerable<Point> GetPointsInReach(Point point, LowHighGroundConnector connector, Team team, 
            PathfindingSize pathfindingSize, int distance, Passage passage = default);

        /// <summary>
        /// Returns the weight of the step from one point to its neighbour, in that direction: the step's length
        /// (1, or <see cref="Configuration.DiagonalCost"/> diagonally), times one plus the connector's extra cost when
        /// the step climbs straight up or down; infinite where there's no step or the connector doesn't allow it. The
        /// movement a step costs is its weight times the terrain's.
        /// </summary>
        /// <param name="from">The point the step leaves.</param>
        /// <param name="to">The point the step enters.</param>
        /// <param name="connector">Costs for non-ascendable (direct) navigation of up to high-ground and down
        /// to low-ground.</param>
        /// <param name="team">Which team is pathfinding.</param>
        /// <param name="pathfindingSize">What is the MxM size of the pathfinding entity.</param>
        /// <param name="passage">What the entity passes (see <see cref="Passage"/>): a diagonal step's corner rule
        /// reads what it can pass.</param>
        float GetStepWeight(Point from, Point to, LowHighGroundConnector connector, Team team, 
            PathfindingSize pathfindingSize, Passage passage = default);

        /// <summary>
        /// Returns true if two points have a connection between them that can be traversed both ways (a connection
        /// the connector doesn't allow, e.g. climbing down for <see cref="LowHighGroundConnector.Default"/>, has an
        /// infinite weight).
        /// </summary>
        /// <param name="pointA">Point A.</param>
        /// <param name="pointB">Point B.</param>
        /// <param name="connector">Costs for non-ascendable (direct) navigation of up to high-ground and down
        /// to low-ground.</param>
        /// <param name="team">Which team is pathfinding.</param>
        /// <param name="pathfindingSize">What is the MxM size of the pathfinding entity.</param>
        /// <returns>True if the two points have a connection.</returns>
        bool IsConnectionTraversable(Point pointA, Point pointB, LowHighGroundConnector connector, Team team, 
            PathfindingSize pathfindingSize);

        /// <summary>
        /// Gets all terrain (low ground) points from the main (1x1) graph. Can be used to get actual terrain of a
        /// point. Terrain is the same for all teams.
        /// </summary>
        IEnumerable<Point> GetTerrainPoints();

        /// <summary>
        /// Adds or updates an existing entity which helps to keep track of all the different pathfinding elements
        /// like occupation and high-ground. Should be used to also add or update occupation (data within
        /// <see cref="PathfindingEntity"/> is used to determine occupation). <see cref="UpdateAround"/> should be
        /// called to update the pathfinding graph.
        /// </summary>
        void AddOrUpdateEntity(PathfindingEntity entity);

        /// <summary>
        /// Removes entity from the pathfinding. <see cref="UpdateAround"/> cannot be called after the entity is
        /// removed. This method automatically calls all the necessary methods to clean up the entity occupation
        /// and high ground points, then updates the pathfinding graph.
        /// </summary>
        void RemoveEntity(Guid entityId);

        /// <summary>
        /// Adds a path of ascendable high-ground to the pathfinding calculations for the given entity.
        /// <see cref="UpdateAround"/> should be called to update the pathfinding graph.
        /// </summary>
        /// <param name="entityId">Reference to the entity for which the ascendable high ground is added.</param>
        /// <param name="path">A list of ascendable steps (from lowest to highest): each step is a collection of
        /// positions and their corresponding sprite offset.</param>
        void AddAscendableHighGround(Guid entityId, IList<IEnumerable<Vector2Int>> path);

        /// <summary>
        /// Removes the path of ascendable high-ground from the pathfinding calculations for the given entity.
        /// <see cref="UpdateAround"/> should be called to update the pathfinding graph.
        /// </summary>
        void RemoveAscendableHighGround(Guid entityId);

        /// <summary>
        /// Adds the positions of high-ground to the pathfinding calculations for the given entity.
        /// <see cref="UpdateAround"/> should be called to update the pathfinding graph.
        /// </summary>
        void AddHighGround(Guid entityId, IEnumerable<Vector2Int> positions);

        /// <summary>
        /// Removes the positions of high-ground from the pathfinding calculations for the given entity.
        /// <see cref="UpdateAround"/> should be called to update the pathfinding graph.
        /// </summary>
        void RemoveHighGround(Guid entityId);

        /// <summary>
        /// Updates the pathfinding graph around the given <see cref="entityId"/>. <see cref="PathfindingEntity"/> must
        /// have been registered using <see cref="AddOrUpdateEntity"/>. Depending on the changes done using
        /// <see cref="AddAscendableHighGround"/>, <see cref="RemoveAscendableHighGround"/>,
        /// <see cref="AddHighGround"/>, <see cref="RemoveHighGround"/> this method also publishes
        /// <see cref="PointAdded"/> and <see cref="PointRemoved"/> events for this given
        /// <see cref="PathfindingEntity"/>.
        /// </summary>
        void UpdateAround(Guid entityId);
    }
    
    #endregion Interface

    public class Pathfinding : IPathfinding
    {
        public event Action FinishedInitializing = delegate { };
        public event Action<Point> PointAdded = delegate { };
        public event Action<Point> PointRemoved = delegate { };

        private Configuration Config { get; set; } = null!;
        private Graph Graph { get; } = new();

        #region Initialization

        private bool _initialized = true;
        private bool _terrainGraphFirstPassInitialized = false;
        private bool _terrainGraphFurtherPassesInitialized = false;
        private bool _diagonalConnectionsInitialized = false;
        private Terrain _terrainWithSmallestMovementCost;
        private List<(Vector2Int, Terrain)> _positionsAndTerrainsForFirstPassInitialization = null!;
        private Dictionary<Terrain, IList<Vector2Int>> _positionsByTerrainForFurtherInitialization = null!;
        private Dictionary<Vector2Int, int> _pointIdsByPositionsForInitialization = null!;
        private readonly Stopwatch _stopwatch = new();

        public void Initialize(IEnumerable<(Vector2Int, Terrain)> initialPositionsAndTerrainIndexes,
            Configuration? configuration = null)
        {
            Config = configuration ?? new Configuration();
            Graph.Initialize(Config);

            var terrainsWithAscendingMovementCost = Config.TerrainWeights
                .OrderBy(x => x.Value)
                .Select(x => new Terrain(x.Key))
                .ToList();
            _terrainWithSmallestMovementCost = terrainsWithAscendingMovementCost.First();
            _positionsByTerrainForFurtherInitialization = new Dictionary<Terrain, IList<Vector2Int>>();
            foreach (var terrain in terrainsWithAscendingMovementCost
                         .Where(terrain => terrain.Equals(_terrainWithSmallestMovementCost) is false))
            {
                _positionsByTerrainForFurtherInitialization[terrain] = new List<Vector2Int>();
            }

            _positionsAndTerrainsForFirstPassInitialization = initialPositionsAndTerrainIndexes.ToList();
            _pointIdsByPositionsForInitialization = Graph.InitializeSquareGrid();

            _initialized = false;
        }

        public void IterateInitialization(double deltaTime)
        {
            if (_initialized)
                return;

            CheckInitialization();

            var deltaMs = (int)(deltaTime * 1000);
            _stopwatch.Reset();
            _stopwatch.Start();

            while (_stopwatch.ElapsedMilliseconds < deltaMs
                   || (CheckInitialization() is false))
            {
                if (_terrainGraphFirstPassInitialized is false)
                {
                    IterateTerrainGraphFirstPassUpdate();
                    continue;
                }

                if (_terrainGraphFurtherPassesInitialized is false)
                {
                    IterateTerrainGraphFurtherPassUpdate();
                    continue;
                }

                if (_diagonalConnectionsInitialized is false)
                    IterateDiagonalConnectionUpdate();
            }

            _stopwatch.Stop();
        }

        private bool CheckInitialization()
        {
            if (_terrainGraphFirstPassInitialized is false
                || _terrainGraphFurtherPassesInitialized is false
                || _diagonalConnectionsInitialized is false)
                return false;

            _initialized = true;
            FinishedInitializing();
            return _initialized;
        }

        private void IterateTerrainGraphFirstPassUpdate()
        {
            if (_positionsAndTerrainsForFirstPassInitialization.IsEmpty())
            {
                if (Config.DebugEnabled)
                    Console.WriteLine($"{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()} " +
                                      $"{nameof(Pathfinding)}.{nameof(IterateTerrainGraphFirstPassUpdate)} " +
                                      $"completed");
                _terrainGraphFirstPassInitialized = true;
                TrimEmptyTerrainsForFurtherInitialization();
                return;
            }

            var entry = _positionsAndTerrainsForFirstPassInitialization[0];
            _positionsAndTerrainsForFirstPassInitialization.RemoveAt(0);
            var (coordinates, terrain) = entry;

            if (terrain.Equals(_terrainWithSmallestMovementCost))
            {
                Graph.SetTerrainForPoint(coordinates, terrain, Vector2Int.Zero, 
                    Config.MapSize + Vector2Int.One);
                var point = Graph.GetMainPoint(coordinates, false);
                PointAdded(point);
                return;
            }

            _positionsByTerrainForFurtherInitialization[terrain].Add(coordinates);
        }

        private void IterateTerrainGraphFurtherPassUpdate()
        {
            if (_positionsByTerrainForFurtherInitialization.IsEmpty())
            {
                if (Config.DebugEnabled)
                    Console.WriteLine($"{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()} " +
                                      $"{nameof(Pathfinding)}.{nameof(IterateTerrainGraphFurtherPassUpdate)} " +
                                      $"completed");
                _terrainGraphFurtherPassesInitialized = true;
                return;
            }

            var terrain = FindRemainingTerrainWithSmallestMovementCost();
            if (terrain is null)
                return;

            var coordinates = _positionsByTerrainForFurtherInitialization[terrain.Value][0];
            _positionsByTerrainForFurtherInitialization[terrain.Value].RemoveAt(0);
            TrimEmptyTerrainsForFurtherInitialization();

            Graph.SetTerrainForPoint(coordinates, terrain.Value, Vector2Int.Zero, 
                Config.MapSize + Vector2Int.One);
            var point = Graph.GetMainPoint(coordinates, false);
            PointAdded(point);
        }

        private void IterateDiagonalConnectionUpdate()
        {
            if (_pointIdsByPositionsForInitialization.IsEmpty())
            {
                if (Config.DebugEnabled)
                    Console.WriteLine($"{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()} " +
                                      $"{nameof(Pathfinding)}.{nameof(IterateDiagonalConnectionUpdate)} " +
                                      $"completed");
                _diagonalConnectionsInitialized = true;
                return;
            }

            var position = _pointIdsByPositionsForInitialization.First().Key;
            _pointIdsByPositionsForInitialization.Remove(position);

            Graph.UpdateDiagonalConnection(position);
        }

        private Terrain? FindRemainingTerrainWithSmallestMovementCost() =>
            Config.TerrainsInAscendingWeights.FirstOrDefault(nextTerrain =>
                _positionsByTerrainForFurtherInitialization.ContainsKey(nextTerrain));

        private void TrimEmptyTerrainsForFurtherInitialization()
        {
            var keysToRemove = _positionsByTerrainForFurtherInitialization
                .Where(entry => entry.Value.Count == 0)
                .Select(entry => entry.Key).ToList();

            foreach (var key in keysToRemove)
            {
                _positionsByTerrainForFurtherInitialization.Remove(key);
            }
        }

        #endregion Initialization

        #region Cache

        private Vector2Int _previousPosition = Vector2Int.Max;
        private float _previousRange = -1.0f;
        private bool _previousLookingFromHighGround = false;
        private LowHighGroundConnector _previousConnector = LowHighGroundConnector.Default;
        private Team _previousTeam = 1;
        private PathfindingSize _previousSize = 1;

        private FollowerSearch? _followerSearch;
        private PointSearch? _passageSearch;

        public void ClearCache()
        {
            SetCache(Vector2Int.Max, -1.0f, false, LowHighGroundConnector.Default, 1, 1);
            _followerSearch = null;
            _passageSearch = null;
        }

        private bool IsCached(Vector2Int position, float range, bool lookingFromHighGround, 
            LowHighGroundConnector connector, Team team, PathfindingSize size)
            => position.Equals(_previousPosition)
               && range.Equals(_previousRange)
               && lookingFromHighGround.Equals(_previousLookingFromHighGround)
               && connector.Equals(_previousConnector)
               && team.Equals(_previousTeam)
               && size.Equals(_previousSize);

        private void SetCache(Vector2Int position, float range, bool lookingFromHighGround, 
            LowHighGroundConnector connector, Team team, PathfindingSize size)
        {
            _previousPosition = position;
            _previousRange = range;
            _previousLookingFromHighGround = lookingFromHighGround;
            _previousConnector = connector;
            _previousTeam = team;
            _previousSize = size;
        }

        #endregion Cache

        #region Getters

        public Point GetPointById(int pointId, LowHighGroundConnector connector, Team team, 
            PathfindingSize pathfindingSize) 
            => Graph.GetPoint(pointId, connector, team, pathfindingSize);

        public IEnumerable<Point> GetAvailablePoints(Vector2Int from, float range, bool lookingFromHighGround,
            LowHighGroundConnector connector, Team team, PathfindingSize pathfindingSize, bool temporary = false, 
            Follower? follower = null, Passage passage = default, Body? body = null)
        {
            ThrowIfAboveMaximum(pathfindingSize, nameof(pathfindingSize));
            if (follower is not null)
                ThrowIfAboveMaximum(follower.Size, nameof(follower));

            if (Graph.IsSupported(connector, team, pathfindingSize) is false)
                return [];

            if (body is { Others.Count: > 0 })
                return GetAvailablePointsInBody(from, range, lookingFromHighGround, connector, team, pathfindingSize,
                    temporary, follower, passage, body);

            if (follower is not null)
                return GetAvailablePointsWithFollower(from, range, lookingFromHighGround, connector, team, 
                    pathfindingSize, temporary, follower, passage);

            if (passage.IsNone is false)
                return GetAvailablePointsWithPassage(from, range, lookingFromHighGround, connector, team, 
                    pathfindingSize, temporary, passage);

            if (IsCached(from, range, lookingFromHighGround, connector, team, pathfindingSize) is false)
            {
                Graph.Recalculate(from, range, lookingFromHighGround, connector, team, pathfindingSize);

                if (temporary is false)
                    SetCache(from, range, lookingFromHighGround, connector, team, pathfindingSize);
            }

            var availablePositions = Graph.GetAllPointsWithCostBetween(
                0, range, connector, team, pathfindingSize);

            if (temporary && connector.Equals(_previousConnector) 
                          && team.Equals(_previousTeam)
                          && pathfindingSize.Equals(_previousSize)
                          && Graph.TryGetPointId(_previousPosition, connector, team, pathfindingSize, 
                              out var previousPointId, _previousLookingFromHighGround))
            {
                Graph.Recalculate(previousPointId, _previousRange, _previousConnector, _previousTeam, _previousSize);
            }

            return availablePositions;
        }

        private void ThrowIfAboveMaximum(PathfindingSize size, string argument)
        {
            if (size > Config.MaxSizeForPathfinding)
                throw new ArgumentException($"{nameof(Pathfinding)}." +
                                            $"{nameof(GetAvailablePoints)}: argument " +
                                            $"{argument} size '{size}' exceeded maximum " +
                                            $"value of '{Config.MaxSizeForPathfinding}'.");
        }

        private IEnumerable<Point> GetAvailablePointsWithPassage(Vector2Int from, float range, 
            bool lookingFromHighGround, LowHighGroundConnector connector, Team team, PathfindingSize pathfindingSize, 
            bool temporary, Passage passage)
        {
            if (Graph.TryGetPointId(from, connector, team, pathfindingSize, out var fromId, lookingFromHighGround) 
                is false)
                return [];

            var fromPoint = Graph.GetPoint(fromId, connector, team, pathfindingSize);
            if (_passageSearch is not null 
                && _passageSearch.IsFor(fromPoint, range, connector, team, pathfindingSize, passage))
                return _passageSearch.Available.ToList();

            var search = PointSearch.Run(fromPoint, range, passage, 
                StepsFor(connector, team, pathfindingSize, passage));
            if (temporary is false)
                _passageSearch = search;

            return search.Available.ToList();
        }

        /// <summary>
        /// The steps of a mover with the passage over its team's graph (see <see cref="MoverSteps"/>), the points the
        /// graph has impassable decided again for it (<see cref="IsImpassableFor"/>).
        /// </summary>
        private MoverSteps StepsFor(LowHighGroundConnector connector, Team team, PathfindingSize size, 
            Passage passage)
            => new(Graph, Config, connector, team, size, 
                point => IsImpassableFor(point, connector, team, size, passage));

        private IEnumerable<Point> GetAvailablePointsWithFollower(Vector2Int from, float range, 
            bool lookingFromHighGround, LowHighGroundConnector connector, Team team, PathfindingSize pathfindingSize, 
            bool temporary, Follower follower, Passage passage)
        {
            if (Graph.IsSupported(connector, follower.Team, follower.Size) is false
                || Graph.TryGetPointId(from, connector, team, pathfindingSize, out var fromId, 
                    lookingFromHighGround) is false)
                return [];

            var fromPoint = Graph.GetPoint(fromId, connector, team, pathfindingSize);
            if (_followerSearch is not null
                && _followerSearch.IsFor(fromPoint, range, connector, team, pathfindingSize, follower, passage, null))
                return _followerSearch.Available.ToList();

            Func<Point, IEnumerable<(Point To, float Cost)>> getSteps = passage.IsNone
                ? point => Graph.GetSteps(point, connector, team, pathfindingSize)
                : StepsFor(connector, team, pathfindingSize, passage).GetSteps;
            var search = FollowerSearch.Run(Graph, fromPoint, range, connector, team, pathfindingSize, follower,
                passage, null, Shape.Of(pathfindingSize, team, connector, passage, null),
                (point, _) => point,
                point => FollowerCanEndOn(follower, point, connector),
                getSteps);
            if (temporary is false)
                _followerSearch = search;

            return search.Available.ToList();
        }

        /// <summary>
        /// The available points of an entity standing in a body (see <see cref="Body"/>): its body's footprint
        /// searched from its corner, on the entity's team's graph at the body's size, along the body's steps
        /// (<see cref="BodySteps"/>), dragging the follower, if any; the entity's own points where the footprint is
        /// available.
        /// </summary>
        private IEnumerable<Point> GetAvailablePointsInBody(Vector2Int from, float range, bool lookingFromHighGround,
            LowHighGroundConnector connector, Team team, PathfindingSize pathfindingSize, bool temporary,
            Follower? follower, Passage passage, Body body)
        {
            var shape = Shape.Of(pathfindingSize, team, connector, passage, body);
            if (IsSupported(shape, connector, team) is false
                || (follower is not null && Graph.IsSupported(connector, follower.Team, follower.Size) is false)
                || Graph.TryGetPointId(from, connector, team, pathfindingSize, out var fromId, lookingFromHighGround)
                is false
                || CornerOf(Graph.GetPoint(fromId, connector, team, pathfindingSize), shape, connector, team)
                    is not { } corner)
                return [];

            if (follower is null)
            {
                if (_passageSearch is null
                    || _passageSearch.IsFor(corner, range, connector, team, shape.Size, passage, body) is false)
                {
                    var search = PointSearch.Run(corner, range, passage,
                        BodySteps(shape, connector, team, null, true), body);
                    if (temporary)
                        return OwnPoints(search.Available, shape);
                    _passageSearch = search;
                }

                return OwnPoints(_passageSearch.Available, shape);
            }

            if (_followerSearch is null
                || _followerSearch.IsFor(corner, range, connector, team, shape.Size, follower, passage, body) is false)
            {
                var search = FollowerSearch.Run(Graph, corner, range, connector, team, shape.Size, follower,
                    passage, body, shape, PartPoint,
                    point => FollowerCanEndOn(follower, point, connector, shape.Ids),
                    BodySteps(shape, connector, team, null, true).GetSteps);
                if (temporary)
                    return OwnPoints(search.Available, shape);
                _followerSearch = search;
            }

            return OwnPoints(_followerSearch.Available, shape);
        }

        /// <summary>
        /// The steps of a body (see <see cref="MoverSteps"/>): over the given team's graph at the body's size, every
        /// point decided again (impassable where a member can't pass where it stands, the members and the ignored
        /// entities aside), each step one every member can take where it stands (its own connection, its corner
        /// rule).
        /// </summary>
        /// <param name="alsoIgnored">Entities not considered besides the members (e.g. standing elsewhere, see
        /// <see cref="MovedEntity"/>).</param>
        /// <param name="withPassages">Whether the members pass what their passages let them (not when pushed).</param>
        private MoverSteps BodySteps(Shape shape, LowHighGroundConnector connector, Team team,
            IReadOnlySet<Guid>? alsoIgnored, bool withPassages)
        {
            var ignored = shape.Ids.Concat(alsoIgnored ?? new HashSet<Guid>()).ToHashSet();
            var partSteps = shape.Parts
                .Select(part => (Part: part, Steps: new MoverSteps(Graph, Config, part.Connector, part.Team,
                    part.Size, point => IsImpassableFor(point, part.Connector, part.Team, part.Size,
                        withPassages ? part.Passage : Passage.None, ignored))))
                .ToList();
            return new MoverSteps(Graph, Config, connector, team, shape.Size,
                corner => partSteps.Any(each => PartPoint(corner, each.Part) is not { } point
                                                || each.Steps.IsImpassable(point)),
                decidesEveryPoint: true,
                allowsStep: (from, to) => partSteps.All(each =>
                    PartPoint(from, each.Part) is { } partFrom && PartPoint(to, each.Part) is { } partTo
                                                              && float.IsPositiveInfinity(
                                                                  each.Steps.GetConnectionWeight(partFrom, partTo))
                                                              is false));
        }

        /// <summary>Whether the graphs of the body's footprint and of each of its members exist.</summary>
        private bool IsSupported(Shape shape, LowHighGroundConnector connector, Team team)
            => (shape.Size > Config.MaxSizeForPathfinding) is false && Graph.IsSupported(connector, team, shape.Size)
                                                           && shape.Parts.All(part => Graph.IsSupported(
                                                               part.Connector, part.Team, part.Size));

        /// <summary>The corner of the body's footprint, on its graph, while the entity stands on the point.</summary>
        private Point? CornerOf(Point own, Shape shape, LowHighGroundConnector connector, Team team)
            => PointAtOffset(own, -shape.Own.Offset, connector, team, shape.Size);

        /// <summary>Where the member stands, on its graph, while the body's footprint's corner is on the point.</summary>
        private Point? PartPoint(Point corner, Shape.Part part)
            => PointAtOffset(corner, part.Offset, part.Connector, part.Team, part.Size);

        private List<Point> OwnPoints(IEnumerable<Point> corners, Shape shape)
            => corners.Select(corner => PartPoint(corner, shape.Own)).OfType<Point>().ToList();

        /// <summary>
        /// The point of the graph at the offset from the given point: on its level where the offset is none, otherwise
        /// the highest there (as a footprint has it, see <see cref="GetFootprint"/>); none where the graph has no such
        /// point.
        /// </summary>
        private Point? PointAtOffset(Point point, Vector2Int offset, LowHighGroundConnector connector, Team team,
            PathfindingSize size)
        {
            var position = point.Position + offset;
            if (position.IsInBoundsOf(Config.MapSize) is false || Graph.IsSupported(connector, team, size) is false)
                return null;

            if (offset.Equals(Vector2Int.Zero))
                return Graph.TryGetPointId(position, connector, team, size, out var sameLevel, point.IsHighGround)
                    ? Graph.GetPoint(sameLevel, connector, team, size)
                    : null;

            return Graph.TryGetPointId(position, connector, team, size, out var id, true)
                   || Graph.TryGetPointId(position, connector, team, size, out id, false)
                ? Graph.GetPoint(id, connector, team, size)
                : null;
        }

        /// <summary>
        /// Whether something that doesn't occupy space can end on the point: the terrain under its footprint isn't
        /// impassable (a point of a larger size's graph carries the heaviest terrain of its footprint, impassable past
        /// the map's edge), and no entity on its footprint (see <see cref="CanStandOn(Point, LowHighGroundConnector,
        /// Team, PathfindingSize, Guid?)"/>) keeps every team from passing there, as a structure does and a unit
        /// doesn't.
        /// </summary>
        private bool CanLieOn(Point point, LowHighGroundConnector connector, Team team, PathfindingSize size)
        {
            if (float.IsPositiveInfinity(Config.TerrainWeights.GetValueOrDefault(point.OriginalTerrainIndex, 
                    float.PositiveInfinity)))
                return false;

            var (footprint, upperBounds) = GetFootprint(point, connector, team, size);
            return GetEntitiesIntersectingWith(point.Position, upperBounds)
                .All(entity => FootprintOn(entity, footprint)
                    .All(footprintPoint => Graph.SupportedTeams
                        .Any(anyTeam => entity.CanBeMovedThroughAt(footprintPoint, anyTeam, Passage.None))));
        }

        public IEnumerable<Point> FindPath(Point to, 
            LowHighGroundConnector connector, Team team, PathfindingSize pathfindingSize, Follower? follower = null,
            Passage passage = default, Body? body = null)
        {
            if (to.Position.IsInBoundsOf(Config.MapSize) is false
                || Graph.IsSupported(connector, team, pathfindingSize) is false)
                return [];

            if (body is { Others.Count: > 0 })
                return FindPathInBody(to, connector, team, pathfindingSize, follower, passage, body);

            if (follower is not null)
                return _followerSearch is not null
                       && _followerSearch.IsFor(connector, team, pathfindingSize, follower, passage, null)
                    ? _followerSearch.FindPath(to)
                    : [];

            if (passage.IsNone is false)
                return _passageSearch is not null && _passageSearch.IsFor(connector, team, pathfindingSize, passage)
                    ? _passageSearch.FindPath(to)
                    : [];

            var points = Graph.GetShortestPathFromPoint(to.Id, connector, team, pathfindingSize);

            var path = new List<Point> { Graph.GetPoint(to.Id, connector, team, pathfindingSize) };
            path.AddRange(points);
            path.Reverse();

            return path;
        }

        /// <summary>The entity's own path along its body's search (see <see cref="GetAvailablePointsInBody"/>).</summary>
        private IEnumerable<Point> FindPathInBody(Point to, LowHighGroundConnector connector, Team team,
            PathfindingSize pathfindingSize, Follower? follower, Passage passage, Body body)
        {
            var shape = Shape.Of(pathfindingSize, team, connector, passage, body);
            if (IsSupported(shape, connector, team) is false
                || Graph.TryGetPoint(to.Id, connector, team, pathfindingSize, out var own) is false
                || CornerOf(own, shape, connector, team) is not { } corner)
                return [];

            var corners = follower is null
                ? _passageSearch is not null && _passageSearch.IsFor(connector, team, shape.Size, passage, body)
                    ? _passageSearch.FindPath(corner)
                    : []
                : _followerSearch is not null
                  && _followerSearch.IsFor(connector, team, shape.Size, follower, passage, body)
                    ? _followerSearch.FindPath(corner)
                    : [];
            var path = OwnPoints(corners, shape);
            return path.Count == corners.Count ? path : [];
        }

        public IList<Point> GetFollowerPoints(IList<Point> path, PathfindingSize sourceSize, Follower follower,
            LowHighGroundConnector connector, Body? body = null)
        {
            if (Graph.IsSupported(connector, follower.Team, follower.Size) is false)
                return [];

            if (body?.Others.FirstOrDefault(member => member.Id == follower.SourceId) is { } source)
            {
                path = GetBodyMemberPoints(path, source);
                sourceSize = source.Size;
            }

            return FollowerSearch.GetFollowerPoints(Graph, path, sourceSize, follower, connector) ?? [];
        }

        public IList<Point> GetBodyMemberPoints(IList<Point> path, BodyMember member)
        {
            var points = path
                .Select(point => PointAtOffset(point, member.Offset, member.Connector, member.Team, member.Size))
                .ToList();
            return points.All(point => point is not null) ? points! : [];
        }

        public PushPath GetPushPath(Point from, Vector2Int direction, int length, LowHighGroundConnector connector,
            Team team, PathfindingSize pathfindingSize, Guid? entityId = null, Follower? follower = null,
            Leash? leash = null, IReadOnlyCollection<MovedEntity>? moved = null, Body? body = null)
        {
            moved ??= [];
            if (body is { Others.Count: > 0 })
                return GetBodyPushPath(from, direction, length, connector, team, pathfindingSize, entityId, follower,
                    leash, moved, body);

            if (Graph.IsSupported(connector, team, pathfindingSize) is false
                || Graph.TryGetPoint(from.Id, connector, team, pathfindingSize, out var current) is false)
                return new PushPath([from], length > 0, []);

            Point? followerPoint = null;
            if (follower is not null
                && (Graph.IsSupported(connector, follower.Team, follower.Size) is false
                    || Graph.TryGetPoint(follower.Point.Id, connector, follower.Team, follower.Size,
                        out followerPoint) is false))
                return new PushPath([current], length > 0, []);

            var path = new List<Point> { current };
            var followerPoints = followerPoint is null ? new List<Point>() : [followerPoint];
            var step = new Vector2Int(Math.Sign(direction.X), Math.Sign(direction.Y));
            if (step.Equals(Vector2Int.Zero) || length <= 0)
                return new PushPath(path, false, followerPoints);

            var movedIds = moved.Select(entity => entity.Id).ToHashSet();
            var steps = new MoverSteps(Graph, Config, connector, team, pathfindingSize,
                point => IsImpassableFor(point, connector, team, pathfindingSize, Passage.None, movedIds));
            var ignored = movedIds.ToHashSet();
            if (entityId is { } id)
                ignored.Add(id);
            if (follower is not null)
                ignored.Add(follower.Id);

            for (var taken = 0; taken < length; taken++)
            {
                var position = current.Position + step;
                if (position.IsInBoundsOf(Config.MapSize) is false)
                    return new PushPath(path, true, followerPoints);

                var next = Levels(current)
                    .Where(isHighGround => Graph.ContainsPoint(position, connector, team, pathfindingSize,
                        isHighGround))
                    .Select(isHighGround => Graph.GetPoint(position, connector, team, pathfindingSize, isHighGround))
                    .Select(to => (To: to, Follower: CanBePushedOnto(current, to, followerPoint)))
                    .FirstOrDefault(candidate => candidate.Follower.CanBe);
                if (next.To is null)
                    return new PushPath(path, true, followerPoints);

                path.Add(next.To);
                if (next.Follower.Point is { } nextFollowerPoint)
                    followerPoints.Add(nextFollowerPoint);
                current = next.To;
                followerPoint = next.Follower.Point;
            }

            return new PushPath(path, false, followerPoints);

            IEnumerable<bool> Levels(Point point) => [point.IsHighGround, point.IsHighGround is false];

            (bool CanBe, Point? Point) CanBePushedOnto(Point stepFrom, Point to, Point? followerAt)
            {
                if (float.IsPositiveInfinity(steps.GetConnectionWeight(stepFrom, to))
                    || steps.IsImpassable(to)
                    || CanStandOn(to, connector, team, pathfindingSize, ignored) is false
                    || CoversMoved(to, pathfindingSize)
                    || (leash is not null && Follower.FootprintDistance(to.Position, pathfindingSize,
                        leash.SourcePoint.Position, leash.SourceSize) > leash.Length))
                    return (false, null);

                if (follower is null || followerAt is null)
                    return (true, null);

                if (FollowerSearch.TryFollow(Graph, follower, followerAt, stepFrom, to, pathfindingSize, connector,
                        out var nextFollowerPoint) is false
                    || follower.MayEndAt(nextFollowerPoint, to, pathfindingSize) is false
                    || FollowerCanEndOn(follower, nextFollowerPoint, connector, movedIds) is false
                    || CoversMoved(nextFollowerPoint, follower.Size))
                    return (false, null);

                return (true, nextFollowerPoint);
            }

            // Where the entity itself and its follower were moved to is theirs to take, not something blocking them
            bool CoversMoved(Point point, PathfindingSize size)
                => moved.Count > 0 && GetFootprint(point, connector, team, size).Footprint
                    .Any(footprintPoint => moved.Any(entity => entity.Id != entityId && entity.Id != follower?.Id
                                                               && entity.Covers(footprintPoint)));
        }

        /// <summary>
        /// Whether the follower can end on the point: where it can stand if it occupies space (it and its source
        /// aside), otherwise where it can lie (see <see cref="CanLieOn"/>).
        /// </summary>
        private bool FollowerCanEndOn(Follower follower, Point point, LowHighGroundConnector connector,
            IReadOnlyCollection<Guid>? alsoIgnored = null)
            => follower.OccupiesSpace
                ? CanStandOn(point, connector, follower.Team, follower.Size,
                    [follower.Id, follower.SourceId, ..alsoIgnored ?? []])
                : CanLieOn(point, connector, follower.Team, follower.Size);

        /// <summary>
        /// The push of an entity standing in a body (see <see cref="GetPushPath"/>): the body's footprint pushed along
        /// its steps (<see cref="BodySteps"/>, without passages), each step onto a point every member can stand on
        /// where it comes, none of them on what was moved elsewhere, the entity within its leash, the follower
        /// following its source and ending off every member; the entity's own points.
        /// </summary>
        private PushPath GetBodyPushPath(Point from, Vector2Int direction, int length,
            LowHighGroundConnector connector, Team team, PathfindingSize pathfindingSize, Guid? entityId,
            Follower? follower, Leash? leash, IReadOnlyCollection<MovedEntity> moved, Body body)
        {
            var shape = Shape.Of(pathfindingSize, team, connector, Passage.None, body);
            if (IsSupported(shape, connector, team) is false
                || Graph.TryGetPoint(from.Id, connector, team, pathfindingSize, out var own) is false
                || CornerOf(own, shape, connector, team) is not { } current)
                return new PushPath([from], length > 0, []);

            Point? followerPoint = null;
            if (follower is not null
                && (Graph.IsSupported(connector, follower.Team, follower.Size) is false
                    || Graph.TryGetPoint(follower.Point.Id, connector, follower.Team, follower.Size,
                        out followerPoint) is false))
                return new PushPath([own], length > 0, []);

            var path = new List<Point> { own };
            var followerPoints = followerPoint is null ? new List<Point>() : [followerPoint];
            var step = new Vector2Int(Math.Sign(direction.X), Math.Sign(direction.Y));
            if (step.Equals(Vector2Int.Zero) || length <= 0)
                return new PushPath(path, false, followerPoints);

            var movedIds = moved.Select(entity => entity.Id).ToHashSet();
            var steps = BodySteps(shape, connector, team, movedIds, false);
            var ignored = movedIds.Concat(shape.Ids).ToHashSet();
            var ignoredForFollower = ignored.ToHashSet();
            if (follower is not null)
                ignored.Add(follower.Id);
            var source = follower is null ? null : shape.SourceOf(follower);

            for (var taken = 0; taken < length; taken++)
            {
                var position = current.Position + step;
                if (position.IsInBoundsOf(Config.MapSize) is false)
                    return new PushPath(path, true, followerPoints);

                var next = Levels(current)
                    .Where(isHighGround => Graph.ContainsPoint(position, connector, team, shape.Size, isHighGround))
                    .Select(isHighGround => Graph.GetPoint(position, connector, team, shape.Size, isHighGround))
                    .Select(to => (To: to, Follower: CanBePushedOnto(current, to, followerPoint)))
                    .FirstOrDefault(candidate => candidate.Follower.CanBe);
                if (next.To is null || PartPoint(next.To, shape.Own) is not { } ownNext)
                    return new PushPath(path, true, followerPoints);

                path.Add(ownNext);
                if (next.Follower.Point is { } nextFollowerPoint)
                    followerPoints.Add(nextFollowerPoint);
                current = next.To;
                followerPoint = next.Follower.Point;
            }

            return new PushPath(path, false, followerPoints);

            IEnumerable<bool> Levels(Point point) => [point.IsHighGround, point.IsHighGround is false];

            (bool CanBe, Point? Point) CanBePushedOnto(Point stepFrom, Point to, Point? followerAt)
            {
                if (float.IsPositiveInfinity(steps.GetConnectionWeight(stepFrom, to)) || steps.IsImpassable(to))
                    return (false, null);

                var members = new List<(Point Point, PathfindingSize Size)>();
                foreach (var part in shape.Parts)
                {
                    if (PartPoint(to, part) is not { } partPoint
                        || CanStandOn(partPoint, part.Connector, part.Team, part.Size, ignored) is false
                        || CoversMoved(partPoint, part.Connector, part.Team, part.Size))
                        return (false, null);

                    members.Add((partPoint, part.Size));
                }

                if (leash is not null && Follower.FootprintDistance(members[0].Point.Position, pathfindingSize,
                        leash.SourcePoint.Position, leash.SourceSize) > leash.Length)
                    return (false, null);

                if (follower is null || followerAt is null || source is null)
                    return (true, null);

                if (PartPoint(stepFrom, source) is not { } sourceFrom
                    || PartPoint(to, source) is not { } sourceTo
                    || FollowerSearch.TryFollow(Graph, follower, followerAt, sourceFrom, sourceTo, source.Size,
                        connector, out var nextFollowerPoint) is false
                    || follower.MayEndAt(nextFollowerPoint, members) is false
                    || FollowerCanEndOn(follower, nextFollowerPoint, connector, ignoredForFollower) is false
                    || CoversMoved(nextFollowerPoint, connector, follower.Team, follower.Size))
                    return (false, null);

                return (true, nextFollowerPoint);
            }

            // Where the members and the follower were moved to is theirs to take, not something blocking them
            bool CoversMoved(Point point, LowHighGroundConnector pointConnector, Team pointTeam, PathfindingSize size)
                => moved.Count > 0 && GetFootprint(point, pointConnector, pointTeam, size).Footprint
                    .Any(footprintPoint => moved.Any(entity => shape.Ids.Contains(entity.Id) is false
                                                               && entity.Id != follower?.Id
                                                               && entity.Covers(footprintPoint)));
        }

        public bool CanStandOn(Point point, LowHighGroundConnector connector, Team team,
            PathfindingSize pathfindingSize, Body body, IReadOnlyCollection<Guid>? alsoIgnoredEntityIds = null)
        {
            var shape = Shape.Of(pathfindingSize, team, connector, Passage.None, body);
            var ignored = shape.Ids.Concat(alsoIgnoredEntityIds ?? []).ToHashSet();
            if (IsSupported(shape, connector, team) is false
                || Graph.TryGetPoint(point.Id, connector, team, pathfindingSize, out var own) is false
                || CornerOf(own, shape, connector, team) is not { } corner)
                return false;

            return shape.Parts.All(part => PartPoint(corner, part) is { } partPoint
                                           && CanStandOn(partPoint, part.Connector, part.Team, part.Size,
                                               ignored));
        }

        public bool CanStandOn(Point point, LowHighGroundConnector connector, Team team,
            PathfindingSize pathfindingSize, Guid? standingEntityId = null)
            => CanStandOn(point, connector, team, pathfindingSize, 
                standingEntityId is { } id ? [id] : Array.Empty<Guid>());

        public bool CanStandOn(Point point, LowHighGroundConnector connector, Team team, 
            PathfindingSize pathfindingSize, IReadOnlyCollection<Guid> ignoredEntityIds)
        {
            if (Graph.IsSupported(connector, team, pathfindingSize) is false)
                return false;

            var (footprint, upperBounds) = GetFootprint(point, connector, team, pathfindingSize);
            return GetEntitiesIntersectingWith(point.Position, upperBounds)
                .Where(entity => ignoredEntityIds.Contains(entity.Id) is false)
                .All(entity => FootprintOn(entity, footprint)
                    .All(footprintPoint => entity.CanBeMovedOnAt(footprintPoint, team)));
        }

        private (List<Point> Footprint, Vector2Int UpperBounds) GetFootprint(Point point, 
            LowHighGroundConnector connector, Team team, PathfindingSize size)
        {
            var upperBounds = point.Position + Vector2Int.One * size.Value;
            var footprint = IterateVector2Int.Positions(point.Position, upperBounds)
                .Where(position => position.IsInBoundsOf(Config.MapSize))
                .Select(position => position.Equals(point.Position)
                    ? point
                    : Graph.GetHighestPoint(position, connector, team, size))
                .ToList();
            return (footprint, upperBounds);
        }

        /// <summary>The points of a mover's footprint the entity occupies (see
        /// <see cref="PathfindingEntity.OccupiesFootprint"/>).</summary>
        private IEnumerable<Point> FootprintOn(PathfindingEntity entity, IEnumerable<Point> footprint) 
            => footprint
                .Where(footprintPoint => footprintPoint.Position.IsInBoundsOf(entity.Position, entity.UpperBounds))
                .Where(footprintPoint => entity.OccupiesFootprint
                    ? footprintPoint.Position.Equals(entity.Position)
                        ? footprintPoint.IsHighGround == entity.IsOnHighGround
                        : footprintPoint.IsHighGround || Graph.ContainsMainPoint(footprintPoint.Position, true) is false
                    : entity.IsOnHighGround is false || footprintPoint.IsHighGround);

        public IEnumerable<Point> GetPointsInReach(Point point, LowHighGroundConnector connector, Team team, 
            PathfindingSize pathfindingSize, int distance, Passage passage = default)
        {
            if (Graph.IsSupported(connector, team, 1) is false)
                return [];

            var steps = passage.IsNone ? null : StepsFor(connector, team, 1, passage);

            var footprint = IterateVector2Int
                .Positions(point.Position, point.Position + Vector2Int.One * pathfindingSize.Value)
                .Where(position => position.IsInBoundsOf(Config.MapSize))
                .Select(position => position.Equals(point.Position)
                    ? Graph.GetPoint(position, connector, team, 1, point.IsHighGround)
                    : Graph.GetHighestPoint(position, connector, team, 1))
                .ToList();

            var reached = footprint.Select(x => x.Id).ToHashSet();
            var frontier = footprint;
            var inReach = new List<Point>();
            for (var step = 0; step < distance; step++)
            {
                var next = new List<Point>();
                foreach (var from in frontier)
                {
                    foreach (var neighbour in GetNeighbours(from, connector, team))
                    {
                        if (reached.Contains(neighbour.Id) 
                            || (steps is null
                                ? Graph.IsTraversable(from, neighbour, connector, team, 1)
                                : float.IsPositiveInfinity(steps.GetConnectionWeight(from, neighbour)) is false) 
                            is false)
                            continue;

                        reached.Add(neighbour.Id);
                        inReach.Add(neighbour);
                        if ((steps?.IsImpassable(neighbour) ?? neighbour.IsImpassable) is false)
                            next.Add(neighbour);
                    }
                }

                frontier = next;
            }

            return inReach;
        }

        private IEnumerable<Point> GetNeighbours(Point point, LowHighGroundConnector connector, Team team) 
            => point.Position
                .AdjacentPositions(true)
                .Where(position => position.IsInBoundsOf(Config.MapSize))
                .SelectMany(position => new[] { false, true }
                    .Where(isHighGround => Graph.ContainsPoint(position, connector, team, 1, isHighGround))
                    .Select(isHighGround => Graph.GetPoint(position, connector, team, 1, isHighGround)));

        public float GetStepWeight(Point from, Point to, LowHighGroundConnector connector, Team team, 
            PathfindingSize pathfindingSize, Passage passage = default)
        {
            if (Graph.IsSupported(connector, team, pathfindingSize) is false)
                return float.PositiveInfinity;

            if (passage.IsNone)
                return Graph.GetConnectionWeight(from, to, connector, team, pathfindingSize);

            return Graph.TryGetPoint(from.Id, connector, team, pathfindingSize, out var graphFrom)
                   && Graph.TryGetPoint(to.Id, connector, team, pathfindingSize, out var graphTo)
                ? StepsFor(connector, team, pathfindingSize, passage).GetConnectionWeight(graphFrom, graphTo)
                : float.PositiveInfinity;
        }

        public bool IsConnectionTraversable(Point pointA, Point pointB, 
            LowHighGroundConnector connector, Team team, PathfindingSize pathfindingSize)
        {
            if (Graph.IsSupported(connector, team, pathfindingSize) is false)
                return false;

            return Graph.IsTraversable(pointA, pointB, connector, team, pathfindingSize)
                && Graph.IsTraversable(pointB, pointA, connector, team, pathfindingSize);
        }

        public IEnumerable<Point> GetTerrainPoints() => Graph.GetTerrainPoints();
        
        internal Point? GetPointAt(Vector2Int position, bool isHighGround, PathfindingSize size, 
            LowHighGroundConnector? connector = null, Team? team = null) 
            => Graph.ContainsPoint(
                position, connector ?? LowHighGroundConnector.Default, team ?? Team.Default, size, isHighGround) 
                ? Graph.GetPoint(
                    position, connector ?? LowHighGroundConnector.Default, team ?? Team.Default, size, isHighGround)
                : null;

        #endregion Getters

        #region Setters
        
        private class PipelineItem
        {
            public bool HasAscendableHighGround => AscendablePath.Any();

            public IList<IEnumerable<Vector2Int>> AscendablePath { get; set; } =
                new List<IEnumerable<Vector2Int>>();

            public void RemoveAscendablePath() => AscendablePath = new List<IEnumerable<Vector2Int>>();
            public bool HasHighGround => HighGroundPositions.Any();
            public IEnumerable<Vector2Int> HighGroundPositions { get; set; } = new List<Vector2Int>();
            public void RemoveHighGroundPositions() => HighGroundPositions = new List<Vector2Int>();
            public required PathfindingEntity OccupyingEntity { get; set; }
        }
        
        private interface IPathfindingChangeEvent;

        private class AscendableAdded : IPathfindingChangeEvent
        {
            public required IList<IEnumerable<Vector2Int>> AddedPath { get; init; }
        }

        private class AscendableRemoved : IPathfindingChangeEvent
        {
            public required IEnumerable<Point> RemovedPoints { get; init; }
        }

        private class HighGroundAdded : IPathfindingChangeEvent
        {
            public required IEnumerable<Vector2Int> AddedPositions { get; init; }
        }

        private class HighGroundRemoved : IPathfindingChangeEvent
        {
            public required IEnumerable<Point> RemovedPoints { get; init; }
        }
        
        private Dictionary<Guid, PipelineItem> PipelineItemsByEntityId { get; } = new();
        private Quadtree<PathfindingEntity> EntitiesSpatialMap { get; } = new();
        private Dictionary<Guid, ICollection<IPathfindingChangeEvent>> EventsByEntity { get; } = new();

        public void AddOrUpdateEntity(PathfindingEntity entity)
        {
            var entityIsBeingTracked = PipelineItemsByEntityId.ContainsKey(entity.Id);
            var pipelineItem = new PipelineItem
            {
                OccupyingEntity = entity
            };

            if (entityIsBeingTracked)
            {
                var existingEntity = PipelineItemsByEntityId[entity.Id].OccupyingEntity;
                EntitiesSpatialMap.Remove(existingEntity.Bounds, existingEntity);

                pipelineItem = PipelineItemsByEntityId[entity.Id];
            }

            pipelineItem.OccupyingEntity = entity;
            PipelineItemsByEntityId[entity.Id] = pipelineItem;
            EntitiesSpatialMap.Insert(entity.Bounds, entity);
            EventsByEntity[entity.Id] = new List<IPathfindingChangeEvent>();
        }

        public void RemoveEntity(Guid entityId)
        {
            if (PipelineItemsByEntityId.TryGetValue(entityId, out var item) is false)
                return;
            
            if (item.HasAscendableHighGround)
                RemoveAscendableHighGround(entityId);
            if (item.HasHighGround)
                RemoveHighGround(entityId);

            var entity = item.OccupyingEntity;
            EntitiesSpatialMap.Remove(entity.Bounds, entity);
            
            RunPathfindingPipeline(entity.Position, entity.UpperBounds);
            HandlePathfindingChangeEvents(entityId);
            
            PipelineItemsByEntityId.Remove(entityId);
            EventsByEntity.Remove(entityId);
        }

        public void AddAscendableHighGround(Guid entityId, IList<IEnumerable<Vector2Int>> path)
        {
            if (PipelineItemsByEntityId.TryGetValue(entityId, out var item) is false)
                return;

            item.AscendablePath = path;
            
            EventsByEntity[entityId].Add(new AscendableAdded
            {
                AddedPath = path
            });
        }

        public void RemoveAscendableHighGround(Guid entityId)
        {
            if (PipelineItemsByEntityId.TryGetValue(entityId, out var item) is false)
                return;

            var path = item.AscendablePath;
            var points = path.SelectMany(section => section,
                (_, pos) => Graph.GetMainPoint(pos, true)).ToList();
            item.RemoveAscendablePath();

            EventsByEntity[entityId].Add(new AscendableRemoved
            {
                RemovedPoints = points
            });
        }

        public void AddHighGround(Guid entityId, IEnumerable<Vector2Int> positions)
        {
            if (PipelineItemsByEntityId.TryGetValue(entityId, out var item) is false)
                return;

            var positionsList = positions.ToList();
            item.HighGroundPositions = positionsList;

            EventsByEntity[entityId].Add(new HighGroundAdded
            {
                AddedPositions = positionsList
            });
        }

        public void RemoveHighGround(Guid entityId)
        {
            if (PipelineItemsByEntityId.TryGetValue(entityId, out var item) is false)
                return;

            var points = item.HighGroundPositions
                .Select(pos => Graph.GetMainPoint(pos, true)).ToList();
            item.RemoveHighGroundPositions();

            EventsByEntity[entityId].Add(new HighGroundRemoved
            {
                RemovedPoints = points
            });
        }

        public void UpdateAround(Guid entityId)
        {
            if (PipelineItemsByEntityId.TryGetValue(entityId, out var item) is false)
                return;

            var entity = item.OccupyingEntity;
            RunPathfindingPipeline(entity.Position, entity.UpperBounds);

            HandlePathfindingChangeEvents(entityId);
        }

        private void HandlePathfindingChangeEvents(Guid entityId)
        {
            foreach (var @event in EventsByEntity[entityId])
            {
                HandlePathfindingChangeEvent(@event);
            }
        }

        private void HandlePathfindingChangeEvent(IPathfindingChangeEvent @event)
        {
            switch (@event)
            {
                case AscendableAdded ascendableAdded:
                    foreach (var section in ascendableAdded.AddedPath)
                    {
                        foreach (var coordinates in section)
                        {
                            if (Graph.ContainsMainPoint(coordinates, true) is false)
                                continue;
                            
                            var point = Graph.GetMainPoint(coordinates, true);
                            PointAdded(point);
                        }
                    }
                    break;
                case AscendableRemoved ascendableRemoved:
                    foreach (var point in ascendableRemoved.RemovedPoints)
                    {
                        PointRemoved(point);
                    }
                    break;
                case HighGroundAdded highGroundAdded:
                    foreach (var position in highGroundAdded.AddedPositions)
                    {
                        if (Graph.ContainsMainPoint(position, true) is false)
                            continue;
                        
                        var point = Graph.GetMainPoint(position, true);
                        PointAdded(point);
                    }
                    break;
                case HighGroundRemoved highGroundRemoved:
                    foreach (var point in highGroundRemoved.RemovedPoints)
                    {
                        PointRemoved(point);
                    }
                    break;
                default:
                    throw new ArgumentOutOfRangeException($"{nameof(@event)} type is not implemented in " +
                                                          $"{nameof(Pathfinding)}." +
                                                          $"{nameof(HandlePathfindingChangeEvent)}");
            }
        }

        private void RunPathfindingPipeline(Vector2Int from, Vector2Int to)
        {
            var boundsOffset = Vector2Int.One * Config.MaxSizeForPathfinding.Value;
            var lowerBounds = from - boundsOffset;
            var upperBounds = to + boundsOffset;
            var foundItems = GetEntitiesIntersectingWith(lowerBounds, upperBounds + boundsOffset)
                .Select(e => PipelineItemsByEntityId[e.Id])
                .ToList();

            Graph.ResetToTerrainPoints(lowerBounds, upperBounds);

            foreach (var item in foundItems)
            {
                RunHighGroundCalculation(item.HighGroundPositions);
            }
            
            foreach (var item in foundItems)
            {
                RunAscendableCalculation(item.AscendablePath, item.OccupyingEntity);
            }
            
            var occupationPositions = new HashSet<Vector2Int>();
            foreach (var item in foundItems)
            {
                var foundOccupationPositions = RunOccupationCalculation(item);
                occupationPositions.UnionWith(foundOccupationPositions);
            }
            
            RunDiagonalConnectionCalculation(occupationPositions);
        }

        private IEnumerable<PathfindingEntity> GetEntitiesIntersectingWith(Vector2Int lowerBounds,
            Vector2Int upperBounds)
        {
            var searchBounds = new Envelope(
                new Coordinate(lowerBounds.X, lowerBounds.Y),
                new Coordinate(upperBounds.X, upperBounds.Y));
            return EntitiesSpatialMap
                .Query(searchBounds)
                .Where(x => x.Bounds.Intersects(searchBounds));
        }

        private void RunHighGroundCalculation(IEnumerable<Vector2Int> highGroundPositions)
        {
            foreach (var pos in highGroundPositions)
            {
                if (pos.IsInBoundsOf(Config.MapSize) is false)
                    continue;

                if (Graph.ContainsMainPoint(pos, true))
                    continue;

                var point = Graph.AddPoint(pos, true, false, 100);

                if (Config.DebugEnabled)
                    Console.WriteLine($"1. Creating point {JsonConvert.SerializeObject(point)}");

                foreach (var offset in IterateVector2Int.Positions(
                             new Vector2Int(-1, -1), new Vector2Int(2, 2)))
                {
                    TryConnectingToAdjacentHighGroundPoint(point, offset);
                    
                    TryConnectingToAdjacentLowGroundPoint(point, offset);
                }
            }
        }

        private void RunAscendableCalculation(IList<IEnumerable<Vector2Int>> path, 
            PathfindingEntity ascendableEntity)
        {
            if (path.IsEmpty())
                return;

            var currentAscensionLevel = Config.MaxAscensionLevel;
            var ascensionGain = (int)((float)Config.MaxAscensionLevel / path.Count);
            for (var currentStep = 0; currentStep < path.Count; currentStep++)
            {
                foreach (var pos in path[currentStep])
                {
                    if (pos.IsInBoundsOf(Config.MapSize) is false)
                        continue;

                    var point = GetExistingOrAddNewHighGroundPoint(pos, currentAscensionLevel);

                    foreach (var offset in IterateVector2Int.Positions(
                                 new Vector2Int(-1, -1), new Vector2Int(2, 2)))
                    {
                        TryConnectingToAdjacentHighGroundPoint(point, offset);

                        TryConnectingToAdjacentLowGroundPoint(point, offset, currentStep, 
                            path.Count, ascendableEntity);

                        TryConnectingToAdjacentPreviousStepPoint(point, offset, currentStep, path);
                    }
                }
                
                currentAscensionLevel -= ascensionGain;
                currentAscensionLevel = currentAscensionLevel < 0 ? 0 : currentAscensionLevel;
            }
        }
        
        private IEnumerable<Vector2Int> RunOccupationCalculation(PipelineItem item)
        {
            var entity = item.OccupyingEntity;
            var offset = Vector2Int.One * Config.MaxSizeForPathfinding.Value;
            var entityPositions = IterateVector2Int
                .Positions(entity.Position - offset, entity.UpperBounds + offset, true)
                .Where(position => position.IsInBoundsOf(Config.MapSize))
                .ToList();

            var highGroundPoints = entityPositions
                .Where(position => Graph.ContainsMainPoint(position, true))
                .Select(position => Graph.GetMainPoint(position, true))
                .ToList();

            var lowGroundPoints = entityPositions
                .Where(position => Graph.ContainsMainPoint(position, false))
                .Select(position => Graph.GetMainPoint(position, false))
                .ToList();
            
            lowGroundPoints.AddRange(highGroundPoints);

            foreach (var mainPoint in lowGroundPoints)
            {
                foreach (var connector in Graph.SupportedConnectors)
                {
                    foreach (var team in Graph.SupportedTeams)
                    {
                        foreach (var pathfindingSize in Graph.SupportedSizes)
                        {
                            var isImpassable = PointShouldBeImpassable(mainPoint, entity, connector, team, pathfindingSize);
                            Graph.SetPointImpassable(isImpassable, mainPoint.Id, connector, team, pathfindingSize);
                        }
                    }
                }
            }
            
            return entityPositions;
        }
        
        private void RunDiagonalConnectionCalculation(IEnumerable<Vector2Int> positions)
        {
            foreach (var position in positions)
            {
                Graph.UpdateDiagonalConnection(position);
            }
        }

        private bool PointShouldBeImpassable(Point mainPoint, PathfindingEntity entity, 
            LowHighGroundConnector connector, Team team, PathfindingSize size)
            => Graph.GetPoint(mainPoint.Id, connector, team, size).IsImpassable
               || EntityBlocksPoint(mainPoint, entity, connector, team, size, Passage.None);

        /// <summary>
        /// Whether a point of the graph (connector, team, size) at the main point's position and level is impassable
        /// for a mover with the passage, the entity near it being considered (the decision the graphs are built by,
        /// <see cref="RunOccupationCalculation"/>, and a mover's own steps decide again, <see cref="IsImpassableFor"/>):
        /// it is on the low ground under high ground, its footprint leaves the map, or the entity doesn't let the
        /// mover through on its footprint or the footprint's heights don't connect smoothly.
        /// </summary>
        private bool EntityBlocksPoint(Point mainPoint, PathfindingEntity entity, LowHighGroundConnector connector, 
            Team team, PathfindingSize size, Passage passage)
        {
            if (mainPoint.IsLowGround 
                && Graph.ContainsMainPoint(mainPoint.Position, true))
                return true;

            var lowerBounds = mainPoint.Position;
            var upperBounds = mainPoint.Position + Vector2Int.One * size.Value;
            var positionsToCheck = IterateVector2Int
                .Positions(lowerBounds, upperBounds)
                .ToList();

            if (positionsToCheck.Any(x => x.IsInBoundsOf(Config.MapSize) is false))
                return true;

            var footprintPoints = positionsToCheck
                .Select(x => Graph.GetHighestPoint(x, connector, team, size))
                .ToList();
            
            if (AllPointsWithinEntityCanBeUsedToMoveThrough(footprintPoints, entity, team, passage)
                && AllPointsHaveSmoothGradient(footprintPoints, connector, team, size, lowerBounds, upperBounds))
                return false;
            
            return true;
        }

        /// <summary>
        /// Whether a mover with the passage can't pass the point of its team's graph (connector, team, size): its
        /// terrain is impassable, or an entity whose occupation reaches it blocks it for the mover
        /// (<see cref="EntityBlocksPoint"/>), as the graph would have it if the mover's passage were its team's.
        /// </summary>
        /// <param name="ignored">Entities not considered (e.g. standing elsewhere, see <see cref="MovedEntity"/>).
        /// </param>
        private bool IsImpassableFor(Point point, LowHighGroundConnector connector, Team team, PathfindingSize size,
            Passage passage, IReadOnlySet<Guid>? ignored = null)
        {
            if (float.IsPositiveInfinity(Config.TerrainWeights.GetValueOrDefault(point.UnoccupiedTerrainIndex, 
                    float.PositiveInfinity))
                || Graph.TryGetMainPointId(point.Position, out var mainPointId, point.IsHighGround) is false)
                return true;

            var mainPoint = Graph.GetMainPoint(mainPointId);
            return GetEntitiesReaching(point.Position)
                .Where(entity => ignored?.Contains(entity.Id) is not true)
                .Any(entity => EntityBlocksPoint(mainPoint, entity, connector, team, size, passage));
        }

        /// <summary>
        /// The entities whose occupation is decided at the position (those <see cref="RunOccupationCalculation"/>
        /// visits it for: it lies within their bounds widened by the largest pathfinding size).
        /// </summary>
        private IEnumerable<PathfindingEntity> GetEntitiesReaching(Vector2Int position)
        {
            var offset = Vector2Int.One * Config.MaxSizeForPathfinding.Value;
            return GetEntitiesIntersectingWith(position - offset, position + offset)
                .Where(entity => position.IsInBoundsOf(entity.Position - offset, entity.UpperBounds + offset));
        }

        private static bool AllPointsWithinEntityCanBeUsedToMoveThrough(IEnumerable<Point> points, 
            PathfindingEntity entity, Team forTeam, Passage passage) 
            => points
                .Where(point => point.Position.IsInBoundsOf(entity.Position, entity.UpperBounds))
                .All(point => entity.CanBeMovedThroughAt(point, forTeam, passage));

        private bool AllPointsHaveSmoothGradient(List<Point> points, LowHighGroundConnector connector, 
            Team team, PathfindingSize size, Vector2Int lowerBounds, Vector2Int upperBounds)
        {
            if (points.Count <= 1)
                return true;

            foreach (var point in points)
            {
                if (point.IsHighGround)
                    continue;
                
                foreach (var adjacentPosition in point.Position
                             .AdjacentPositions(true, lowerBounds, upperBounds))
                {
                    // Checking that adjacentPoint is within MapSize bounds is not needed because it is assumed
                    // that lowerBounds and upperBounds were checked to be valid before calling this method.
                    var adjacentPoint = Graph.GetHighestPoint(adjacentPosition, connector, team, size);

                    if (adjacentPoint.IsHighGround 
                        && Graph.HighGroundPointHasLowGroundConnection(adjacentPoint, point, connector, team, size) 
                            is false)
                        return false;
                }
            }

            return true;
        }

        private Point GetExistingOrAddNewHighGroundPoint(Vector2Int at, int currentAscensionLevel)
        {
            Point point;
            if (Graph.ContainsMainPoint(at, true))
            {
                point = Graph.GetMainPoint(at, true);
                if (Config.DebugEnabled)
                    Console.WriteLine($"1. Found existing point {JsonConvert.SerializeObject(point)}");
            }
            else
            {
                point = Graph.AddPoint(at, true, false, currentAscensionLevel);
                if (Config.DebugEnabled)
                    Console.WriteLine($"2. Creating point {JsonConvert.SerializeObject(point)}");
            }

            return point;
        }
        
        private void TryConnectingToAdjacentHighGroundPoint(Point point, Vector2Int offset)
        {
            var highGroundPoint = GetAdjacentConnectableMainPoint(point, offset, true);
            if (highGroundPoint == null) 
                return;
            
            Graph.ConnectPoints(point, highGroundPoint);
            if (Config.DebugEnabled)
                Console.WriteLine($"3. Connecting {JsonConvert.SerializeObject(point)} to high ground " +
                                  $"point {JsonConvert.SerializeObject(highGroundPoint)}. ");
        }

        private void TryConnectingToAdjacentLowGroundPoint(Point point, Vector2Int offset) 
            => TryConnectingToAdjacentLowGroundPointCore(point, offset, (_, _, _) => true, 
                null, string.Empty);

        private void TryConnectingToAdjacentLowGroundPoint(Point point, Vector2Int offset, int currentStep, 
            int pathCount, PathfindingEntity ascendableEntity)
        {
            var isLastStep = currentStep == pathCount - 1;

            TryConnectingToAdjacentLowGroundPointCore(point, offset,
                (lowP, p, team) => ascendableEntity.AllowsConnectionBetweenPoints(lowP, p, team),
                isLastStep ? p => p.ConnectedToLowGround = true : null,
                "ascendable "
            );
        }
        
        private void TryConnectingToAdjacentLowGroundPointCore(
            Point point,
            Vector2Int offset,
            Func<Point, Point, Team, bool> canConnect,
            Action<Point>? onConnectSuccess,
            string debugPrefix)
        {
            var lowGroundPoint = GetAdjacentConnectableMainPoint(point, offset, false);
            if (lowGroundPoint is null)
                return;

            foreach (var connector in Graph.SupportedConnectors)
            {
                foreach (var team in Graph.SupportedTeams)
                {
                    var entityAllowsConnection = canConnect(lowGroundPoint, point, team);

                    foreach (var size in Graph.SupportedSizes)
                    {
                        var ascendablePoint = Graph.GetPoint(point.Id, connector, team, size);
                        onConnectSuccess?.Invoke(ascendablePoint);
                        
                        Graph.ConnectPoints(ascendablePoint, lowGroundPoint, entityAllowsConnection, 
                            connector, team, size);
                    }
                    
                    if (Config.DebugEnabled)
                        Console.WriteLine($"3. Connecting {debugPrefix}{JsonConvert.SerializeObject(point)} to low " +
                                          $"ground point {JsonConvert.SerializeObject(lowGroundPoint)} for team {team}.");
                }
            }
        }

        private void TryConnectingToAdjacentPreviousStepPoint(Point point, Vector2Int offset, int currentStep, 
            IList<IEnumerable<Vector2Int>> path)
        {
            if (path.Count <= 1 || currentStep == 0) 
                return;
            
            var offsetPosition = point.Position + offset;
            var previousStepPositionExists = path[currentStep - 1].Any(x =>
                x.Equals(offsetPosition));
            if (previousStepPositionExists is false) 
                return;
            
            var previousStepPosition = path[currentStep - 1]
                .FirstOrDefault(x => x.Equals(offsetPosition));
            var previousStepPointExists = Graph.ContainsMainPoint(previousStepPosition, true);
            if (previousStepPointExists is false)
                return;
            
            var previousStepPoint = Graph.GetMainPoint(previousStepPosition, true);
            
            Graph.ConnectPoints(point, previousStepPoint);
            if (Config.DebugEnabled)
                Console.WriteLine($"4. Connecting {JsonConvert.SerializeObject(point)} to previous " +
                                  $"step point {JsonConvert.SerializeObject(previousStepPoint)}. ");
        }

        private Point? GetAdjacentConnectableMainPoint(Point point, Vector2Int offset, bool isHighGround)
        {
            var otherPosition = point.Position + offset;
            if (otherPosition.IsInBoundsOf(Config.MapSize) is false)
                return null;

            if (otherPosition.Equals(point.Position))
                return null;

            if (Graph.ContainsMainPoint(otherPosition, isHighGround) is false)
                return null;

            var otherPoint = Graph.GetMainPoint(otherPosition, isHighGround);

            if (isHighGround && AscensionLevelsAreWithinTolerance(point, otherPoint) is false)
                return null;

            return otherPoint;
        }

        private bool AscensionLevelsAreWithinTolerance(Point point, Point otherPoint)
            => Math.Abs(otherPoint.HighGroundAscensionLevel - point.HighGroundAscensionLevel)
               <= Config.HighGroundTolerance;

        #endregion Setters
    }
}