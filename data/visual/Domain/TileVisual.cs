namespace LowAgeVisualData;

/// <summary>The visuals of a terrain tile.</summary>
/// <param name="Id">The tile drawn.</param>
/// <param name="Look">How it is drawn.</param>
public sealed record TileVisual(TileId Id, TileLook Look);
