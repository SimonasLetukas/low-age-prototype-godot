using System.Collections.Generic;
using System.Linq;
using LowAgeCommon;

/// <summary>
/// How a preview sits on its tile: like every selection bigger than one tile, with its first layer's top-most tile on
/// it, and the other layers keeping their place to the first.
/// </summary>
public static class PreviewAnchoring
{
    /// <summary>
    /// The tile drawn highest on the screen (the smallest sum of coordinates), the leftmost of those.
    /// </summary>
    public static Vector2Int TopMost(IEnumerable<Vector2Int> positions)
        => positions.MinBy(position => (position.X + position.Y, position.X - position.Y));

    /// <summary>
    /// Where a preview's areas are computed around so that its first layer's top-most tile is on the anchor.
    /// </summary>
    /// <param name="anchor">The tile the preview sits on.</param>
    /// <param name="probe">A centre the first layer was computed around, where the map's edges don't cut it.</param>
    /// <param name="firstAroundProbe">
    /// The first layer's positions around the probe (none: the anchor is the centre).
    /// </param>
    public static Vector2Int Centre(Vector2Int anchor, Vector2Int probe, IList<Vector2Int> firstAroundProbe)
        => firstAroundProbe.Count == 0 ? anchor : anchor + probe - TopMost(firstAroundProbe);
}
