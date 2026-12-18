namespace LowAgeVisualData;

/// <summary>One tile of a tile look's image.</summary>
/// <param name="Column">Its column in the image, counted in tiles from the left.</param>
/// <param name="Row">Its row in the image, counted in tiles from the top.</param>
/// <param name="Connections">The neighbours it is shown for.</param>
/// <param name="Weight">How often it is chosen among the tiles with the same connections.</param>
public sealed record LookTile(int Column, int Row, TileConnections Connections, float Weight);
