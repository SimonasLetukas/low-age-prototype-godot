namespace LowAgeCore;

/// <summary>
/// <para>
/// The locks of closing paths (<see cref="Ascendable.Opened"/>, decided): who stands on the path's owner decides it, on
/// any of its tiles at any level (its high ground and the path; the low ground there is the owner itself). Only units
/// of the owner's enemies there: it opens; only units of the owner's side: it locks again; both, or nobody: it stays as
/// it is. An occupying doodad standing for a unit (<see cref="Entity.AimedAt"/>) counts as that unit, one
/// standing in as a unit as one.
/// </para>
/// <para>
/// Looked at once every applied event is over (<see cref="Game.Apply"/>), on every peer in the same order (by the
/// owners' instance ids), also while a save loads, never in a dry run; so a lock is the same on every peer and in a
/// continued game without an event of its own.
/// </para>
/// </summary>
public sealed class Locks(GameWorld world)
{
    /// <summary>Opens or locks again each closing path by who stands on its owner now.</summary>
    public void Update()
    {
        if (world.Map is not { } map)
            return;

        var closing = world.Entities.All
            .Where(entity => entity.Lifecycle.State is EntityLifecycleState.Placed or EntityLifecycleState.Completed
                             && entity.Lifecycle.IsBeingDestroyed is false)
            .OrderBy(entity => entity.InstanceId)
            .SelectMany(entity => entity.Behaviours.OfType<Ascendable>())
            .Where(ascendable => ascendable.Blueprint.ClosingEnabled)
            .ToList();

        foreach (var ascendable in closing)
        {
            var owner = ascendable.Owner;
            var standing = owner.OccupyingPositions
                .Select(position => map.Grid.GetTile(position, true))
                .OfType<Tile>()
                .SelectMany(tile => tile.GetOccupants())
                .Select(occupant => occupant.AimedAt)
                .Where(occupant => occupant.CountsAsUnit)
                .Distinct()
                .ToList();
            if (standing.Count == 0)
                continue;

            var enemies = standing.Count(unit => unit.Player.Team.IsAllyTo(owner.Player.Team) is false);
            if (enemies == standing.Count)
                ascendable.SetOpened(true);
            else if (enemies == 0)
                ascendable.SetOpened(false);
        }
    }
}
