namespace LowAgeCore;

/// <summary>
/// What effect chains would do, run without changing anything (see <see cref="EffectChain.DryRun"/>): the damage each
/// actor would take and where pushed entities would end, so later effects of the same run see them there. Each effect
/// type says whether it acts in a dry run (<see cref="Effect.ActsInDryRun"/>: searches, damage and pushes, the doodads a
/// push would enter running their collision searches, and behaviours applied and removed, abilities modified and entities
/// created, which are only noted); the others do nothing in one.
/// </summary>
public sealed class DryRun
{
    private readonly Dictionary<Entity, int> _damage = new();
    private readonly Dictionary<Guid, MultipurposePathfinding.MovedEntity> _moved = new();
    private readonly Dictionary<InterceptDamage, int> _interceptionsLeft = new();
    private readonly List<(Entity To, Data.Behaviour Behaviour, EffectChain By)> _applied = [];

    /// <summary>
    /// The behaviours that would be applied and not removed again, in order, each with the chain applying it. Only noted:
    /// they change nothing in the dry run, nor does what they would do.
    /// </summary>
    public IReadOnlyList<(Entity To, Data.Behaviour Behaviour, EffectChain By)> Applied => _applied;

    /// <summary>The damage each entity would take, and whether it would destroy it.</summary>
    public IReadOnlyDictionary<Entity, (int Damage, bool IsLethal)> Damage => _damage
        .ToDictionary(pair => pair.Key, pair => (pair.Value, IsDestroyed(pair.Key)));

    /// <summary>The entities pushed so far, where they would stand.</summary>
    public IReadOnlyCollection<MultipurposePathfinding.MovedEntity> Moved => _moved.Values;

    /// <summary>Whether the damage so far would destroy the entity (it then takes nothing more and isn't pushed).</summary>
    public bool IsDestroyed(Entity? entity) => entity is not null && _damage.TryGetValue(entity, out var damage)
                                               && damage >= entity.Stats!.GetCurrentVitals(false);

    /// <summary>
    /// The entity is about to be hit in the dry run: the interceptions of its behaviours are remembered (the simulated hits
    /// use them up, so a later hit sees them used, as it would), to be given back when the dry run ends
    /// (<see cref="Restore"/>).
    /// </summary>
    public void Hitting(Entity entity)
    {
        foreach (var interceptor in entity.Behaviours.OfType<InterceptDamage>())
            _interceptionsLeft.TryAdd(interceptor, interceptor.InterceptionsLeft);
    }

    /// <summary>Gives back what the dry run used up: the actors' interceptions.</summary>
    public void Restore()
    {
        foreach (var (interceptor, left) in _interceptionsLeft)
            interceptor.RestoreInterceptionsLeft(left);
        _interceptionsLeft.Clear();
    }

    /// <summary>The entity would take the damage (at most what it has left).</summary>
    public void Damaged(Entity entity, int damage)
    {
        var total = _damage.GetValueOrDefault(entity) + damage;
        _damage[entity] = (int)Math.Min(total, Math.Ceiling(entity.Stats!.GetCurrentVitals(false)));
    }

    private readonly List<(Entity Of, Entity To, int Damage)> _shares = [];

    /// <summary>Somebody would take a share of the damage done to the entity.</summary>
    public void Shared(Entity of, Entity to, int damage)
    {
        _shares.Add((of, to, damage));
        Damaged(to, damage);
    }

    /// <summary>What others would take of the damage done to the entity.</summary>
    public IEnumerable<(Entity To, int Damage)> SharesOf(Entity entity) => _shares
        .Where(share => share.Of.Equals(entity))
        .Select(share => (share.To, share.Damage));

    /// <summary>The chain would apply the behaviour to the entity.</summary>
    public void Apply(Entity to, Data.Behaviour behaviour, EffectChain by) => _applied.Add((to, behaviour, by));

    /// <summary>The behaviours applied to the entity so far in the dry run would be removed from it.</summary>
    public void Remove(Entity from, IEnumerable<BehaviourId> behaviours)
        => _applied.RemoveAll(applied => ReferenceEquals(applied.To, from) && behaviours.Contains(applied.Behaviour.Id));

    /// <summary>
    /// Runs what the behaviours noted as applied, and not removed again, would run on their owners as they start
    /// (<see cref="Behaviour.EffectsOnStart"/>), and so on for those that applies, through any chain: each behaviour once
    /// on each entity, so two applying each other come to an end.
    /// </summary>
    /// <param name="run">Runs a chain in this dry run.</param>
    public void FollowApplied(Action<EffectChain> run)
    {
        var followed = new HashSet<(Entity, BehaviourId)>();
        while (_applied.Where(applied => followed.Contains((applied.To, applied.Behaviour.Id)) is false).Take(1)
                   .ToList() is [var next])
        {
            followed.Add((next.To, next.Behaviour.Id));
            foreach (var effectId in Behaviour.EffectsOnStart(next.Behaviour))
                run(new EffectChain(next.By, effectId, [next.To], next.To.Player, next.To) { DryRun = this });
        }
    }

    private readonly List<(Actor Of, Data.Ability Into)> _modified = [];

    /// <summary>What abilities would be turned into, in order, each with its owner. Only noted.</summary>
    public IReadOnlyList<(Actor Of, Data.Ability Into)> Modified => _modified;

    /// <summary>An ability of the actor would be turned into another.</summary>
    public void Modify(Actor of, Data.Ability into) => _modified.Add((of, into));

    private readonly List<Creation> _created = [];

    /// <summary>What would be created, in order. Only noted: nothing in the dry run sees it.</summary>
    public IReadOnlyList<Creation> Created => _created;

    /// <summary>An entity would be created.</summary>
    public void Create(Creation creation) => _created.Add(creation);

    /// <summary>The entity would stand on the tile.</summary>
    public void Move(Entity entity, Tile to) => _moved[entity.InstanceId] = new MultipurposePathfinding.MovedEntity(
        entity.InstanceId, to.Position, entity.Size.X, to.IsHighGroundTile, entity.OccupiesSpace);
}
