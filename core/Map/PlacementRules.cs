using System.Collections.Generic;
using System.Linq;

namespace LowAgeCore;

public static class PlacementRules
{
    /// <summary>
    /// General placement rules for an entity covering the given (highest) tiles: all tiles exist, at least one is
    /// visible to the player (when vision is required), at least one is in the placement area (when there is one), no
    /// unit (nor what the rules take as one) stands on them and none is reserved for an entity coming there.
    /// Blueprint-specific placement validators come on top.
    /// </summary>
    /// <param name="isInPlacementArea">Whether a tile is in the placement area; null when there is no area to stay
    /// in.</param>
    public static bool IsGenerallyValid(IList<Tile?> tiles, Player player, Func<Tile, bool>? isInPlacementArea,
        bool requiresVision)
    {
        if (tiles.Any(tile => tile is null))
            return false;

        if (requiresVision && tiles.Any(tile => tile!.IsVisibleTo(player)) is false)
            return false;

        if (isInPlacementArea is not null && tiles.Any(tile => isInPlacementArea(tile!)) is false)
            return false;

        if (tiles.Any(tile => tile!.IsOccupiedByUnit() || tile.Reservation is not null))
            return false;

        return true;
    }

    /// <summary>
    /// Whether the entity can be placed on the given (highest) tiles: the general rules, then the placement
    /// validators of its buildables (on the existing tiles; an entity condition looks at the entities on them, a mask
    /// condition at the masks of the entity's side).
    /// </summary>
    /// <param name="entitiesOn">The entities on a tile (see <see cref="TileGrid.EntitiesOn"/>).</param>
    public static bool IsValid(Entity entity, IList<Tile?> tiles, Func<Tile, bool>? isInPlacementArea, 
        bool requiresVision, IResourceService resources, IResearchService research, Blueprint content,
        Func<Tile, IEnumerable<Entity>> entitiesOn)
        => IsGenerallyValid(tiles, entity.Player, isInPlacementArea, requiresVision)
           && entity.Behaviours
               .Select(behaviour => behaviour.Blueprint)
               .OfType<Data.Buildable>()
               .All(buildable => ValidationHandler
                   .Validate(buildable.PlacementValidators, resources, research, content)
                   .With(entity.Player)
                   .With(tiles.OfType<Tile>())
                   .WithEntitiesOn(entitiesOn)
                   .Handle()
                   .IsValid);
}
