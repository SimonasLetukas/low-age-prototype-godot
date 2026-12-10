using System.Collections.Generic;
using System.Linq;

namespace LowAgeCore;

public static class PlacementRules
{
    /// <summary>
    /// General placement rules for an entity covering the given (highest) tiles: all tiles exist, at least one is
    /// visible to the player (when vision is required), at least one can be targeted (when target tiles are required),
    /// and no unit stands on them. Blueprint-specific placement validators come on top.
    /// </summary>
    public static bool IsGenerallyValid(IList<Tile?> tiles, Player player, bool requiresTargetTiles,
        bool requiresVision)
    {
        if (tiles.Any(tile => tile is null))
            return false;

        if (requiresVision && tiles.Any(tile => tile!.IsVisibleTo(player)) is false)
            return false;

        if (requiresTargetTiles && tiles.All(tile => tile!.TargetType is TargetType.None))
            return false;

        if (tiles.Any(tile => tile!.IsOccupiedBy<Unit>()))
            return false;

        return true;
    }
}
