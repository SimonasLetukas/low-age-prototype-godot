using LowAgeCommon;

namespace LowAgeCore;

/// <summary>
/// Where a player's starting entities go: as close to their starting area's edge away from the map's centre as
/// possible (farthest from the map centre first, then closest to the area's centre), facing the map's centre; an
/// entity that does not fit is tried on growing rings around its seed position, so it may reach past the area
/// (decided).
/// </summary>
public static class StartingPlacement
{
    /// <summary>How many rings around its seed position an entity that does not fit is tried on.</summary>
    public const int MaxPlacementRadius = 10;

    public static (float X, float Y) MapCenter(Vector2Int mapSize) => ((mapSize.X - 1) / 2f, (mapSize.Y - 1) / 2f);

    public static (float X, float Y) AreaCenter(Area area) => (area.Start.X + area.Size.X * 0.5f,
        area.Start.Y + area.Size.Y * 0.5f);

    /// <summary>The rotation facing from the starting area's centre towards the map's centre.</summary>
    public static IsometricRotation Facing((float X, float Y) mapCenter, (float X, float Y) areaCenter)
    {
        var x = mapCenter.X - areaCenter.X;
        var y = mapCenter.Y - areaCenter.Y;

        if (Math.Abs(x) > Math.Abs(y))
            return x > 0 ? IsometricRotation.BottomRight : IsometricRotation.TopLeft;

        return y > 0 ? IsometricRotation.BottomLeft : IsometricRotation.TopRight;
    }

    /// <summary>
    /// The positions farthest from the map's centre first, then closest to the starting area's centre, then by x
    /// and y.
    /// </summary>
    public static List<Vector2Int> OrderedFarthestFromMapCenter(IEnumerable<Vector2Int> positions,
        (float X, float Y) mapCenter, (float X, float Y) areaCenter) => positions
        .OrderByDescending(p => DistanceSquared(p, mapCenter))
        .ThenBy(p => DistanceSquared(p, areaCenter))
        .ThenBy(p => p.X)
        .ThenBy(p => p.Y)
        .ToList();

    private static float DistanceSquared(Vector2Int position, (float X, float Y) to)
    {
        float x = position.X;
        float y = position.Y;
        return (x - to.X) * (x - to.X) + (y - to.Y) * (y - to.Y);
    }
}
