using System.Collections.Generic;
using System.Linq;

namespace LowAgeCore;

/// <summary>
/// Takes the named behaviours off the entity targets (every stack of each): by default as a removal, giving back what
/// they changed without their effects of ending (<see cref="Behaviour.TakeOff"/>); with
/// <see cref="Data.RemoveBehaviour.TreatAsDeath"/>, as if their duration ran out, with their final modifications and
/// effects (<see cref="Behaviour.Remove"/>). <see cref="Data.RemoveBehaviour.BehaviourOwner"/> isn't implemented.
/// </summary>
public class RemoveBehaviour : Effect, IClassFromBlueprint<Data.RemoveBehaviour>
{
    public new Data.RemoveBehaviour Blueprint { get; }

    public RemoveBehaviour(Data.RemoveBehaviour blueprint, EffectChain history, IList<ITarget> initialTargets,
        Player initiatorPlayer, Entity? initiatorEntity)
        : base(blueprint, history, initialTargets, initiatorPlayer, initiatorEntity)
    {
        Blueprint = blueprint;
    }

    public override bool Execute()
    {
        if (IsValidated is false)
            return false;

        foreach (var entity in FoundTargets.OfType<Entity>())
        {
            foreach (var behaviour in entity.Behaviours
                         .Where(behaviour => Blueprint.BehavioursToRemove.Contains(behaviour.Blueprint.Id)).ToList())
            {
                if (Blueprint.TreatAsDeath)
                    behaviour.Remove();
                else
                    behaviour.TakeOff();
            }
        }

        return true;
    }

    protected override IList<IFilterItem> GetFilters() => Blueprint.Filters;
}
