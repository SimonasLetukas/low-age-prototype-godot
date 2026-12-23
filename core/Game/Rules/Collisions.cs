namespace LowAgeCore;

/// <summary>
/// <para>
/// What doodads do to the entities on them: the search effect of a doodad (<see cref="Data.Doodad.OnCollisionEffect"/>)
/// runs around it, on the entities its collision filters accept, as its trigger flags say:
/// <see cref="SearchTriggerFlag.AppliedOnEnter"/> on those that came onto it (moved, teleported or placed there, or the
/// doodad landed or grew on them) and on units whose move passed over it without stopping there,
/// <see cref="SearchTriggerFlag.AppliedOnEveryAction"/> on everyone there after each action. Other flags aren't
/// implemented (no doodad has them).
/// </para>
/// <para>
/// Unlike a passive's, these effects run on every peer right away, while the event causing them applies. They continue
/// the chain that created the doodad. After an action they run once every duration that ended with it is over, so what
/// ended with a unit's action is applied anew when it still stands there, and before vision is seen anew.
/// </para>
/// </summary>
public sealed class Collisions
{
    private readonly GameWorld _world;

    /// <summary>The entities on each doodad when it was last looked at.</summary>
    private readonly Dictionary<Doodad, HashSet<Entity>> _onDoodads = [];

    public Collisions(GameWorld world)
    {
        _world = world;
        world.Entities.EntityPlaced += OnEntityPlaced;
        world.Entities.UnitMoved += OnUnitMoved;
        world.Entities.DoodadResized += OnDoodadResized;
        world.Entities.EntityDestroyed += OnEntityDestroyed;
        world.Turns.AfterActionEnded += OnAfterActionEnded;
    }

    private void OnEntityPlaced(Entity entity) => CollideAll(afterAction: false);

    private void OnUnitMoved(Unit unit, float movementSpent, IReadOnlyList<Tile> passed)
        => CollideAll(afterAction: false, (unit, passed));

    private void OnAfterActionEnded(Actor actor) => CollideAll(afterAction: true);

    /// <summary>The doodad covers its new tiles, then collides with who is on them.</summary>
    private void OnDoodadResized(Doodad doodad, LowAgeCommon.Area previous)
    {
        var map = _world.RequiredMap;
        var view = _world.RequiredMapView;
        var left = map.Grid.UpdateDoodad(doodad, previous);
        if (left.Count > 0)
            view.HideOccupation(doodad, left);
        view.ShowOccupation(doodad, map.Grid.GetOccupiedTiles(doodad));

        Collide(doodad, afterAction: false);
    }

    private void OnEntityDestroyed(Entity entity, Entity? source, bool triggersOnDeathBehaviours)
    {
        if (entity is Doodad doodad)
            _onDoodads.Remove(doodad);
    }

    /// <summary>By instance id: an order every peer shares (the registry's isn't, it holds a peer's own plans).</summary>
    private void CollideAll(bool afterAction, (Unit Unit, IReadOnlyList<Tile> Passed)? move = null)
    {
        foreach (var doodad in _world.Entities.All.OfType<Doodad>().OrderBy(doodad => doodad.InstanceId).ToList())
            Collide(doodad, afterAction, move);
    }

    /// <param name="move">A unit that just moved, over these tiles: it entered the doodad if it passed over it.</param>
    private void Collide(Doodad doodad, bool afterAction, (Unit Unit, IReadOnlyList<Tile> Passed)? move = null)
    {
        if (doodad.Lifecycle.State is not (EntityLifecycleState.Placed or EntityLifecycleState.Completed)
            || doodad.Lifecycle.IsBeingDestroyed || SearchOf(doodad) is not { } search)
            return;

        var context = new FilterContext
        {
            Initiator = doodad, InitiatorPlayer = doodad.Player, Chain = new AppliedEffectChain(doodad.CreatedBy!)
        };
        var colliding = FilterEvaluator.Apply(search.FoundTargets, doodad.Blueprint.CollisionFilters, context)
            .OfType<Entity>().ToList();
        var passedOver = move is var (unit, passed) && colliding.Contains(unit) is false
                                                    && search.WouldFind(unit, passed)
            ? FilterEvaluator.Apply([unit], doodad.Blueprint.CollisionFilters, context).OfType<Entity>()
            : [];
        var entered = colliding.Concat(passedOver)
            .Where(entity => _onDoodads.GetValueOrDefault(doodad)?.Contains(entity) is not true)
            .ToList();
        _onDoodads[doodad] = colliding.ToHashSet();

        var affected = afterAction && search.TriggerFlags.Contains(SearchTriggerFlag.AppliedOnEveryAction)
            ? colliding
            : search.TriggerFlags.Contains(SearchTriggerFlag.AppliedOnEnter)
                ? entered
                : [];
        if (affected.Count > 0 && search.Validate().IsValid)
            search.ExecuteOn(affected);
    }

    private static Search? SearchOf(Doodad doodad)
        => doodad is { Blueprint.OnCollisionEffect: { } effectId, CreatedBy: { } createdBy }
            ? new EffectChain(createdBy, effectId, [doodad], doodad.Player, doodad).Last as Search
            : null;
}
