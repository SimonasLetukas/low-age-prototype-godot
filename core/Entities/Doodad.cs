using LowAgeCommon;

namespace LowAgeCore;

/// <summary>
/// Scenery an effect created on the map (e.g. a puddle). It covers low ground tiles without occupying them
/// (<see cref="Tile.GetDoodads"/>), so it blocks no moving, standing, placing or targeting. No actor: it has no stats,
/// doesn't act and can't be targeted by attacks or abilities.
/// </summary>
public class Doodad : Entity, IClassFromBlueprint<Data.Doodad>
{
    public new Data.Doodad Blueprint { get; }

    public Doodad(Data.Doodad blueprint, Player player, Guid instanceId) : base(blueprint, player, instanceId)
    {
        Blueprint = blueprint;
        Size = SizeOf(blueprint);
    }

    /// <summary>The positions a new doodad covers, with the given one in its centre.</summary>
    public static Area AreaAround(Vector2Int centre, Data.Doodad blueprint)
    {
        var size = SizeOf(blueprint);
        return new Area(new Vector2Int(centre.X - size.X / 2, centre.Y - size.Y / 2), size);
    }

    /// <summary>
    /// Whether doodads of two players can be created on one tile: not when either must be the only one there, and those
    /// of allies (or one player) only when both allow it.
    /// </summary>
    public static bool CanShareTile(Data.Doodad one, Data.Doodad other, bool areAllied)
        => one.OnlyOneCanExist is false && other.OnlyOneCanExist is false
                                        && (areAllied is false || (one.AlliesCanStack && other.AlliesCanStack));

    /// <inheritdoc/>
    public override ValidationResult CanBeTargetedBy(Entity source, bool allowSameTeamCombat) => CannotBeTargeted;

    public static ValidationResult CannotBeTargeted => ValidationResult.Invalid("This cannot be targeted.");

    private static Vector2Int SizeOf(Data.Doodad blueprint) => Vector2Int.One * blueprint.Size;
}
