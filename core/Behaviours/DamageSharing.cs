namespace LowAgeCore;

/// <summary>
/// Whom a hit on an entity hurts through the tethers sharing damage (<see cref="Data.Tether.SharedDamage"/>): the entity
/// itself first, if it can be hurt (<see cref="Entity.Vitals"/>; one that can't is hurt only through its tethers, e.g. a doodad standing for an actor),
/// then those the tethers reach from it, both ways and on along a chain (from a tether's owner to its source, then
/// from a source to the owners of its tethers by instance id), each once: nothing comes back. Each takes the hit as if
/// hit itself (its armour, attributes, interceptions, shields), in that order, all decided before the first is hurt,
/// so the first one's death doesn't spare the next (decided); other on-hit effects stay on the one hit.
/// </summary>
/// <remarks>
/// A hit of an area (<see cref="Data.Damage.AreaOfEffect"/>, an area's lingering effect, a fall) passes a tether as the
/// tether's <see cref="Data.Tether.SharesAreaOfEffect"/> says, against the record of the actors the area has reached so
/// far (which it adds to): <see cref="Data.AreaOfEffectSharing.Never"/> not at all,
/// <see cref="Data.AreaOfEffectSharing.WhenMissed"/> only to an actor the area hasn't reached (so an area reaching both
/// hurts each once), <see cref="Data.AreaOfEffectSharing.Always"/> to anyone. An actor the area already reached is
/// skipped, with what its tethers would share.
/// </remarks>
public static class DamageSharing
{
    /// <param name="hit">The entity the hit landed on.</param>
    /// <param name="inGame">The entities in the game (their tethers to the entity count too).</param>
    /// <param name="areaReached">For a hit of an area, the actors it has reached so far; none for a single hit.</param>
    public static IReadOnlyList<Entity> Reached(Entity hit, IEnumerable<Entity> inGame, ISet<Entity>? areaReached)
    {
        var reached = new List<Entity>();
        if (hit.Vitals is not null)
        {
            if (areaReached is not null && areaReached.Add(hit) is false)
                return reached;
            reached.Add(hit);
        }

        var tethers = SharingTethers(hit, inGame);
        var visited = new HashSet<Entity> { hit };
        var frontier = new Queue<Entity>([hit]);
        while (frontier.TryDequeue(out var entity))
        {
            foreach (var (tether, other) in Neighbours(entity, tethers))
            {
                if (visited.Contains(other) || Passes(tether, other, areaReached) is false)
                    continue;

                visited.Add(other);
                if (other.Vitals is not null)
                    reached.Add(other);
                frontier.Enqueue(other);
            }
        }

        return reached;
    }

    /// <summary>Whether the tether shares damage now: it does, it isn't ending, and both its ends are in the game.</summary>
    public static bool Shares(Tether tether) => tether is { Blueprint.SharedDamage: true, IsBeingDestroyed: false }
                                                && tether.Source is { Lifecycle.IsBeingDestroyed: false }
                                                && tether.Owner.Lifecycle.IsBeingDestroyed is false;

    private static bool Passes(Tether tether, Entity other, ISet<Entity>? areaReached)
    {
        if (areaReached is null)
            return true;

        var sharing = tether.Blueprint.SharesAreaOfEffect;
        if (sharing.Equals(Data.AreaOfEffectSharing.Never))
            return false;

        return sharing.Equals(Data.AreaOfEffectSharing.Always) || other.Vitals is null || areaReached.Add(other);
    }

    private static List<Tether> SharingTethers(Entity hit, IEnumerable<Entity> inGame) => inGame
        .Append(hit)
        .Distinct()
        .SelectMany(entity => entity.Behaviours.OfType<Tether>())
        .Where(Shares)
        .ToList();

    private static IEnumerable<(Tether Tether, Entity Other)> Neighbours(Entity entity, List<Tether> tethers)
    {
        foreach (var tether in tethers.Where(tether => tether.Owner.Equals(entity)))
            yield return (tether, tether.Source!);

        foreach (var tether in tethers.Where(tether => entity.Equals(tether.Source))
                     .OrderBy(tether => tether.Owner.InstanceId))
            yield return (tether, tether.Owner);
    }
}
