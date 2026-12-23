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
    /// unless the fall destroyed them: units on high ground drop to low ground (taking fall damage), doodads there drop
    /// with them (one sharing damage with an actor hurts that actor by its fall, unless the actor fell too); a larger
    /// unit on the low ground standing partly on it doesn't fall.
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

        var fell = dropped.OfType<Unit>().Where(unit => unit.IsOnHighGround).ToHashSet<Entity>();
        foreach (var entity in dropped)
        {
            if (entity is Unit { IsOnHighGround: true } unit)
            {
                unit.DropToLowGround();
                view.ShowDroppedToLowGround(entity);
            }

            if (entity is Doodad { IsOnHighGround: true } doodad)
            {
                var takesDamageAs = doodad.TakesDamageAs;
                doodad.DropToLowGround();
                if (takesDamageAs is not null && fell.Contains(takesDamageAs) is false
                                              && takesDamageAs.Lifecycle.IsBeingDestroyed is false)
                    takesDamageAs.TakeFallDamage();
                view.ShowDroppedToLowGround(entity);
            }

            if (entity.Lifecycle.IsBeingDestroyed)
                continue;

            view.ShowOccupation(entity, map.AddOccupation(entity, positions));
        }
    }
}
