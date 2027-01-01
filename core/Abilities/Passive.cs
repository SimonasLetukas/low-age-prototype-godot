using LowAgeCommon;

namespace LowAgeCore;

/// <summary>
/// An ability that works on its own: on-hit effects when its owner attacks, on-birth effects, and a periodic search
/// effect re-applied when its triggers fire (phases, actions, units entering or leaving its area). Only the owner's
/// player activates it and every peer executes what that player requests, but for a move: units entering or leaving its
/// area are looked at on every peer at once, while the move applies (<see cref="Auras"/>).
/// </summary>
public class Passive : Ability, IClassFromBlueprint<Data.Passive>
{
    /// <summary>A focus should be executed by every peer (sent as a game event).</summary>
    public event Action<PassiveFocus> ExecutionRequested = delegate { };

    public new Data.Passive Blueprint { get; }

    public IList<PassiveFocus> FocusQueue { get; } = new List<PassiveFocus>();

    /// <summary>Entities the periodic search currently affects.</summary>
    public HashSet<Entity> TrackedEntities { get; } = [];

    public BehaviourId? OnBuildBehaviour => Blueprint.OnBuildBehaviour;

    public override bool CannotBeDisabled => Blueprint.CannotBeDisabled;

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
    /// Its cooldown counts down, its periodic search is tracked, then it listens to destroyed entities, action ends,
    /// phase starts and ends, gained research, and sends its execution requests through the game (moves reach it
    /// through <see cref="Auras"/>).
    /// </summary>
    public override void Attach()
    {
        var notifications = Notifications;
        Cooldown.Attach(notifications, Owner);
        RegisterTracking();
        notifications.Entities.EntityDestroyed += OnRegistryEntityDestroyed;
        notifications.Turns.WhenActionEnded += OnWhenActionEnded;
        notifications.Turns.WhenPhaseStarted += OnTurnWhenPhaseStarted;
        notifications.Turns.WhenPhaseEnded += OnTurnWhenPhaseEnded;
        Services.Research.ResearchGained += OnResearchGained;
        ExecutionRequested += RequestExecutionByAll;
    }

    /// <summary>Starts listening and, when its owner was born already, is born with it (on-birth effects).</summary>
    public override void JoinOwner()
    {
        base.JoinOwner();
        if (Owner.Lifecycle.IsCompleted)
            OnActorBirth(Owner);
    }

    /// <summary>What its periodic search applied is taken back (as when disabled), then it stops listening.</summary>
    public override void LeaveOwner()
    {
        ResetPeriodicEffect();
        base.LeaveOwner();
    }

    /// <summary>Stops listening, then its periodic search is no longer tracked.</summary>
    public override void Detach()
    {
        if (Services.Notifications is not { } notifications)
            return;

        notifications.Entities.EntityDestroyed -= OnRegistryEntityDestroyed;
        notifications.Turns.WhenActionEnded -= OnWhenActionEnded;
        notifications.Turns.WhenPhaseStarted -= OnTurnWhenPhaseStarted;
        notifications.Turns.WhenPhaseEnded -= OnTurnWhenPhaseEnded;
        Services.Research.ResearchGained -= OnResearchGained;
        ExecutionRequested -= RequestExecutionByAll;
        UnregisterTracking();
        Cooldown.Detach();
    }

    private void OnRegistryEntityDestroyed(Entity entity, Entity? source, bool triggersOnDeathBehaviours)
        => OnEntityDestroyed(entity);

    private void OnTurnWhenPhaseStarted(int turn, TurnPhase phase) => OnPhaseStarted(phase);

    private void OnTurnWhenPhaseEnded(int turn, TurnPhase phase) => OnPhaseEnded(phase);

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
                ResearchNeeded = MissingResearch(),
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
    /// Executes the focused effect (when it still validates and the passive isn't disabled: an execution requested
    /// before it was disabled does nothing when it arrives); after its periodic search, updates the tracked entities
    /// (removing the search's behaviours from those no longer found). An effect the content no longer has (a save of
    /// older content) is skipped, as an unknown ability is (<see cref="AbilityExecution.Apply"/>).
    /// </summary>
    public void Execute(PassiveFocus focus)
    {
        if (Services.Effects().Content.Effects.Any(effect => effect.Id.Equals(focus.EffectToExecute)) is false)
            return;

        if (Disabled)
        {
            if (Blueprint.OnBirthEffects.Contains(focus.EffectToExecute))
                MissAtBirth(focus.EffectToExecute);
            return;
        }

        var effect = GetEffect(TargetsOf(focus), focus.EffectToExecute);
        var validationResult = AbilityValidator
            .With([new AbilityValidator.EffectsValidatorsPass { Effects = [effect] }])
            .Validate();

        if (validationResult.IsValid is false)
        {
            effect.TellRefusal(validationResult);
            return;
        }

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

    /// <summary>
    /// Whether this peer asks for the periodic search: as any activation, and only once its owner is complete (one still
    /// being built looks for nobody).
    /// </summary>
    private bool CanSearch => CanBeTriggered && Owner.Lifecycle.IsCompleted;

    /// <summary>Activation of the periodic search on the owner (none without one).</summary>
    public (IList<ITarget> Targets, EffectId Effect)? PeriodicActivation => Blueprint.PeriodicSearchEffect is null
        ? null
        : ([Owner], Blueprint.PeriodicSearchEffect);

    /// <summary>
    /// Activates the passive (validated, queued) for the targets.
    /// </summary>
    public (ValidationResult Result, PassiveFocus? Focus) Activate(IList<ITarget> targets, EffectId effectToExecute)
    {
        if (Disabled)
            return (ValidationResult.Invalid("Ability is disabled."), null);

        var validationResult = ValidateActivation(targets, effectToExecute);
        if (validationResult.IsValid is false)
            return (validationResult, null);

        var focus = CreateFocus(targets, effectToExecute);
        FocusQueue.Add(focus);
        return (ValidationResult.Valid, focus);
    }

    public void RequestExecution(PassiveFocus focus) => ExecutionRequested(focus);

    /// <summary>It judges what arrives as it executes it (<see cref="Execute(PassiveFocus)"/>), done with it either way.</summary>
    public override bool StillStands(IAbilityFocus focus) => true;

    public override void Execute(IAbilityFocus focus)
    {
        if (focus is PassiveFocus passiveFocus)
            OnExecutionRequested(passiveFocus);
    }

    /// <summary>
    /// A focus arrived to be executed: executes it and drops it from the queue.
    /// </summary>
    public void OnExecutionRequested(PassiveFocus focus)
    {
        if (FocusQueue.Contains(focus))
            focus = FocusQueue.First(f => f.Equals(focus));
        else
            FocusQueue.Add(focus);

        Execute(focus);
        FocusQueue.Remove(focus);
    }

    /// <summary>
    /// Disabling resets the periodic search's effects; enabling activates it again when it acts on who is in its area
    /// (<see cref="SearchTriggerFlag.AppliedOnEnter"/>; one acting only at certain moments waits for its next), and the
    /// on-birth effects it missed while disabled (its owner's player asks for them).
    /// </summary>
    public override void SetDisabled(bool disabled)
    {
        var previousState = Disabled;

        base.SetDisabled(disabled);

        if (previousState == Disabled)
            return;

        if (Disabled)
        {
            ResetPeriodicEffect();
            return;
        }

        var missed = _missedAtBirth.ToList();
        _missedAtBirth.Clear();
        if (CanBeTriggered)
            ActivateAll(missed.Select(effectId => ((IList<ITarget>)[Owner], effectId)));

        if (CanSearch && GetPeriodicSearchEffect()?.TriggerFlags.Contains(SearchTriggerFlag.AppliedOnEnter) is true)
            ActivatePeriodic(1);
    }

    /// <summary>
    /// The on-birth effects due while it was disabled (its owner born, or its player gaining the research it needs),
    /// known alike on every peer: given once it is enabled again.
    /// </summary>
    private readonly List<EffectId> _missedAtBirth = [];

    private void MissAtBirth(EffectId effectId)
    {
        if (_missedAtBirth.Contains(effectId) is false)
            _missedAtBirth.Add(effectId);
    }

    /// <summary>The owner attacked the target: activates the on-hit effects.</summary>
    public void OnAttackExecuted(AttackType attackType, Entity target)
    {
        if (CanBeTriggered is false || Blueprint.OnHitAttackTypes.Contains(attackType) is false)
            return;

        ActivateAll(Blueprint.OnHitEffects.Select(effectId => ((IList<ITarget>)[target], effectId)));
    }

    /// <summary>The owner was born: activates the on-birth effects, or once enabled when it is disabled.</summary>
    public void OnActorBirth(Entity actor)
    {
        if (Disabled)
        {
            foreach (var effectId in Blueprint.OnBirthEffects)
                MissAtBirth(effectId);
            return;
        }

        if (CanBeTriggered is false)
            return;

        ActivateAll(Blueprint.OnBirthEffects.Select(effectId => ((IList<ITarget>)[actor], effectId)));
    }

    /// <summary>What its on-birth effects would do were the owner born now, noted in the dry run.</summary>
    public void SimulateBirth(DryRun dryRun)
    {
        foreach (var effectId in Blueprint.OnBirthEffects
                     .Where(effectId => ValidateActivation([Owner], effectId).IsValid))
        {
            var effect = GetEffect([Owner], effectId);
            effect.DryRun = dryRun;
            if (effect.ValidateLast().IsValid)
                effect.ExecuteLast();
        }
    }

    /// <summary>
    /// The owner's player gained research this passive needs: an owner born before it gets the on-birth effects now
    /// (an owner born later gets them at birth). Without research played, every owner got them at birth.
    /// </summary>
    public void OnResearchGained(Player player, ResearchId research)
    {
        if (Services.Options.ResearchEnabled is false
            || player.Equals(Owner.Player) is false
            || Blueprint.ResearchNeeded.Contains(research) is false
            || Owner.Lifecycle.IsCompleted is false)
            return;

        OnActorBirth(Owner);
    }

    /// <summary>
    /// A unit moved (a part of its move, with what it carried, see <see cref="Unit.Dragging"/>): when the periodic search
    /// acts on entering and one of them came into its area, or acts on leaving and one of them left it (its whole area
    /// when its owner moved or was carried), it runs at once, on this peer as on every other while the move applies
    /// (<see cref="Auras"/>), and its tracked entities follow what it found.
    /// </summary>
    public void OnUnitMoved(Unit unit)
    {
        if (Disabled || Owner.Lifecycle.IsCompleted is false || Owner.Lifecycle.IsBeingDestroyed
            || PeriodicActivation is not var (targets, effect)
            || GetPeriodicSearchEffect() is not { } search)
            return;

        var moved = unit.Dragging.Select(carried => carried.Entity).Prepend(unit).ToHashSet();
        var wholeArea = moved.Contains(Owner);
        var found = search.FoundTargets.OfType<Entity>().ToHashSet();
        var entered = search.TriggerFlags.Any(flag => flag.Equals(SearchTriggerFlag.AppliedOnEnter))
                      && found.Any(entity => TrackedEntities.Contains(entity) is false
                                             && (wholeArea || moved.Contains(entity)));
        var left = search.TriggerFlags.Any(flag => flag.Equals(SearchTriggerFlag.RemovedOnExit))
                   && TrackedEntities.Any(entity => found.Contains(entity) is false
                                                    && (wholeArea || moved.Contains(entity)));
        if ((entered || left) is false || ValidateActivation(targets, effect).IsValid is false)
            return;

        Execute(CreateFocus(targets, effect));
    }

    public void OnWhenActionEnded(Actor actor) => ActivatePeriodic(CountOnActionEnded(actor));

    public void OnPhaseStarted(TurnPhase phase) => ActivatePeriodic(OnPhaseChanged(phase,
        SearchTriggerFlag.AppliedOnPlanningPhaseStart, SearchTriggerFlag.AppliedOnActionPhaseStart));

    public void OnPhaseEnded(TurnPhase phase) => ActivatePeriodic(OnPhaseChanged(phase,
        SearchTriggerFlag.AppliedOnPlanningPhaseEnd, SearchTriggerFlag.AppliedOnActionPhaseEnd));

    /// <summary>The owner was destroyed: the periodic search's effects are reset.</summary>
    public void OnEntityDestroyed(Entity entity)
    {
        if (entity.Equals(Owner) is false)
            return;

        ResetPeriodicEffect();
    }

    private void ActivateAll(IEnumerable<(IList<ITarget> Targets, EffectId Effect)> activations)
    {
        foreach (var (targets, effect) in activations)
        {
            var (result, focus) = Activate(targets, effect);
            if (result.IsValid && focus is not null)
                RequestExecution(focus);
        }
    }

    private void ActivatePeriodic(int times)
    {
        for (var i = 0; i < times; i++)
        {
            if (PeriodicActivation is { } activation)
                ActivateAll([activation]);
        }
    }

    /// <summary>How many periodic activations the end of an actor's action triggers.</summary>
    private int CountOnActionEnded(Actor actor)
    {
        if (CanSearch is false || GetPeriodicSearchEffect() is not { } search)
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
        if (CanSearch is false || GetPeriodicSearchEffect() is not { } search)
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

    /// <summary>
    /// What the periodic search applied goes from those it no longer finds: what another passive of the kind still finds
    /// them with stays, but for a behaviour each owner has their own of (<see cref="Behaviour.BelongsTo"/>), of which this
    /// owner's goes.
    /// </summary>
    private void UpdateTrackedEntities(HashSet<Entity> newTrackedEntities, Search search)
    {
        foreach (var trackedEntity in TrackedEntities)
        {
            if (newTrackedEntities.Contains(trackedEntity))
                continue;

            var isTrackedByAnother = IsTrackedByAnotherPassive(trackedEntity);
            var behavioursToRemove = trackedEntity.Behaviours
                // History is null for behaviours not created by an effect chain (e.g. Buildable)
                .Where(behaviour => behaviour.History?.First.Id.Equals(search.Id) is true
                                    && (IsKeptApartByOwner(behaviour)
                                        ? Owner.Equals(behaviour.History.First.InitiatorEntity)
                                        : isTrackedByAnother is false))
                .ToList();

            foreach (var behaviour in behavioursToRemove)
                behaviour.Remove();
        }

        TrackedEntities.Clear();
        TrackedEntities.UnionWith(newTrackedEntities);
    }

    private static bool IsKeptApartByOwner(Behaviour behaviour)
        => behaviour.BelongsTo is not null && behaviour.Blueprint.HasSameInstanceForAllOwners is false;

    private bool IsTrackedByAnotherPassive(Entity entity) => Services.TrackedEntitiesByPassive
        .Where(kvp => kvp.Value.Contains(entity))
        .Select(kvp => kvp.Key)
        .Any(passive => passive.Blueprint.Id.Equals(Blueprint.Id) && ReferenceEquals(passive, this) is false);

    private Search? GetPeriodicSearchEffect() => Blueprint.PeriodicSearchEffect is null
        ? null
        : new EffectChain(Services.Effects(), Blueprint.PeriodicSearchEffect, [Owner], Owner.Player, Owner)
            { Ability = this }.Last as Search;

    private EffectChain GetEffect(IList<ITarget> targets, EffectId effectId)
        => new(Services.Effects(), effectId, targets, Owner.Player, Owner) { Ability = this };
}
