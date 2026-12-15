using System;
using System.Collections.Generic;
using System.Linq;

public static class TargetableExtensions
{
    /// <summary>
    /// The core target an entity node or tile instance is a view of.
    /// </summary>
    public static ITarget ToCore(this ITargetable target) => target switch
    {
        EntityNode entity => entity.Entity,
        Tiles.TileInstance tile => tile.Tile,
        _ => throw new ArgumentOutOfRangeException(nameof(target), target, "Unknown target type.")
    };

    public static IList<ITarget> ToCore(this IEnumerable<ITargetable> targets) => targets.Select(ToCore).ToList();
}
