using LowAgeCommon;

namespace LowAgeCore;

/// <summary>
/// A destroyed entity first drops the units off the high ground it provided (with fall damage), then leaves its
/// tiles; a destroyed actor leaves the turn flow. Runs first when an entity is destroyed (behaviours and the entity
/// leave the game afterwards, see <see cref="Entity.Destroy"/>).
/// </summary>
public sealed class Destruction
{
    private readonly GameWorld _world;

    public Destruction(GameWorld world)
    {
        _world = world;
        world.Entities.EntityDestroyed += OnEntityDestroyed;
    }

    private void OnEntityDestroyed(Entity entity, Entity? source, bool triggersOnDeathBehaviours)
    {
        if (_world.Map is { } map && _world.MapView is { } view)
        {
            if (entity.ProvidesHighGround)
                DropToLowGround(entity.OccupyingPositions, map, view);

            view.HideOccupation(entity, map.RemoveOccupation(entity));
        }

        if (entity is Actor actor)
            _world.Turns.OnActorDestroyed(actor);
    }

    /// <summary>
    /// The entities on the high ground at these positions leave their tiles and occupy (or cover) the tiles below,
    /// unless the fall destroyed them: units and doodads on high ground drop to low ground; a larger unit on the low
    /// ground standing partly on it doesn't fall. The fall is an area's hit on each one that fell
    /// (<see cref="Entity.HitReaches"/>): each actor it reaches takes its own fall damage once, also through a tether
    /// sharing damage with one that fell (e.g. a doodad standing for an actor), as the tether says for an area.
    /// </summary>
    private static void DropToLowGround(IList<Vector2Int> positions, GameMap map, IMapView view)
    {
        var dropped = new HashSet<Entity>();
        foreach (var position in positions)
        {
            if (map.Grid.GetTile(position, true) is not { } highGroundTile)
                continue;

            foreach (var occupant in highGroundTile.GetOccupants())
                dropped.Add(occupant);
            foreach (var doodad in highGroundTile.GetDoodads())
                dropped.Add(doodad);
        }

        foreach (var entity in dropped)
            view.HideOccupation(entity, map.RemoveOccupation(entity));

        var fell = new List<Entity>();
        foreach (var entity in dropped)
        {
            if (entity is Unit { IsOnHighGround: true } unit)
                unit.DropToLowGround();
            else if (entity is Doodad { IsOnHighGround: true } doodad)
                doodad.DropToLowGround();
            else
                continue;

            fell.Add(entity);
            view.ShowDroppedToLowGround(entity);
        }

        var fallReached = new HashSet<Actor>();
        var hurt = fell.SelectMany(entity => entity.HitReaches(fallReached)).ToList();
        foreach (var actor in hurt.Where(actor => actor.Lifecycle.IsBeingDestroyed is false))
            actor.TakeFallDamage();

        foreach (var entity in dropped.Where(entity => entity.Lifecycle.IsBeingDestroyed is false))
            view.ShowOccupation(entity, map.AddOccupation(entity, positions));
    }
}
