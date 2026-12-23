namespace LowAgeCore;

/// <summary>
/// An effect chain as seen by what its latest effect applied or created (a behaviour, a created entity): its source is
/// the latest effect's initiator (who applied or created it), its origin the chain's first initiator. The chain's own
/// view (<see cref="EffectChain"/>) is that of its latest effect, whose source is the initiator of the effect before.
/// </summary>
public sealed class AppliedEffectChain(EffectChain chain) : IEffectHistory
{
    public EffectChain Chain { get; } = chain;

    public Player LastInitiatorPlayer => Chain.Last.InitiatorPlayer;

    public IList<ITarget> LastFoundTargets => Chain.Last.FoundTargets;

    /// <summary>The initiator of the effect that applied or created it.</summary>
    public Entity? SourceEntityOrNull => Chain.Last.InitiatorEntity;

    public Entity? OriginEntityOrNull => Chain.OriginEntityOrNull;

    /// <summary>
    /// Stats of the actor an amount multiplier's target location refers to, from this point of view (see
    /// <see cref="EffectChain.StatsAt"/>).
    /// </summary>
    public Func<Location, ActorStats?> StatsAt(Entity? initiatorEntity, Entity? targetEntity)
        => Chain.StatsAt(initiatorEntity, targetEntity, SourceEntityOrNull);
}
