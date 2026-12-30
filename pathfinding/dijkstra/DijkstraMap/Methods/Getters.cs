namespace DijkstraMap.Methods
{
    public static class Getters
    {
        /// Gives the smallest PointId not yet used, starting search at `above` or `0` if null.
        public static PointId GetAvailableId(this Dijkstra dijkstraMap, PointId above = null)
        {
            var id = above ?? new PointId(0);
            while (dijkstraMap.HasPoint(id))
            {
                id = new PointId(id.Value + 1);
            }

            return id;
        }
        
        /// Returns true if `point` exists in the map.
        public static bool HasPoint(this Dijkstra dijkstraMap, PointId point) 
            => dijkstraMap.Store.Has(point.Value);

        /// Returns true if both `source` and `target` exist, and there's a connection from `source` to `target`.
        public static bool HasConnection(this Dijkstra dijkstraMap, PointId source, PointId target) 
            => dijkstraMap.HasConnection(source.Value, target.Value);

        /// <inheritdoc cref="HasConnection(Dijkstra, PointId, PointId)"/>
        public static bool HasConnection(this Dijkstra dijkstraMap, int source, int target)
            => dijkstraMap.Store.WeightOf(source, target) is not null;

        /// Returns the one-directional weight of the connection between `source` and `target`.
        public static float GetConnectionWeight(this Dijkstra dijkstraMap, PointId source, PointId target)
            => dijkstraMap.GetConnectionWeight(source.Value, target.Value);

        /// <inheritdoc cref="GetConnectionWeight(Dijkstra, PointId, PointId)"/>
        public static float GetConnectionWeight(this Dijkstra dijkstraMap, int source, int target)
            => dijkstraMap.Store.WeightOf(source, target)
               ?? throw new KeyNotFoundException($"{source} is not connected to {target}.");
        
        /// Gets the terrain type for the given point, or <see cref="Terrain.Default"/> if it doesn't exist.
        public static Terrain GetTerrainForPoint(this Dijkstra dijkstraMap, PointId id) 
            => new(dijkstraMap.Store.TerrainOf(id.Value, Terrain.Default.Value));

        /// Returns true if `point` exists and is disabled.
        public static bool IsPointDisabled(this Dijkstra dijkstraMap, PointId point) 
            => dijkstraMap.DisabledPoints.Contains(point.Value);

        /// Returns an iterator over the components of the shortest path from the given point.
        public static IEnumerable<PointId> GetShortestPathFromPoint(this Dijkstra dijkstraMap, PointId point) 
            => new ShortestPathIterator(dijkstraMap, point);

        private class ShortestPathIterator(Dijkstra map, PointId startPoint) : IEnumerable<PointId>
        {
            private PointId? _nextPoint = map.GetDirectionAtPoint(startPoint);

            public IEnumerator<PointId> GetEnumerator()
            {
                while (_nextPoint != null)
                {
                    var currentPoint = _nextPoint;
                    _nextPoint = map.GetDirectionAtPoint(currentPoint);

                    // Stop if next point loops back to itself
                    if (_nextPoint is not null && _nextPoint.Equals(currentPoint))
                        _nextPoint = null;

                    yield return currentPoint;
                }
            }

            System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
        }
    }
}