namespace LowAgeCore;

/// <summary>
/// <para>
/// What lasting areas do to the entities in them: each <see cref="HighGround"/>'s collision searches
/// (<see cref="Data.HighGround.OnCollisionSearchEffects"/>) and each doodad's periodic one
/// (<see cref="Data.Doodad.PeriodicEffect"/>) run from their owner, on the entities each search finds (its shape, height
/// and filters decide who is in the area), as its trigger flags say: <see cref="SearchTriggerFlag.AppliedOnEnter"/> on
/// those newly found, however they got there (moved, dragged or carried, pushed, teleported, created, placed);
/// <see cref="SearchTriggerFlag.RemovedOnExit"/> takes what the search applied off those no longer found (moved or carried
/// off, dropped or left behind when the area went, destroyed), then the other areas an entity is still in apply theirs
/// again (behaviours that don't stack aren't added twice, so one area's may be the one an entity has).
/// </para>
/// <para>
/// Looked at once every applied event is over (<see cref="Game.Apply"/>), on every peer in the same order (by the
/// owners' instance ids), never in a dry run.
/// </para>
/// </summary>
public sealed class LastingAreas(GameWorld world)
{
    /// <summary>An area of an entity's: <paramref name="Of"/> is the high ground or the doodad that has it.</summary>
    private sealed record Area(object Of, Entity Owner, IList<EffectId> Searches);

    /// <summary>The areas looked at last, by what has them, and the entities their searches found then.</summary>
    private readonly Dictionary<object, (Area Area, HashSet<Entity> In)> _in = new(ReferenceEqualityComparer.Instance);

    /// <summary>Applies what each area does to who came into it, and takes it off who left.</summary>
    public void Update()
    {
        var inPlay = world.Entities.All
            .Where(entity => entity.Lifecycle.State is EntityLifecycleState.Placed or EntityLifecycleState.Completed
                             && entity.Lifecycle.IsBeingDestroyed is false)
            .OrderBy(entity => entity.InstanceId)
            .SelectMany(AreasOf)
            .ToList();

        var left = new List<(Area Area, Entity Entity)>();
        var has = inPlay.Select(area => area.Of).ToHashSet(ReferenceEqualityComparer.Instance);
        foreach (var gone in _in.Keys.Where(of => has.Contains(of) is false).ToList())
        {
            left.AddRange(_in[gone].In.Select(entity => (_in[gone].Area, entity)));
            _in.Remove(gone);
        }

        foreach (var area in inPlay)
        {
            var searches = SearchesOf(area);
            var found = searches.SelectMany(search => search.FoundTargets.OfType<Entity>()).ToHashSet();
            var before = _in.TryGetValue(area.Of, out var last) ? last.In : [];
            _in[area.Of] = (area, found);

            left.AddRange(before.Where(entity => found.Contains(entity) is false).Select(entity => (area, entity)));
            var entered = found.Where(entity => before.Contains(entity) is false).ToList();
            foreach (var search in searches
                         .Where(search => search.TriggerFlags.Contains(SearchTriggerFlag.AppliedOnEnter)))
                Apply(search, entered);
        }

        foreach (var (area, entity) in left)
            Leave(area, entity);
    }

    private static IEnumerable<Area> AreasOf(Entity entity)
    {
        foreach (var highGround in entity.Behaviours.OfType<HighGround>())
            yield return new Area(highGround, entity, highGround.Blueprint.OnCollisionSearchEffects);
        if (entity is Doodad { Blueprint.PeriodicEffect: { } periodicEffect })
            yield return new Area(entity, entity, [periodicEffect]);
    }

    private void Leave(Area area, Entity entity)
    {
        if (entity.Lifecycle.IsBeingDestroyed)
            return;

        var removing = SearchesOf(area)
            .Where(search => search.TriggerFlags.Contains(SearchTriggerFlag.RemovedOnExit))
            .Select(search => search.Id)
            .ToHashSet();
        foreach (var behaviour in entity.Behaviours.Where(behaviour => behaviour.History is { } history
                                                                       && removing.Contains(history.First.Id)
                                                                       && ReferenceEquals(history.OriginEntityOrNull,
                                                                           area.Owner)).ToList())
            behaviour.TakeOff();

        foreach (var other in _in.Values.Where(each => each.In.Contains(entity)).Select(each => each.Area).ToList())
        foreach (var search in SearchesOf(other)
                     .Where(search => search.TriggerFlags.Contains(SearchTriggerFlag.AppliedOnEnter)))
            Apply(search, [entity]);
    }

    private static void Apply(Search search, IReadOnlyCollection<Entity> entities)
    {
        if (entities.Count > 0 && search.Validate().IsValid)
            search.ExecuteOn(entities);
    }

    /// <summary>The area's searches, each a chain started by its owner.</summary>
    private List<Search> SearchesOf(Area area) => area.Searches
        .Select(effectId => new EffectChain(world.GetEffects(), effectId, [area.Owner], area.Owner.Player,
            area.Owner).Last)
        .OfType<Search>()
        .ToList();
}
