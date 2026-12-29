namespace LowAgeCore;

/// <summary>
/// What effect chains would do, run without changing anything (see <see cref="EffectChain.DryRun"/>): the damage each
/// actor would take and where pushed entities would end, so later effects of the same run see them there. Each effect
/// type says whether it acts in a dry run (<see cref="Effect.ActsInDryRun"/>: searches, damage and pushes, the doodads a
/// push would enter running their collision searches, and behaviours applied and removed and abilities modified, which
/// are only noted); the others do nothing in one.
/// </summary>
public sealed class DryRun
{
    private readonly Dictionary<Actor, int> _damage = new();
    private readonly Dictionary<Guid, MultipurposePathfinding.MovedEntity> _moved = new();
    private readonly Dictionary<InterceptDamage, int> _interceptionsLeft = new();
    private readonly List<(Entity To, Data.Behaviour Behaviour, EffectChain By)> _applied = [];

    /// <summary>
    /// The behaviours that would be applied and not removed again, in order, each with the chain applying it. Only noted:
    /// they change nothing in the dry run, nor does what they would do.
    /// </summary>
    public IReadOnlyList<(Entity To, Data.Behaviour Behaviour, EffectChain By)> Applied => _applied;

    /// <summary>The damage each actor would take, and whether it would destroy it.</summary>
    public IReadOnlyDictionary<Actor, (int Damage, bool IsLethal)> Damage => _damage
        .ToDictionary(pair => pair.Key, pair => (pair.Value, IsDestroyed(pair.Key)));

    /// <summary>The entities pushed so far, where they would stand.</summary>
    public IReadOnlyCollection<MultipurposePathfinding.MovedEntity> Moved => _moved.Values;

    /// <summary>Whether the damage so far would destroy the actor (it then takes nothing more and isn't pushed).</summary>
    public bool IsDestroyed(Actor? actor) => actor is not null && _damage.TryGetValue(actor, out var damage)
                                             && damage >= actor.Stats.GetCurrentVitals(false);

    /// <summary>
    /// The actor is about to be hit in the dry run: the interceptions of its behaviours are remembered (the simulated hits
    /// use them up, so a later hit sees them used, as it would), to be given back when the dry run ends
    /// (<see cref="Restore"/>).
    /// </summary>
    public void Hitting(Actor actor)
    {
        foreach (var interceptor in actor.Behaviours.OfType<InterceptDamage>())
            _interceptionsLeft.TryAdd(interceptor, interceptor.InterceptionsLeft);
    }

    /// <summary>Gives back what the dry run used up: the actors' interceptions.</summary>
    public void Restore()
    {
        foreach (var (interceptor, left) in _interceptionsLeft)
            interceptor.RestoreInterceptionsLeft(left);
        _interceptionsLeft.Clear();
    }

    /// <summary>The actor would take the damage (at most what it has left).</summary>
    public void Damaged(Actor actor, int damage)
    {
        var total = _damage.GetValueOrDefault(actor) + damage;
        _damage[actor] = (int)Math.Min(total, Math.Ceiling(actor.Stats.GetCurrentVitals(false)));
    }

    /// <summary>The chain would apply the behaviour to the entity.</summary>
    public void Apply(Entity to, Data.Behaviour behaviour, EffectChain by) => _applied.Add((to, behaviour, by));

    /// <summary>The behaviours applied to the entity so far in the dry run would be removed from it.</summary>
    public void Remove(Entity from, IEnumerable<BehaviourId> behaviours)
        => _applied.RemoveAll(applied => ReferenceEquals(applied.To, from) && behaviours.Contains(applied.Behaviour.Id));

    private readonly List<(Actor Of, Data.Ability Into)> _modified = [];

    /// <summary>What abilities would be turned into, in order, each with its owner. Only noted.</summary>
    public IReadOnlyList<(Actor Of, Data.Ability Into)> Modified => _modified;

    /// <summary>An ability of the actor would be turned into another.</summary>
    public void Modify(Actor of, Data.Ability into) => _modified.Add((of, into));

    /// <summary>The entity would stand on the tile.</summary>
    public void Move(Entity entity, Tile to) => _moved[entity.InstanceId] = new MultipurposePathfinding.MovedEntity(
        entity.InstanceId, to.Position, entity.Size.X, to.IsHighGroundTile, entity.OccupiesSpace);
}
