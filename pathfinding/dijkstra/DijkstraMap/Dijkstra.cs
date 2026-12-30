using LowAgeCommon.Copying;

namespace DijkstraMap
{
    /// <summary>
    /// Controls the direction of the <see cref="Dijkstra"/> in <see cref="Dijkstra.Recalculate"/>.
    /// </summary>
    public enum InputDirection
    {
        /// <summary>
        /// Input points are seen as <b>destinations</b>.
        ///
        /// This means the algorithm will compute path <b>from</b> various points
        /// <b>to</b> the closest input point.
        /// </summary>
        InputIsDestination,

        /// <summary>
        /// Input points are seen as <b>origin</b>.
        ///
        /// This means the algorithm will compute path <b>from</b> an origin <b>to</b>
        /// various points.
        /// </summary>
        InputIsOrigin,
    }

    /// <summary>
    /// Information computed by Dijkstra for a point, grouped in a single structure.
    /// </summary>
    public readonly struct PointComputedInfo : IEquatable<PointComputedInfo>
    {
        /// <summary>
        /// Cost of this point's shortest path.
        /// </summary>
        public Cost Cost { get; }

        /// <summary>
        /// Next point along the shortest path.
        /// </summary>
        public PointId Direction { get; }

        public PointComputedInfo(PointComputedInfo pointComputedInfo)
        {
            Cost = new Cost(pointComputedInfo.Cost.Value);
            Direction = new PointId(pointComputedInfo.Direction.Value);
        }
        
        public PointComputedInfo(Cost cost, PointId direction)
        {
            Cost = cost;
            Direction = direction;
        }

        public bool Equals(PointComputedInfo other)
            => Cost.Equals(other.Cost)
               && Direction.Equals(other.Direction);

        public override bool Equals(object obj) => obj is PointComputedInfo other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                return (Cost.GetHashCode() * 397) ^ Direction.GetHashCode();
            }
        }
    }

    /// <summary>
    /// <para>Representation of the map.</para>
    ///
    /// <para>This holds the necessary information for Dijkstra's algorithm.</para>
    ///
    /// <para>To use it, you should:</para>
    /// <para> - Populate the map with <see cref="Dijkstra.AddPoint"/>, <see cref="Dijkstra.ConnectPoints"/>...</para>
    /// <para> - Compute the shortest paths with <see cref="Dijkstra.Recalculate"/>.</para>
    /// </summary>
    public class Dijkstra : ICopiesItself
    {
        /// The points, their terrain and connections.
        internal PointStore Store { get; private set; } = new();

        /// What the last <see cref="Recalculate(PointId, IEnumerable{PointId}, InputDirection?, Cost?, List{Cost}, Dictionary{Terrain, Weight}, HashSet{PointId})"/> found.
        internal SearchResult Result { get; private set; } = new();

        /// Points not treated by the algorithm.
        internal HashSet<int> DisabledPoints { get; private set; } = [];

        /// <summary>
        /// <para>
        /// Recalculates cost map and direction map information for each
        /// point, overriding previous results.
        /// </para>
        /// <para>
        /// This is the central function of the library, the one that
        /// actually uses Dijkstra's algorithm.
        /// </para>
        /// </summary>
        /// <param name="origin">ID of the origin point.</param>
        /// <param name="additionalOrigins">Additional origin points.</param>
        /// <param name="inputIsDestination">If true, input points are seen as <b>destinations</b>. This means
        /// the algorithm will compute path <b>from</b> various points <b>to</b> the closest input point.
        /// Default = true.</param>
        /// <param name="maximumCost">Specifies maximum cost. Once all the shortest paths no
        /// longer than the maximum cost are found, the algorithm terminates. All points with
        /// cost bigger than this are treated as inaccessible. Default = <see cref="float.PositiveInfinity"/>.</param>
        /// <param name="initialCosts">Specifies initial costs for the given <see cref="origin"/>s. Values are
        /// paired with corresponding indices in the <see cref="origin"/> and <see cref="additionalOrigins"/>
        /// arguments. Every unspecified cost is defaulted to `0.0`.
        /// Can be used to weigh the <see cref="origin"/>s with a preference.</param>
        /// <param name="terrainWeights">Specifies weights of terrain types. Keys are terrain type IDs and values
        /// are floats. Unspecified terrains will have <see cref="float.PositiveInfinity"/> weight.
        /// <b>Note</b> that `-1` correspond to the default terrain (which have a weight of `1.0`), and will thus be
        /// ignored if it appears in the keys.</param>
        /// <param name="terminationPoints">A set of points that stop the computation if they are
        /// reached by the algorithm.</param>
        public void Recalculate(
            int origin,
            IEnumerable<int>? additionalOrigins = null,
            bool? inputIsDestination = null,
            float? maximumCost = null,
            List<float>? initialCosts = null,
            Dictionary<int, float>? terrainWeights = null,
            HashSet<int>? terminationPoints = null)
        {
            Search([origin, ..additionalOrigins ?? []], inputIsDestination is not false,
                maximumCost ?? float.PositiveInfinity, initialCosts ?? [], new TerrainWeights(terrainWeights),
                terminationPoints);
        }
        
        /// <summary>
        /// <para>
        /// Recalculates cost map and direction map information for each
        /// point, overriding previous results.
        /// </para>
        /// <para>
        /// This is the central function of the library, the one that
        /// actually uses Dijkstra's algorithm.
        /// </para>
        /// </summary>
        /// <param name="origin">ID of the origin point. <see cref="int"/> type can be used.</param>
        /// <param name="additionalOrigins">Additional origin points.</param>
        /// <param name="inputDirection">Specify how the <see cref="origin"/> point(s) are seen as.
        /// Default = <see cref="InputDirection.InputIsDestination"/>.</param>
        /// <param name="maximumCost">Specifies maximum cost. Once all the shortest paths no
        /// longer than the maximum cost are found, the algorithm terminates. All points with
        /// cost bigger than this are treated as inaccessible. <see cref="float"/> type can be used.
        /// Default = <see cref="float.PositiveInfinity"/>.</param>
        /// <param name="initialCosts">Specifies initial costs for the given <see cref="origin"/>s. Values are
        /// paired with corresponding indices in the <see cref="origin"/> and <see cref="additionalOrigins"/>
        /// arguments. Every unspecified cost is defaulted to `0.0`.
        /// Can be used to weigh the <see cref="origin"/>s with a preference.</param>
        /// <param name="terrainWeights">Specifies weights of terrain types. Keys are terrain type IDs and values
        /// are floats. Unspecified terrains will have <see cref="float.PositiveInfinity"/> weight.
        /// <b>Note</b> that `-1` correspond to the default terrain (which have a weight of `1.0`), and will thus be
        /// ignored if it appears in the keys.</param>
        /// <param name="terminationPoints">A set of points that stop the computation if they are
        /// reached by the algorithm.</param>
        public void Recalculate(
            PointId origin,
            IEnumerable<PointId>? additionalOrigins = null,
            InputDirection? inputDirection = null,
            Cost? maximumCost = null,
            List<Cost>? initialCosts = null,
            Dictionary<Terrain, Weight>? terrainWeights = null,
            HashSet<PointId>? terminationPoints = null)
        {
            Search([origin.Value, ..(additionalOrigins ?? []).Select(point => point.Value)],
                inputDirection is not InputDirection.InputIsOrigin, maximumCost?.Value ?? float.PositiveInfinity,
                initialCosts?.Select(cost => cost.Value).ToList() ?? [],
                new TerrainWeights(terrainWeights?.ToDictionary(pair => pair.Key.Value, pair => pair.Value.Value)),
                terminationPoints?.Select(point => point.Value).ToHashSet());
        }

        /// <remarks>
        /// A point reached again at a lower cost moves up in the queue if both ends of the connection are of the graph's
        /// grid; otherwise it is queued again besides (<see cref="PointStore.AreOfGrid"/>). As the search takes at most as
        /// many from the queue as there are points, it can end before it reached every point within the maximum cost.
        /// </remarks>
        private void Search(IReadOnlyList<int> origins, bool inputIsDestination, float maximumCost,
            IReadOnlyList<float> initialCosts, TerrainWeights terrainWeights, HashSet<int>? terminationPoints)
        {
            Result.Start(Store.Capacity);
            var open = new OpenPoints(Store.Capacity);
            for (var i = 0; i < origins.Count; i++)
            {
                if (Store.Has(origins[i]) is false)
                    continue;

                var cost = i < initialCosts.Count ? initialCosts[i] : 0f;
                Result.Reach(origins[i], cost, origins[i]);
                open.Enqueue(origins[i], cost);
            }

            var remaining = Store.Count;
            while (open.TryDequeue(out var point))
            {
                if (remaining-- < 0)
                    break;

                Result.Settle(point);
                if (terminationPoints?.Contains(point) is true)
                    break;

                var costSoFar = Result.CostOf(point);
                var weight = terrainWeights.OfOrigin(Store.TerrainOf(point, Terrain.Default.Value));
                foreach (var (next, connection) in Store.ConnectionsOf(point, inputIsDestination))
                {
                    if (DisabledPoints.Count > 0 && DisabledPoints.Contains(next))
                        continue;

                    var cost = costSoFar + StepCost(connection, weight, next, terrainWeights);
                    if (cost < Result.CostOf(next) && cost <= maximumCost)
                    {
                        if (Store.AreOfGrid(point, next))
                            open.EnqueueOrUpdate(next, cost);
                        else
                            open.Enqueue(next, cost);
                        Result.Reach(next, cost, point);
                    }
                }
            }
        }

        private float StepCost(float connection, float weightOfOrigin, int to, TerrainWeights terrainWeights)
            => connection * 0.5f * (weightOfOrigin
                                    + terrainWeights.OfDestination(Store.TerrainOf(to, Terrain.Default.Value)));

        /// <summary>
        /// The steps from the point along its connections (disabled points left out) and what each costs: the same
        /// costs <c>Recalculate</c> adds up from an origin, so a search of its own (e.g. over more than the point)
        /// gets the same costs.
        /// </summary>
        /// <param name="from">The point the steps leave.</param>
        /// <param name="terrainWeights">Weights of the terrain types, as for <c>Recalculate</c>.</param>
        public IEnumerable<(PointId To, Cost Cost)> GetStepsFrom(PointId from, Dictionary<int, float> terrainWeights)
            => StepsFrom(from.Value, terrainWeights).Select(step => (new PointId(step.To), new Cost(step.Cost)));

        /// <inheritdoc cref="GetStepsFrom"/>
        public IReadOnlyList<(int To, float Cost)> StepsFrom(int from, Dictionary<int, float> terrainWeights)
        {
            var weights = new TerrainWeights(terrainWeights);
            var weight = weights.OfOrigin(Store.TerrainOf(from, Terrain.Default.Value));
            var steps = new List<(int, float)>(8);
            foreach (var (to, connection) in Store.ConnectionsOf(from, incoming: false))
                if (DisabledPoints.Contains(to) is false)
                    steps.Add((to, StepCost(connection, weight, to, weights)));
            return steps;
        }

        /// Clears the <see cref="Dijkstra"/> of all points and connections.
        public void Clear()
        {
            Store = new PointStore();
            Result = new SearchResult();
            DisabledPoints.Clear();
        }

        /// <summary>
        /// A copy that changes on its own from now on. It shares its points with this one until either changes them, so
        /// it costs next to nothing (see <see cref="PointStore.Copy"/>).
        /// </summary>
        public Dijkstra DuplicateGraph()
        {
            var copy = new Dijkstra();
            copy.DuplicateGraphFrom(this);
            return copy;
        }

        object ICopiesItself.CopyItself(ObjectCopier copier) => DuplicateGraph();

        /// Updates current <see cref="Dijkstra"/> with the values copied from another <see cref="Dijkstra"/>.
        public void DuplicateGraphFrom(Dijkstra other)
        {
            Store = other.Store.Copy();
            Result = other.Result.Copy();
            DisabledPoints = [..other.DisabledPoints];
        }
    }
}
