namespace LowAgeVisualData;

/// <summary>Something drawn on the map's tiles, from an image of tiles in a standard arrangement.</summary>
/// <param name="Image">
/// The image of 16x8 tiles. The first centre tile is the plain one, shown everywhere when terrain isn't connected.
/// </param>
/// <param name="Layout">What the tiles of the image connect to.</param>
/// <param name="Centres">How many centre tiles the image has (for a layout with them).</param>
/// <param name="Weights">
/// How often each centre tile is chosen, compared with the others. Every tile has 1 when not given.
/// </param>
public sealed record TileLook(string Image, TileLayoutId Layout, int Centres = 1, IList<float>? Weights = null)
    : Look(Image);
