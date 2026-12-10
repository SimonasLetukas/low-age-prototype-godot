using LowAgeCommon;

namespace LowAgeCore;

/// <summary>
/// An ability that works on its own: on-hit effects when its owner attacks, on-birth effects, and a periodic search
/// effect re-applied when its triggers fire (phases, actions, units entering or leaving its area). Only the owner's
/// player activates it; every peer executes what that player requests.
/// </summary>
public class Passive : Ability, IClassFromBlueprint<Data.Passive>
{
    public new Data.Passive Blueprint { get; }

    /// <summary>Entities the periodic search currently affects.</summary>
    public HashSet<Entity> TrackedEntities { get; } = [];

    public BehaviourId? OnBuildBehaviour => Blueprint.OnBuildBehaviour;

    public Passive(Data.Passive blueprint, IResourceService resources) : base(blueprint, resources)
    {
        Blueprint = blueprint;
    }

    /// <summary>The area of the periodic search (none without one).</summary>
    public IShape? TargetArea => GetPeriodicSearchEffect()?.Shape;

    public IEnumerable<Vector2Int> GetTargetPositions()
        => TargetArea?.ToPositions(Owner, Services.Effects().MapSize) ?? [];

    /// <summary>
    /// Starts tracking the periodic search's entities in the game (so passives of the same kind do not remove each
    /// other's effects).
    /// </summary>
    public void RegisterTracking()
    {
        if (Blueprint.PeriodicSearchEffect is not null)
            Services.TrackedEntitiesByPassive[this] = TrackedEntities;
    }

    public void UnregisterTracking() => Services.TrackedEntitiesByPassive.Remove(this);

    /// <summary>
    /// The damage effects of the owner's on-hit effects that would apply to the target with an attack of the type.
    /// </summary>
    public IList<Damage> GetValidOnHitDamageEffects(AttackType attackType, Entity target)
    {
        if (Blueprint.OnHitAttackTypes.Contains(attackType) is false)
            return [];

        var result = new List<Damage>();
        foreach (var effectId in Blueprint.OnHitEffects)
        {
            var effect = GetEffect([target], effectId);

            if (effect.Last is not Damage damage)
                continue;

            if (effect.ValidateLast().IsValid is false)
                continue;

            result.Add(damage);
        }

        return result;
    }

    public ValidationResult ValidateActivation(IList<ITarget> targets, EffectId effectToExecute)
        => AbilityValidator.With([
            new AbilityValidator.PlayerHasResearch
            {
                Research = Services.Research,
                Player = Owner.Player,
                ResearchNeeded = Blueprint.ResearchNeeded,
            },
            new AbilityValidator.EffectsValidatorsPass
            {
                Effects = [GetEffect(targets, effectToExecute)]
            }
        ])
        .Validate();

    public PassiveFocus CreateFocus(IList<ITarget> targets, EffectId effectToExecute) => new()
    {
        TargetEntities = targets.OfType<Entity>().Select(e => e.InstanceId).ToList(),
        TargetTiles = targets.OfType<Tile>().Select(t => t.Point).ToList(),
        EffectToExecute = effectToExecute
    };

    /// <summary>The targets of a focus that still exist (entities first, then tiles).</summary>
    public IList<ITarget> TargetsOf(PassiveFocus focus)
    {
        var context = Services.Effects();
        return focus.TargetEntities
            .Select(id => context.Entities.GetById(id))
            .OfType<ITarget>()
            .Concat(focus.TargetTiles
                .Select(point => context.Tiles.GetTile(point))
                .OfType<ITarget>())
            .ToList();
    }

    /// <summary>
    /// Executes the focused effect (when it still validates); after its periodic search, updates the tracked
    /// entities (removing the search's behaviours from those no longer found).
    /// </summary>
    public void Execute(PassiveFocus focus)
    {
        var effect = GetEffect(TargetsOf(focus), focus.EffectToExecute);
        var validationResult = AbilityValidator
            .With([new AbilityValidator.EffectsValidatorsPass { Effects = [effect] }])
            .Validate();

        if (validationResult.IsValid is false)
            return;

        effect.ExecuteLast();

        if (effect.Last.Id.Equals(Blueprint.PeriodicSearchEffect) is false || effect.Last is not Search search)
            return;

        UpdateTrackedEntities(search.FoundTargets.OfType<Entity>().ToHashSet(), search);
    }

    /// <summary>
    /// Whether this peer activates the passive: its owner belongs to the perspective's player, it is not disabled
    /// and no saved game is loading (the replay brings the activations).
    /// </summary>
    public bool CanBeTriggered => Services.LoadingSavedGame() is false
                                  && Owner.Player.Equals(Services.Perspective())
                                  && Disabled is false;

    /// <summary>Activation of the periodic search on the owner (none without one).</summary>
    public (IList<ITarget> Targets, EffectId Effect)? PeriodicActivation => Blueprint.PeriodicSearchEffect is null
        ? null
        : ([Owner], Blueprint.PeriodicSearchEffect);

    /// <summary>The on-hit effects to activate when the owner attacked the target.</summary>
    public IList<(IList<ITarget> Targets, EffectId Effect)> OnAttackExecuted(AttackType attackType, Entity target)
    {
        if (CanBeTriggered is false || Blueprint.OnHitAttackTypes.Contains(attackType) is false)
            return [];

        return Blueprint.OnHitEffects.Select(effectId => ((IList<ITarget>)[target], effectId)).ToList();
    }

    /// <summary>The on-birth effects to activate when the actor was born.</summary>
    public IList<(IList<ITarget> Targets, EffectId Effect)> OnActorBirth(Entity actor)
    {
        if (CanBeTriggered is false)
            return [];

        return Blueprint.OnBirthEffects.Select(effectId => ((IList<ITarget>)[actor], effectId)).ToList();
    }

    /// <summary>How many periodic activations a unit's move triggers (entering or leaving the search area).</summary>
    public int OnUnitMoved(Unit unit)
    {
        if (CanBeTriggered is false || GetPeriodicSearchEffect() is not { } search)
            return 0;

        var activations = 0;
        if (search.TriggerFlags.Any(t => t.Equals(SearchTriggerFlag.AppliedOnEnter))
            && TrackedEntities.Contains(unit) is false
            && search.FoundTargets.Contains(unit)
            && search.Validate().IsValid)
            activations++;

        if (search.TriggerFlags.Any(t => t.Equals(SearchTriggerFlag.RemovedOnExit))
            && TrackedEntities.Contains(unit)
            && search.FoundTargets.Contains(unit) is false
            && search.Validate().IsValid)
            activations++;

        return activations;
    }

    /// <summary>How many periodic activations the end of an actor's action triggers.</summary>
    public int OnActionEnded(Actor actor)
    {
        if (CanBeTriggered is false || GetPeriodicSearchEffect() is not { } search)
            return 0;

        var activations = 0;
        if (search.TriggerFlags.Any(t => t.Equals(SearchTriggerFlag.AppliedOnEveryAction))
            && search.Validate().IsValid)
            activations++;

        if (search.TriggerFlags.Any(t => t.Equals(SearchTriggerFlag.AppliedOnSourceAction))
            && actor.Equals(Owner)
            && search.Validate().IsValid)
            activations++;

        return activations;
    }

    /// <summary>How many periodic activations the start of a phase triggers.</summary>
    public int OnPhaseStarted(TurnPhase phase) => OnPhaseChanged(phase,
        SearchTriggerFlag.AppliedOnPlanningPhaseStart, SearchTriggerFlag.AppliedOnActionPhaseStart);

    /// <summary>How many periodic activations the end of a phase triggers.</summary>
    public int OnPhaseEnded(TurnPhase phase) => OnPhaseChanged(phase,
        SearchTriggerFlag.AppliedOnPlanningPhaseEnd, SearchTriggerFlag.AppliedOnActionPhaseEnd);

    /// <summary>
    /// The periodic search stops affecting its tracked entities (its owner was disabled or destroyed).
    /// </summary>
    public void ResetPeriodicEffect()
    {
        if (GetPeriodicSearchEffect() is { } search)
            UpdateTrackedEntities([], search);
    }

    private int OnPhaseChanged(TurnPhase phase, SearchTriggerFlag onPlanning, SearchTriggerFlag onAction)
    {
        if (CanBeTriggered is false || GetPeriodicSearchEffect() is not { } search)
            return 0;

        var activations = 0;
        if (search.TriggerFlags.Any(t => t.Equals(onPlanning))
            && phase.Equals(TurnPhase.Planning)
            && search.Validate().IsValid)
            activations++;

        if (search.TriggerFlags.Any(t => t.Equals(onAction))
            && phase.Equals(TurnPhase.Action)
            && search.Validate().IsValid)
            activations++;

        return activations;
    }

    private void UpdateTrackedEntities(HashSet<Entity> newTrackedEntities, Search search)
    {
        foreach (var trackedEntity in TrackedEntities)
        {
            if (newTrackedEntities.Contains(trackedEntity) || IsTrackedByAnotherPassive(trackedEntity))
                continue;

            var behavioursToRemove = trackedEntity.Behaviours
                // History is null for behaviours not created by an effect chain (e.g. Buildable)
                .Where(b => b.History?.First.Id.Equals(search.Id) is true)
                .ToList();

            foreach (var behaviour in behavioursToRemove)
                behaviour.Remove();
        }

        TrackedEntities.Clear();
        TrackedEntities.UnionWith(newTrackedEntities);
    }

    private bool IsTrackedByAnotherPassive(Entity entity) => Services.TrackedEntitiesByPassive
        .Where(kvp => kvp.Value.Contains(entity))
        .Select(kvp => kvp.Key)
        .Any(passive => passive.Blueprint.Id.Equals(Blueprint.Id) && ReferenceEquals(passive, this) is false);

    private Search? GetPeriodicSearchEffect() => Blueprint.PeriodicSearchEffect is null
        ? null
        : new EffectChain(Services.Effects(), Blueprint.PeriodicSearchEffect, [Owner], Owner.Player, Owner).Last
            as Search;

    private EffectChain GetEffect(IList<ITarget> targets, EffectId effectId)
        => new(Services.Effects(), effectId, targets, Owner.Player, Owner);
}
