using LowAgeCommon;

namespace LowAgeCore;

/// <summary>
/// A destroyed entity first drops the units off the high ground it provided (with fall damage), then leaves its tiles,
/// and what isn't finished inside a structure goes with it; a destroyed actor leaves the turn flow. Runs first when an
/// entity is destroyed (behaviours and the entity leave the game afterwards, see <see cref="Entity.Destroy"/>).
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

        if (entity is Structure { Lifecycle.IsCompleted: true } structure)
            DestroyUnfinishedInside(structure, source);
    }

    /// <summary>
    /// What isn't completed yet and stands on nothing but the structure's walkable tiles (a unit in training) is inside
    /// it and is lost with it (decided), without its on-death behaviours: it was never born. A structure replaced by one
    /// that goes on with its work (<see cref="Ability.WorkIsTakenOver"/>) leaves it what it could build. One only being
    /// placed or built holds nothing: its player's peer alone destroys it when its placement is cancelled.
    /// </summary>
    private void DestroyUnfinishedInside(Structure structure, Entity? source)
    {
        var walkable = structure.Footprint.WalkablePositionsAt(structure.PrimaryPosition).ToHashSet();
        if (walkable.Count == 0)
            return;

        var goingOn = structure.Abilities.OfType<Build>()
            .Where(build => build.WorkIsTakenOver)
            .SelectMany(build => build.Selection.Select(item => item.Name))
            .ToHashSet();
        foreach (var unfinished in _world.Entities.All
                     .Where(entity => entity.Lifecycle.State is EntityLifecycleState.Placed
                                      && goingOn.Contains(entity.Blueprint.Id) is false
                                      && entity.OccupyingPositions.All(walkable.Contains))
                     .ToList())
            unfinished.Destroy(source, triggersOnDeathBehaviours: false);
    }

    /// <summary>
    /// The entities on the high ground at these positions leave their tiles and take them again without it, unless
    /// the fall destroyed them. One with another high-ground tile left stays on high ground, unhurt (decided: an
    /// entity is on high ground while any of its tiles is, see <see cref="Entity.IsOnHighGround"/>): where its point
    /// was on the leaving high ground, its point is on the low ground below, which is where it stands, not a fall. One
    /// without falls to the low ground, a larger unit standing partly on it from the low ground too. The fall is an
    /// area's hit on each one that fell (<see cref="Entity.HitReaches"/>): each actor it reaches takes its own fall
    /// damage once, also through a tether sharing damage with one that fell (e.g. a doodad standing for an actor), as
    /// the tether says for an area.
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

        var keepsHighGround = dropped
            .Where(entity => map.Grid.GetOccupiedTiles(entity)
                .Any(tile => tile.IsHighGroundTile && positions.Contains(tile.Position) is false))
            .ToHashSet();
        foreach (var entity in dropped)
            view.HideOccupation(entity, map.RemoveOccupation(entity));

        var fell = new List<Entity>();
        foreach (var entity in dropped)
        {
            if (keepsHighGround.Contains(entity))
            {
                if (entity is Unit { IsPointOnHighGround: true } standing
                    && positions.Contains(standing.PrimaryPosition))
                    standing.DropToLowGround();
                continue;
            }

            if (entity is Unit unit)
                unit.DropToLowGround();
            else if (entity is Doodad doodad)
                doodad.DropToLowGround();

            fell.Add(entity);
            view.ShowDroppedToLowGround(entity);
        }

        var fallReached = new HashSet<Entity>();
        var hurt = fell.SelectMany(entity => entity.HitReaches(fallReached)).ToList();
        foreach (var entity in hurt.Where(entity => entity.Lifecycle.IsBeingDestroyed is false))
            if (entity.ActorBehind is { } by)
                entity.Vitals!.TakeFallDamage(by);

        foreach (var entity in dropped.Where(entity => entity.Lifecycle.IsBeingDestroyed is false))
            view.ShowOccupation(entity, map.AddOccupation(entity, positions));
    }
}
