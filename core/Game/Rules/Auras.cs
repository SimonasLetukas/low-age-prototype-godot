namespace LowAgeCore;

/// <summary>
/// Auras (passives whose periodic search acts on entering or leaving its area) act on a move as it happens: after each
/// part of a unit's move (with what it carried), before the doodads it entered act (<see cref="Collisions"/>), every
/// aura looks at who came into or left its area (<see cref="Passive.OnUnitMoved"/>). It runs on every peer while the
/// move applies, without a game event, so what an aura gives is there, or gone, when the move's collisions hurt.
/// </summary>
public sealed class Auras
{
    private readonly IReadOnlyDictionary<Passive, HashSet<Entity>> _trackedByPassive;

    /// <param name="trackedByPassive">The game's passives with a periodic search (see
    /// <see cref="Passive.RegisterTracking"/>).</param>
    public Auras(GameWorld world, IReadOnlyDictionary<Passive, HashSet<Entity>> trackedByPassive)
    {
        _trackedByPassive = trackedByPassive;
        world.Entities.UnitMoved += OnUnitMoved;
    }

    /// <summary>In an order every peer shares (by owner, then ability), each passive looks at the move.</summary>
    private void OnUnitMoved(Unit unit, float movementSpent, IReadOnlyList<Tile> passed)
    {
        foreach (var passive in _trackedByPassive.Keys
                     .OrderBy(passive => passive.Owner.InstanceId)
                     .ThenBy(passive => passive.Blueprint.Id.ToString(), StringComparer.Ordinal)
                     .ToList())
            passive.OnUnitMoved(unit);
    }
}
