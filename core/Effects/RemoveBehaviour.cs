using System.Collections.Generic;
using System.Linq;

namespace LowAgeCore;

/// <summary>
/// Takes the named behaviours off the entity targets (every stack of each): by default as a removal, giving back what
/// they changed without their effects of ending (<see cref="Behaviour.TakeOff"/>); with
/// <see cref="Data.RemoveBehaviour.TreatAsDeath"/>, as if their duration ran out, with their final modifications and
/// effects (<see cref="Behaviour.Remove"/>). With <see cref="Data.RemoveBehaviour.BehaviourOwner"/>, of a behaviour that
/// allows an owner only that owner's.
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

    /// <summary>It only takes back what the dry run noted as applied (<see cref="DryRun.Remove"/>).</summary>
    public override bool ActsInDryRun => true;

    public override bool Execute()
    {
        if (IsValidated is false)
            return false;

        if (History.DryRun is { } dryRun)
        {
            foreach (var entity in FoundTargets.OfType<Entity>())
                dryRun.Remove(entity, Blueprint.BehavioursToRemove);
            return true;
        }

        foreach (var entity in FoundTargets.OfType<Entity>())
        {
            foreach (var behaviour in entity.Behaviours
                         .Where(behaviour => Blueprint.BehavioursToRemove.Contains(behaviour.Blueprint.Id)
                                             && IsOfTheOwnerNamed(behaviour)).ToList())
            {
                if (Blueprint.TreatAsDeath)
                    behaviour.Remove();
                else
                    behaviour.TakeOff();
            }
        }

        return true;
    }

    private bool IsOfTheOwnerNamed(Behaviour behaviour) => Blueprint.BehaviourOwner is null
                                                           || behaviour.Blueprint.OwnerAllowed is false
                                                           || Equals(behaviour.BelongsTo,
                                                               EntityOfChain(Blueprint.BehaviourOwner));

    protected override IList<IFilterItem> GetFilters() => Blueprint.Filters;
}
