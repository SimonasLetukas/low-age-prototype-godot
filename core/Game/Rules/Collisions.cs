namespace LowAgeCore;

/// <summary>
/// <para>
/// What doodads do to the entities on them: the search effect of a doodad (<see cref="Data.Doodad.OnCollisionEffect"/>)
/// runs around it, on the entities its collision filters accept, as its trigger flags say:
/// <see cref="SearchTriggerFlag.AppliedOnEnter"/> on those that came onto it (moved, dragged, teleported or placed
/// there) and on those whose move passed over it without stopping there, <see cref="SearchTriggerFlag.AppliedOnLanding"/>
/// on those the doodad landed or grew on, <see cref="SearchTriggerFlag.AppliedOnActionStart"/> on an actor starting an
/// action on it (once the durations ending with that start are over) and
/// <see cref="SearchTriggerFlag.AppliedOnEveryAction"/> on everyone there after each action. Other flags aren't
/// implemented for doodads.
/// </para>
/// <para>
/// A unit's move and the move of what it dragged along (<see cref="Unit.Dragging"/>) are one move: each doodad runs its
/// search once on all they brought onto or over it (so an actor is damaged once, also through a doodad sharing damage
/// with it). A move is made in parts, each ending where the unit or what it drags enters a doodad acting on whoever
/// enters it (<see cref="ActingOnEntering"/>, see <see cref="Movement.Apply"/>), so a unit such a doodad destroys is
/// destroyed where it entered it; over the parts of one move (<see cref="BeginMove"/>) each doodad still acts once on
/// each entity, and each of its damage effects hurts each actor once, as if the move were made at once. Unlike a passive's, these effects run on every peer right away, while the event causing them applies.
/// They continue the chain that created the doodad. After an action they run once every duration that ended with it
/// is over, so what ended with a unit's action is applied anew when it still stands there, and before vision is seen
/// anew.
/// </para>
/// </summary>
public sealed class Collisions
{
    private readonly GameWorld _world;

    /// <summary>The entities on each doodad when it was last looked at.</summary>
    private readonly Dictionary<Doodad, HashSet<Entity>> _onDoodads = [];

    /// <summary>
    /// While a move is made in parts: what each doodad acted on during it, and the actors each of its effects damaged;
    /// none otherwise.
    /// </summary>
    private Dictionary<Doodad, (HashSet<Entity> ActedOn, Dictionary<EffectId, HashSet<Actor>> Damaged)>? _inMove;

    public Collisions(GameWorld world)
    {
        _world = world;
        world.Entities.EntityPlaced += OnEntityPlaced;
        world.Entities.UnitMoved += OnUnitMoved;
        world.Entities.DoodadResized += OnDoodadResized;
        world.Entities.EntityDestroyed += OnEntityDestroyed;
        world.Turns.AfterActionStarted += OnAfterActionStarted;
        world.Turns.AfterActionEnded += OnAfterActionEnded;
    }

    /// <summary>A move in parts starts: until it ends, each doodad acts once on each entity entering it.</summary>
    public void BeginMove() => _inMove = [];

    public void EndMove() => _inMove = null;

    /// <summary>
    /// The doodads that would act on the entity entering these tiles (their search applies on entering and would find it
    /// there, their collision filters accept it).
    /// </summary>
    public IReadOnlySet<Doodad> ActingOnEntering(Entity entity, IReadOnlyCollection<Tile> tiles)
    {
        var acting = new HashSet<Doodad>();
        foreach (var doodad in ByInstanceId())
        {
            if (IsInPlay(doodad) is false || SearchOf(doodad) is not { } search
                || search.TriggerFlags.Contains(SearchTriggerFlag.AppliedOnEnter) is false
                || search.WouldFind(entity, tiles) is false
                || FilterEvaluator.Apply([entity], doodad.Blueprint.CollisionFilters, FilterContextOf(doodad)).Any() is false)
                continue;

            acting.Add(doodad);
        }

        return acting;
    }

    /// <summary>
    /// An entity other than a unit was pushed over these tiles (a unit's push is a move of the unit): it entered the
    /// doodads it came onto or passed over.
    /// </summary>
    public void Pushed(Entity entity, IReadOnlyList<Tile> passed) => CollideAll(afterAction: false, [new Move(entity,
        passed.SelectMany(tile => _world.RequiredMap.Grid.GetFootprint(tile, entity.Size)).Distinct().ToList())]);

    /// <summary>
    /// The collision searches of the doodads acting on the entity entering the tiles (<see cref="ActingOnEntering"/>), by
    /// instance id, each ready to run on it (e.g. in a dry run).
    /// </summary>
    public IList<Search> SearchesOnEntering(Entity entity, IReadOnlyCollection<Tile> tiles) 
        => ActingOnEntering(entity, tiles).OrderBy(doodad => doodad.InstanceId)
            .Select(SearchOf).OfType<Search>().ToList();

    /// <summary>A move: an entity that moved, over these tiles.</summary>
    private readonly record struct Move(Entity Entity, IReadOnlyList<Tile> Passed);

    private void OnEntityPlaced(Entity entity) => CollideAll(afterAction: false, [], entity as Doodad);

    /// <summary>
    /// The unit moved over the tiles it passed; what it dragged, over its footprint at each of its steps.
    /// </summary>
    private void OnUnitMoved(Unit unit, float movementSpent, IReadOnlyList<Tile> passed)
        => CollideAll(afterAction: false, unit.Dragging is var (dragged, draggedOver)
            ? [new Move(unit, passed), new Move(dragged, draggedOver
                .SelectMany(tile => _world.RequiredMap.Grid.GetFootprint(tile, dragged.Size)).Distinct().ToList())]
            : [new Move(unit, passed)]);

    private void OnAfterActionEnded(Actor actor) => CollideAll(afterAction: true, []);

    /// <summary>The actor starting an action: the doodads it stands on that apply on an action start run on it.</summary>
    private void OnAfterActionStarted(Actor actor)
    {
        foreach (var doodad in ByInstanceId())
        {
            if (IsInPlay(doodad) is false || SearchOf(doodad) is not { } search
                || search.TriggerFlags.Contains(SearchTriggerFlag.AppliedOnActionStart) is false
                || Colliding(doodad, search).Contains(actor) is false)
                continue;

            if (search.Validate().IsValid)
                search.ExecuteOn([actor]);
        }
    }

    /// <summary>The doodad covers its new tiles, then collides with who is on them (it grew on them).</summary>
    private void OnDoodadResized(Doodad doodad, LowAgeCommon.Area previous)
    {
        var map = _world.RequiredMap;
        var view = _world.RequiredMapView;
        var left = map.Grid.UpdateDoodad(doodad, previous);
        if (left.Count > 0)
            view.HideOccupation(doodad, left);
        view.ShowOccupation(doodad, map.Grid.GetOccupiedTiles(doodad));

        Collide(doodad, afterAction: false, [], landed: true);
    }

    private void OnEntityDestroyed(Entity entity, Entity? source, bool triggersOnDeathBehaviours)
    {
        if (entity is Doodad doodad)
            _onDoodads.Remove(doodad);
    }

    /// <param name="landed">A doodad just placed: who it is on, it landed on.</param>
    private void CollideAll(bool afterAction, IReadOnlyList<Move> moves, Doodad? landed = null)
    {
        foreach (var doodad in ByInstanceId())
            Collide(doodad, afterAction, moves, doodad.Equals(landed));
    }

    /// <summary>By instance id: an order every peer shares (the registry's isn't, it holds a peer's own plans).</summary>
    private List<Doodad> ByInstanceId() 
        => _world.Entities.All.OfType<Doodad>().OrderBy(doodad => doodad.InstanceId).ToList();

    private static bool IsInPlay(Doodad doodad) 
        => doodad.Lifecycle.State is EntityLifecycleState.Placed or EntityLifecycleState.Completed
           && doodad.Lifecycle.IsBeingDestroyed is false;

    /// <param name="moves">Entities that just moved, over these tiles: they entered the doodad if they passed over
    /// it.</param>
    /// <param name="landed">Whether the doodad itself just landed or grew where it is.</param>
    private void Collide(Doodad doodad, bool afterAction, IReadOnlyList<Move> moves, bool landed)
    {
        if (IsInPlay(doodad) is false || SearchOf(doodad) is not { } search)
            return;

        var colliding = Colliding(doodad, search);
        var context = FilterContextOf(doodad);
        var passedOver = moves
            .Where(move => colliding.Contains(move.Entity) is false && search.WouldFind(move.Entity, move.Passed))
            .SelectMany(move => FilterEvaluator.Apply([move.Entity], doodad.Blueprint.CollisionFilters, context)
                .OfType<Entity>());
        var newlyOn = colliding.Concat(passedOver)
            .Where(entity => _onDoodads.GetValueOrDefault(doodad)?.Contains(entity) is not true)
            .Distinct()
            .ToList();
        _onDoodads[doodad] = colliding.ToHashSet();

        var flags = search.TriggerFlags;
        var affected = afterAction && flags.Contains(SearchTriggerFlag.AppliedOnEveryAction)
            ? colliding
            : flags.Contains(landed ? SearchTriggerFlag.AppliedOnLanding : SearchTriggerFlag.AppliedOnEnter)
                ? newlyOn
                : [];
        Dictionary<EffectId, HashSet<Actor>>? damaged = null;
        if (afterAction is false && landed is false && moves.Count > 0 && _inMove is { } inMove)
        {
            if (inMove.TryGetValue(doodad, out var before) is false)
                inMove[doodad] = before = ([], []);
            affected = affected.Where(entity => before.ActedOn.Contains(entity) is false).ToList();
            before.ActedOn.UnionWith(affected);
            damaged = before.Damaged;
        }

        if (affected.Count > 0 && search.Validate().IsValid)
            search.ExecuteOn(affected, damaged);
    }

    /// <summary>The entities on the doodad its collision filters accept.</summary>
    private static List<Entity> Colliding(Doodad doodad, Search search) => FilterEvaluator
        .Apply(search.FoundTargets, doodad.Blueprint.CollisionFilters, FilterContextOf(doodad))
        .OfType<Entity>().ToList();

    private static FilterContext FilterContextOf(Doodad doodad) => new()
    {
        Initiator = doodad, InitiatorPlayer = doodad.Player, Chain = new AppliedEffectChain(doodad.CreatedBy!)
    };

    private static Search? SearchOf(Doodad doodad)
        => doodad is { Blueprint.OnCollisionEffect: { } effectId, CreatedBy: { } createdBy }
            ? new EffectChain(createdBy, effectId, [doodad], doodad.Player, doodad).Last as Search
            : null;
}
