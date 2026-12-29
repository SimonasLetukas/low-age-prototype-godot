using System.Collections.Generic;

namespace LowAgeCore;

/// <summary>
/// Destroys the entity targets (by the chain's source), optionally without on-death behaviours, or not as a death at all
/// (<see cref="Data.Destroy.IgnoreOnDeath"/>): they leave the game (<see cref="Entity.Depart"/>).
/// </summary>
public class Destroy : Effect, IClassFromBlueprint<Data.Destroy>
{
    public new Data.Destroy Blueprint { get; }

    public Destroy(Data.Destroy blueprint, EffectChain history, IList<ITarget> initialTargets,
        Player initiatorPlayer, Entity? initiatorEntity)
        : base(blueprint, history, initialTargets, initiatorPlayer, initiatorEntity)
    {
        Blueprint = blueprint;
    }

    public override bool Execute()
    {
        if (IsValidated is false)
            return false;

        var source = History.SourceEntityOrNull;
        var triggersOnDeathBehaviours = Blueprint.BlocksBehaviours is false;

        foreach (var target in FoundTargets)
        {
            if (target is not Entity entity)
                continue;

            if (Blueprint.IgnoreOnDeath)
                Context.Host.Depart(entity, source, History.Ability);
            else
                Context.Host.Destroy(entity, source, triggersOnDeathBehaviours);
        }

        return true;
    }

    protected override IList<IFilterItem> GetFilters() => [];
}
