using LowAgeCommon;

namespace LowAgeCore;

/// <summary>
/// <para>
/// The masks on the map (<see cref="Data.Mask"/>, e.g. Power): which positions each side's have, from the
/// <see cref="MaskProvider"/>s in play. First those creating a mask provide it, then every one passing it on
/// (<see cref="Data.MaskProvider.Relays"/>) whose owner has a tile with it already, until none is added; so the result
/// doesn't depend on any order, and relays in reach of one another don't keep one another going. A mask is on positions,
/// whatever their height.
/// </para>
/// <para>
/// Looked at once every applied event is over (<see cref="Game.Apply"/>), on every peer, also while a save loads. What is
/// judged within an event uses the masks as of the event before, so nothing depends on the order things happen in it.
/// </para>
/// </summary>
public sealed class Masks(GameWorld world)
{
    /// <summary>Decides anew which providers provide and what they cover.</summary>
    public void Update()
    {
        if (world.Map is not { } map)
            return;

        var inPlay = InPlay().ToList();
        foreach (var provider in inPlay)
            provider.Provides = false;

        map.Grid.SetMasks(Spread(inPlay.Select(provider => (provider.Blueprint, provider.Owner,
            Provide: (Action)(() => provider.Provides = true)))));
    }

    /// <summary>
    /// Until they are looked at anew, the masks are those the actors will give once complete, where they stand (e.g. the
    /// starting entities placed so far, for the next one to be judged by).
    /// </summary>
    public void Expect(IEnumerable<Actor> coming) => world.RequiredMap.Grid.SetMasks(Spread(coming
        .SelectMany(actor => actor.PreviewBirth().OfType<Data.MaskProvider>(), (actor, provider) => (provider,
            (Entity)actor, Provide: (Action)(() => { })))));

    /// <summary>What the providers cover together, telling each that provides.</summary>
    private Dictionary<(MaskId, MultipurposePathfinding.Team), HashSet<Vector2Int>> Spread(
        IEnumerable<(Data.MaskProvider Blueprint, Entity Owner, Action Provide)> providers)
    {
        var left = providers.ToList();
        var cover = new Dictionary<(MaskId, MultipurposePathfinding.Team), HashSet<Vector2Int>>();
        while (left.Where(each => each.Blueprint.Relays is false || IsReached(each.Blueprint, each.Owner)).ToList() is
               { Count: > 0 } providing)
        {
            foreach (var each in providing)
            {
                each.Provide();
                left.Remove(each);
                var key = (each.Blueprint.MaskCreated, each.Owner.Player.Team);
                if (cover.TryGetValue(key, out var covered) is false)
                    cover[key] = covered = [];
                covered.UnionWith(ShapeOf(each.Blueprint, each.Owner));
            }
        }

        return cover;

        bool IsReached(Data.MaskProvider provider, Entity owner)
            => cover.TryGetValue((provider.MaskCreated, owner.Player.Team), out var covered)
               && owner.OccupyingPositions.Any(covered.Contains);
    }

    /// <summary>
    /// What to show of the masks an entity provides or needs (by the conditions of its behaviours; for one not complete
    /// yet, e.g. being placed, also of those it will be born with), for a player: to its own side, everything the side has
    /// of the mask and what the entity would add once complete, standing where it does; to its enemies, only what the
    /// entity itself provides. A mask nothing would be shown of is left out.
    /// </summary>
    public IReadOnlyList<MaskArea> AreasFor(Entity entity, Player viewer)
    {
        if (world.Map is not { } map)
            return [];

        var isAlly = viewer.Team.IsAllyTo(entity.Player.Team);
        var has = entity.Behaviours.Select(behaviour => behaviour.Blueprint).ToList();
        IReadOnlyList<Data.Behaviour> coming = isAlly && entity is Actor { Lifecycle.IsCompleted: false } actor
            ? actor.PreviewBirth()
            : [];

        var areas = new List<MaskArea>();
        foreach (var mask in has.Concat(coming).SelectMany(NamedBy).Distinct())
        {
            var covered = isAlly
                ? map.Grid.MaskedPositions(mask, entity.Player.Team)
                : entity.Behaviours.OfType<MaskProvider>()
                    .Where(provider => provider.Provides && provider.Blueprint.MaskCreated.Equals(mask))
                    .SelectMany(provider => ShapeOf(provider.Blueprint, entity))
                    .ToHashSet();
            var added = coming.OfType<Data.MaskProvider>()
                .Where(provider => provider.MaskCreated.Equals(mask)
                                   && (provider.Relays is false || entity.OccupyingPositions.Any(covered.Contains)))
                .SelectMany(provider => ShapeOf(provider, entity))
                .Where(position => covered.Contains(position) is false)
                .ToHashSet();
            if (covered.Count > 0 || added.Count > 0)
                areas.Add(new MaskArea(mask, covered, added));
        }

        return areas;
    }

    private IEnumerable<MaskProvider> InPlay() => world.Entities.All
        .Where(entity => entity.Lifecycle.State is EntityLifecycleState.Placed or EntityLifecycleState.Completed
                         && entity.Lifecycle.IsBeingDestroyed is false)
        .SelectMany(entity => entity.Behaviours.OfType<MaskProvider>());

    private IEnumerable<Vector2Int> ShapeOf(Data.MaskProvider provider, Entity owner)
        => provider.MaskShape.ToPositions(owner, world.RequiredMap.Size);

    /// <summary>The masks a behaviour provides or has a condition on.</summary>
    private static IEnumerable<MaskId> NamedBy(Data.Behaviour behaviour) => Behaviour.ValidatorsOf(behaviour)
        .SelectMany(validator => validator.Conditions)
        .OfType<MaskCondition>()
        .Select(condition => condition.ConditionedMask)
        .Concat(behaviour is Data.MaskProvider provider ? [provider.MaskCreated] : []);
}

/// <summary>What to show of a mask for an entity (see <see cref="Masks.AreasFor"/>).</summary>
/// <param name="Mask">The mask.</param>
/// <param name="Covered">The positions that have it.</param>
/// <param name="Added">Further positions the entity would give it to once complete.</param>
public sealed record MaskArea(MaskId Mask, IReadOnlySet<Vector2Int> Covered, IReadOnlySet<Vector2Int> Added);
