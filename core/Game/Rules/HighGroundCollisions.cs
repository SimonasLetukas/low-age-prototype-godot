namespace LowAgeCore;

/// <summary>
/// <para>
/// What high ground does to the units on it: each <see cref="HighGround"/>'s collision searches
/// (<see cref="Data.HighGround.OnCollisionSearchEffects"/>) run from its owner, on the entities each search finds
/// (its shape, height and filters decide who is on that high ground), as its trigger flags say:
/// <see cref="SearchTriggerFlag.AppliedOnEnter"/> on those newly found, however they got there (moved, dragged or
/// carried, pushed, teleported, created, placed); <see cref="SearchTriggerFlag.RemovedOnExit"/> takes what the search
/// applied off those no longer found (moved or carried off, dropped when the high ground went, destroyed), then the
/// other high grounds a unit still stands on apply theirs again (behaviours that don't stack aren't added twice, so one
/// high ground's may be the one a unit has).
/// </para>
/// <para>
/// Looked at once every applied event is over (<see cref="Game.Apply"/>), on every peer in the same order (by the
/// owners' instance ids), never in a dry run.
/// </para>
/// </summary>
public sealed class HighGroundCollisions(GameWorld world)
{
    /// <summary>The entities each high ground's searches found when last looked at.</summary>
    private readonly Dictionary<HighGround, HashSet<Entity>> _on = new(ReferenceEqualityComparer.Instance);

    /// <summary>Applies what each high ground does to who came onto it, and takes it off who left.</summary>
    public void Update()
    {
        var inPlay = world.Entities.All
            .Where(entity => entity.Lifecycle.State is EntityLifecycleState.Placed or EntityLifecycleState.Completed
                             && entity.Lifecycle.IsBeingDestroyed is false)
            .OrderBy(entity => entity.InstanceId)
            .SelectMany(entity => entity.Behaviours.OfType<HighGround>())
            .ToList();

        var left = new List<(HighGround HighGround, Entity Entity)>();
        foreach (var gone in _on.Keys.Where(highGround => inPlay.Contains(highGround) is false).ToList())
        {
            left.AddRange(_on[gone].Select(entity => (gone, entity)));
            _on.Remove(gone);
        }

        foreach (var highGround in inPlay)
        {
            var searches = SearchesOf(highGround);
            var found = searches.SelectMany(search => search.FoundTargets.OfType<Entity>()).ToHashSet();
            var before = _on.GetValueOrDefault(highGround) ?? [];
            _on[highGround] = found;

            left.AddRange(before.Where(entity => found.Contains(entity) is false).Select(entity => (highGround, entity)));
            var entered = found.Where(entity => before.Contains(entity) is false).ToList();
            foreach (var search in searches
                         .Where(search => search.TriggerFlags.Contains(SearchTriggerFlag.AppliedOnEnter)))
                Apply(search, entered);
        }

        foreach (var (highGround, entity) in left)
            Leave(highGround, entity);
    }

    private void Leave(HighGround highGround, Entity entity)
    {
        if (entity.Lifecycle.IsBeingDestroyed)
            return;

        var removing = SearchesOf(highGround)
            .Where(search => search.TriggerFlags.Contains(SearchTriggerFlag.RemovedOnExit))
            .Select(search => search.Id)
            .ToHashSet();
        foreach (var behaviour in entity.Behaviours.Where(behaviour => behaviour.History is { } history
                                                                       && removing.Contains(history.First.Id)
                                                                       && ReferenceEquals(history.OriginEntityOrNull,
                                                                           highGround.Owner)).ToList())
            behaviour.TakeOff();

        foreach (var other in _on.Where(pair => pair.Value.Contains(entity)).Select(pair => pair.Key))
        foreach (var search in SearchesOf(other)
                     .Where(search => search.TriggerFlags.Contains(SearchTriggerFlag.AppliedOnEnter)))
            Apply(search, [entity]);
    }

    private static void Apply(Search search, IReadOnlyCollection<Entity> entities)
    {
        if (entities.Count > 0 && search.Validate().IsValid)
            search.ExecuteOn(entities);
    }

    /// <summary>The high ground's collision searches, each a chain started by its owner.</summary>
    private List<Search> SearchesOf(HighGround highGround) => highGround.Blueprint.OnCollisionSearchEffects
        .Select(effectId => new EffectChain(world.GetEffects(), effectId, [highGround.Owner], highGround.Owner.Player,
            highGround.Owner).Last)
        .OfType<Search>()
        .ToList();
}
