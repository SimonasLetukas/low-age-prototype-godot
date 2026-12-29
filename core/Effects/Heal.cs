using System.Collections.Generic;

namespace LowAgeCore;

/// <summary>
/// Heals the health or shields of the actors its targets are, or stand for (<see cref="Entity.AimedAt"/>, e.g. Pyre's
/// cargo), by a flat amount: each actor once, also when it was found with what stands for it (decided: a heal reaches an
/// actor through what stands for it, as filters judge it, so Pyre next to the Hawk only by its cargo is healed, by the
/// Obelisk's discharge alike).
/// </summary>
public class Heal : Effect, IClassFromBlueprint<Data.Heal>
{
    public new Data.Heal Blueprint { get; }

    public Heal(Data.Heal blueprint, EffectChain history, IList<ITarget> initialTargets,
        Player initiatorPlayer, Entity? initiatorEntity)
        : base(blueprint, history, initialTargets, initiatorPlayer, initiatorEntity)
    {
        Blueprint = blueprint;
    }

    public override bool Execute() => Execute(new HashSet<Entity>());

    /// <summary>
    /// Heals the actors its targets are or stand for, skipping those in the record (an actor it healed already over the
    /// same search, e.g. found with what stands for it), which it adds to.
    /// </summary>
    public override bool Execute(ISet<Entity> areaReached)
    {
        if (IsValidated is false)
            return false;

        foreach (var target in FoundTargets)
        {
            if (target is not Entity { AimedAt: { Vitals: not null } healed } || areaReached.Add(healed) is false)
                continue;

            Context.Host.Heal(healed, Blueprint.Amount.Flat, Blueprint.StatType.Equals(StatType.Shields));
        }

        return true;
    }

    protected override IList<IFilterItem> GetFilters() => Blueprint.Filters;
}
