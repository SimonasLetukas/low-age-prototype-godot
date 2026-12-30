namespace DijkstraMap.Methods
{
    public static class GetMaps
    {
        /// Given a `point`, returns the next point along the shortest path if it exists; otherwise null.
        public static PointId? GetDirectionAtPoint(this Dijkstra dijkstraMap, PointId point) 
            => dijkstraMap.Result.DirectionOf(point.Value) is { } direction ? new PointId(direction) : null;

        /// Returns the cost of the shortest path, or <see cref="Cost.Infinity"/> if not computed.
        public static Cost GetCostAtPoint(this Dijkstra dijkstraMap, PointId point) 
            => new(dijkstraMap.Result.CostOf(point.Value));
        
        /// Returns the entire Dijkstra map of directions and costs.
        public static Dictionary<PointId, PointComputedInfo> GetDirectionAndCostMap(this Dijkstra dijkstraMap) 
            => dijkstraMap.Result.Reached().ToDictionary(point => new PointId(point), point => new PointComputedInfo(
                new Cost(dijkstraMap.Result.CostOf(point)), new PointId(dijkstraMap.Result.DirectionOf(point)!.Value)));

        /// Returns all points with costs between `minCost` and `maxCost` (inclusive), sorted by cost.
        public static IEnumerable<PointId> GetAllPointsWithCostBetween(this Dijkstra dijkstraMap, 
            float minCost, float maxCost)
        {
            var settled = dijkstraMap.Result.Settled;
            var startIndex = settled.FindIndex(point => dijkstraMap.Result.CostOf(point) >= minCost);
            if (startIndex == -1)
                return []; // No points with cost >= minCost

            var endIndex = settled.FindLastIndex(point => dijkstraMap.Result.CostOf(point) <= maxCost);
            return endIndex < startIndex
                ? [] // No points within the specified range
                : settled.GetRange(startIndex, endIndex - startIndex + 1).Select(point => new PointId(point)).ToArray();
        }
    }
}