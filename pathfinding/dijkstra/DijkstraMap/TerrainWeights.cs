namespace DijkstraMap
{
    /// <summary>What a step weighs by the terrains it leaves and enters.</summary>
    internal readonly struct TerrainWeights(Dictionary<int, float>? weights)
    {
        /// <summary>1 for the default terrain; a terrain without a weight can't be left.</summary>
        public float OfOrigin(int terrain) => terrain == Terrain.Default.Value
            ? 1f
            : weights?.TryGetValue(terrain, out var weight) is true ? weight : float.PositiveInfinity;

        /// <summary>1 for a terrain without a weight.</summary>
        public float OfDestination(int terrain) => weights?.TryGetValue(terrain, out var weight) is true ? weight : 1f;
    }
}
