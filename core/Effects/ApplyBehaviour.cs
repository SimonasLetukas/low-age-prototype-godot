using System.Collections.Generic;

namespace LowAgeCore;

/// <summary>
/// Adds behaviours to the entity targets, continuing this chain, as the owner's its data names
/// (<see cref="Data.ApplyBehaviour.BehaviourOwner"/>) for those that allow one. A tether among them has rules of its own, validated
/// with the effect's validators, so a tether that can't take hold refuses the whole application
/// (<see cref="Movement.CanTether"/>); starting out of its leash, the one coming comes first (<see cref="Movement.JoinTether"/>).
/// An area's lingering effect (<see cref="Data.ApplyBehaviour.AreaOfEffect"/>) is applied once to each actor over the
/// area's runs, and also to the actors a hit on its target would reach through the tethers sharing damage, as each says
/// for an area (<see cref="DamageSharing"/>): those take the behaviours whatever the effect's filters and validators say of
/// them, the behaviours' own stacking deciding.
/// </summary>
public class ApplyBehaviour : Effect, IClassFromBlueprint<Data.ApplyBehaviour>
{
    public new Data.ApplyBehaviour Blueprint { get; }

    public ApplyBehaviour(Data.ApplyBehaviour blueprint, EffectChain history, IList<ITarget> initialTargets,
        Player initiatorPlayer, Entity? initiatorEntity)
        : base(blueprint, history, initialTargets, initiatorPlayer, initiatorEntity)
    {
        Blueprint = blueprint;
    }

    /// <summary>It only notes the behaviours its targets would get (<see cref="DryRun.Applied"/>).</summary>
    public override bool ActsInDryRun => true;

    public override bool Execute() => Execute(new HashSet<Entity>());

    /// <param name="areaReached">For an area's lingering effect, the actors it has been applied to over the area's runs,
    /// which it adds to.</param>
    public override bool Execute(ISet<Entity> areaReached)
    {
        if (IsValidated is false)
            return false;

        if (History.DryRun is { } dryRun)
        {
            foreach (var entity in FoundTargets.OfType<Entity>())
            foreach (var behaviour in Context.Content.Behaviours
                         .Where(behaviour => Blueprint.BehavioursToApply.Contains(behaviour.Id)))
                dryRun.Apply(entity, behaviour, History);
            return true;
        }

        var belongsTo = EntityOfChain(Blueprint.BehaviourOwner);
        foreach (var target in FoundTargets)
        {
            if (target is not Entity entity)
                continue;

            IReadOnlyList<Entity> sharedWith = Blueprint.AreaOfEffect ? entity.HitReaches(areaReached) : [];
            if (entity.Vitals is not null && Blueprint.AreaOfEffect && sharedWith.Contains(entity) is false)
                continue;

            foreach (var (tether, source) in Tethers(entity))
                Context.Host.JoinTether(tether, entity, source);

            Context.Host.AddBehaviours(entity, Blueprint.BehavioursToApply, History, belongsTo);
            foreach (var other in sharedWith.Where(other => other.Equals(entity) is false
                                                            && other.Lifecycle.IsBeingDestroyed is false))
                Context.Host.AddBehaviours(other, Blueprint.BehavioursToApply, History, belongsTo);
        }

        return true;
    }

    protected override ValidationResult ValidateOwnRules()
    {
        foreach (var target in FoundTargets)
        {
            if (target is not Entity entity)
                continue;

            foreach (var (tether, source) in Tethers(entity))
            {
                var result = Context.Host.CanTether(tether, entity, source);
                if (result.IsValid is false)
                    return result;
            }
        }

        return ValidationResult.Valid;
    }

    /// <summary>The tethers it applies to the entity, each with the source it would find there.</summary>
    private IEnumerable<(Data.Tether Tether, Entity Source)> Tethers(Entity owner)
    {
        var applied = new AppliedEffectChain(History);
        foreach (var tether in Context.Content.Behaviours.OfType<Data.Tether>()
                     .Where(behaviour => Blueprint.BehavioursToApply.Contains(behaviour.Id)))
        {
            if (Tether.SourceFrom(tether, applied, owner) is { } source)
                yield return (tether, source);
        }
    }

    protected override IList<IFilterItem> GetFilters() => Blueprint.Filters;
}
