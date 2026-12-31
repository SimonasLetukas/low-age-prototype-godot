namespace LowAgeCore;

/// <summary>
/// An ability its owner's player activates (with a cost, an action and a queue of focuses): activating validates the
/// request, cancels the same request, reserves the action and consumable resources and queues a focus; the
/// <see cref="ActiveAbilityLifecycle{TRequest,TFocus}"/> then requests, pays, executes and requeues the focuses.
/// Subclasses provide the type-specific steps.
/// </summary>
public abstract class ActiveAbility<TRequest, TFocus> : Ability, IActiveAbilityHost<TRequest, TFocus>
    where TRequest : IActiveAbilityRequest
    where TFocus : IActiveAbilityFocus
{
    /// <summary>A focus should be executed by every peer (sent as a game event).</summary>
    public event Action<TFocus> ExecutionRequested = delegate { };
    public event Action ActivationsCancelled = delegate { };
    public event Action<TFocus> FocusRemoved = delegate { };

    public IList<TFocus> FocusQueue { get; } = new List<TFocus>();
    public override bool IsActivated => FocusQueue.Any();

    /// <inheritdoc/>
    public override AbilityProgress? Progress
    {
        get
        {
            if (FocusQueue.FirstOrDefault(focus => HasExecuted(focus) is false) is not { } focus)
                return null;

            var cost = CostOf(focus);
            return new AbilityProgress(TurnsToPay(cost, focus.NonConsumableResourcesPaidSoFar),
                Services.Resources.GetNonConsumableResources(cost), focus.NonConsumableResourcesPaidSoFar);
        }
    }

    /// <summary>What the focus costs in all: the ability's own cost by default.</summary>
    protected virtual IList<Payment> CostOf(TFocus focus) => Blueprint.Cost;

    public override bool HoldsSharedFoci => FocusQueue.Any(IsPaidByEveryPeer);

    /// <summary>Its activations not sent yet are cancelled (refunded), then it stops listening.</summary>
    public override void LeaveOwner()
    {
        CancelActivations();
        base.LeaveOwner();
    }

    /// <summary>Whether activating takes the owner's ability action.</summary>
    public override bool CasterConsumesAction => true;

    /// <summary>Whether activating it for a request it is activated for already replaces that activation.</summary>
    protected virtual bool ReplacesTheSameActivation => true;

    protected static ValidationResult DisabledRefusal => ValidationResult.Invalid("Ability is disabled.");

    private ActiveAbilityLifecycle<TRequest, TFocus> Lifecycle => _lifecycle ??= CreateLifecycle();
    private ActiveAbilityLifecycle<TRequest, TFocus>? _lifecycle;

    protected ActiveAbility(Data.Ability blueprint, IResourceService resources) : base(blueprint, resources)
    {
    }

    public (ValidationResult Result, TFocus? Focus) Activate(TRequest request)
    {
        if (Disabled)
            return (DisabledRefusal, default);

        var validationResult = ValidateActivation(request);
        if (validationResult.IsValid is false)
            return (validationResult, default);

        if (ReplacesTheSameActivation)
            CancelActivation(request);
        var reservation = HandleReservation(request);

        var focus = CreateFocus(request, reservation);
        FocusQueue.Add(focus);

        return (ValidationResult.Valid, focus);
    }

    public override void CancelActivations() => Lifecycle.CancelActivations();

    /// <inheritdoc/>
    internal override void TakeOverWork(Ability from)
    {
        if (from is not ActiveAbility<TRequest, TFocus> old)
            return;

        foreach (var focus in old.FocusQueue)
            OnFocusTakenOver(focus, from);
        Lifecycle.TakeOver(old.Lifecycle);
    }

    /// <summary>What the ability type keeps besides the focus of the ability it is taken over from.</summary>
    protected virtual void OnFocusTakenOver(TFocus focus, Ability from)
    {
    }

    /// <summary>Cancels the focus of the request (if queued), refunding what applies.</summary>
    public abstract void CancelActivation(TRequest request);

    /// <summary>
    /// Disabled, its focuses still to execute are cancelled (refunded); an executed one stays spent until its phase's
    /// clean-up (see <see cref="ActiveAbilityLifecycle{TRequest,TFocus}.CancelPendingActivations"/>).
    /// </summary>
    public override void SetDisabled(bool disabled)
    {
        base.SetDisabled(disabled);

        if (Disabled)
            Lifecycle.CancelPendingActivations();
    }

    public abstract ValidationResult ValidateActivation(TRequest request);

    /// <summary>
    /// Reserves the consumable resources and (when it takes it) the owner's action (<see cref="ReserveAction"/>), marking
    /// the owner as working on the ability.
    /// </summary>
    public virtual AbilityReservationResult HandleReservation(TRequest request)
    {
        var reservedConsumableResources = ReserveResources(request);

        var actionWasReserved = CasterConsumesAction && ReserveAction();

        return new AbilityReservationResult
        {
            PlayerStableId = Owner.Player.StableId,
            ActionWasReserved = actionWasReserved,
            ReservedConsumableResources = reservedConsumableResources
        };
    }

    /// <summary>
    /// The owner works on the ability, which takes its ability action (once, however many activations are queued).
    /// </summary>
    /// <returns>Whether an action was taken.</returns>
    protected virtual bool ReserveAction()
    {
        if (Owner.AddWorkingOnAbility(this, Blueprint.TurnPhase, CasterConsumesAction) is false)
            return false;

        Owner.ActionEconomy.UsedAbilityAction();
        return true;
    }

    public abstract TRequest ToActivationRequest(TFocus focus, bool forRequeue);

    /// <summary>Requests the execution of every queued focus (see the lifecycle).</summary>
    public void RequestExecution() => Lifecycle.RequestExecution();

    public virtual void RequestExecution(TFocus focus) => ExecutionRequested(focus);

    /// <summary>
    /// A focus arrived to be executed: the queued one when this peer activated it (of equal ones, one still to execute),
    /// unless it was cancelled here while its execution was on its way.
    /// </summary>
    public void OnExecutionRequested(TFocus focus)
    {
        var isQueued = FocusQueue.Contains(focus);
        if (isQueued)
            focus = FocusQueue.FirstOrDefault(f => f.Equals(focus) && HasExecuted(f) is false)
                    ?? FocusQueue.First(f => f.Equals(focus));
        else
        {
            focus = (TFocus)focus.Copy();
            FocusQueue.Add(focus);
        }

        Lifecycle.OnExecutionRequested(focus, wasCancelledHere: isQueued is false);
    }

    public override void Execute(IAbilityFocus focus)
    {
        if (focus is TFocus typedFocus)
            OnExecutionRequested(typedFocus);
    }

    public abstract bool ExecutePostPaymentAndDetermineIfPaymentCompleted(TFocus focus);

    public abstract void ExecuteFocus(TFocus focus);

    /// <summary>Relevant for abilities that allow helpers.</summary>
    public virtual bool WasAlreadyCompleted(TFocus focus) => false;

    public void RemoveFocus(TFocus focus) => Lifecycle.RemoveFocus(focus);

    /// <inheritdoc cref="ActiveAbilityLifecycle{TRequest,TFocus}.IsPaidByEveryPeer"/>
    protected bool IsPaidByEveryPeer(TFocus focus) => Lifecycle.IsPaidByEveryPeer(focus);

    /// <summary>
    /// Whether the queued focus has executed: it stays queued, spent, until its phase's clean-up (its owner still
    /// working on it), even when its own effects destroyed its target.
    /// </summary>
    public bool HasExecuted(TFocus focus) => Lifecycle.HasExecuted(focus);

    /// <summary>
    /// Listens to phase and action ends and destroyed entities, sends its execution requests through the game, then
    /// its cooldown counts down.
    /// </summary>
    public override void Attach()
    {
        var notifications = Notifications;
        notifications.Turns.WhenPhaseEnded += OnTurnWhenPhaseEnded;
        notifications.Turns.WhenActionEnded += OnWhenActionEnded;
        notifications.Entities.EntityDestroyed += OnRegistryEntityDestroyed;
        ExecutionRequested += OnOwnExecutionRequested;
        AttachOwn(notifications);
        Cooldown.Attach(notifications, Owner);
    }

    public override void Detach()
    {
        if (Services.Notifications is not { } notifications)
            return;

        notifications.Turns.WhenPhaseEnded -= OnTurnWhenPhaseEnded;
        notifications.Turns.WhenActionEnded -= OnWhenActionEnded;
        notifications.Entities.EntityDestroyed -= OnRegistryEntityDestroyed;
        ExecutionRequested -= OnOwnExecutionRequested;
        DetachOwn(notifications);
        Cooldown.Detach();
    }

    /// <summary>What the ability type listens to in addition (after the common notifications).</summary>
    protected virtual void AttachOwn(GameNotifications notifications)
    {
    }

    protected virtual void DetachOwn(GameNotifications notifications)
    {
    }

    private void OnTurnWhenPhaseEnded(int turn, TurnPhase phase) => OnPhaseEnded(phase);

    private void OnRegistryEntityDestroyed(Entity entity, Entity? source, bool triggersOnDeathBehaviours)
        => OnEntityDestroyed(entity);

    private void OnOwnExecutionRequested(TFocus focus) => RequestExecutionByAll(focus);

    public void OnPhaseEnded(TurnPhase phase) => Lifecycle.OnPhaseEnded(phase);

    public void OnWhenActionEnded(Actor actor)
    {
        if (Owner.Equals(actor) is false)
            return;

        Lifecycle.OnOwnerActionEnded();
    }

    /// <summary>The owner was destroyed: its activations are cancelled.</summary>
    public virtual void OnEntityDestroyed(Entity entity)
    {
        if (entity is not Actor actor || Owner.Equals(actor) is false || WorkIsTakenOver)
            return;

        CancelActivations();
    }

    /// <summary>Gives the owner its ability action back (unless it still works on something).</summary>
    public virtual void RefundAction() => Owner.RestoreActionEconomy(Services.CurrentPhase(), true);

    protected void RefundResources(IList<Payment> resources)
        => Services.Resources.RequestPayment(Owner.Player, resources, true);

    protected abstract IList<Payment> ReserveResources(TRequest request);

    /// <summary>Pays the ability's own consumable cost.</summary>
    protected IList<Payment> ReserveConsumableCost()
    {
        Services.Resources.RequestPayment(Owner.Player, ConsumableCost, false);
        return ConsumableCost;
    }

    /// <summary>
    /// Whether the focus's request pays the consumable cost: as the focus did when it was activated; queued again, only
    /// when it has executed (a loop starting anew), not while its cost over several turns is still being paid.
    /// </summary>
    protected bool PaysConsumableCost(TFocus focus, bool forRequeue) => forRequeue
        ? HasExecuted(focus)
        : focus.Reservation.ReservedConsumableResources.Any();

    protected abstract TFocus CreateFocus(TRequest request, AbilityReservationResult reservation);

    void IActiveAbilityHost<TRequest, TFocus>.StopWorkingOn() => Owner.RemoveWorkingOnAbility(this);

    private ActiveAbilityLifecycle<TRequest, TFocus> CreateLifecycle()
    {
        var lifecycle = new ActiveAbilityLifecycle<TRequest, TFocus>(this, this, FocusQueue,
            () => Services.Perspective()!.StableId, () => Services.LoadingSavedGame());
        lifecycle.ActivationsCancelled += () => ActivationsCancelled();
        lifecycle.FocusRemoved += focus => FocusRemoved(focus);
        return lifecycle;
    }
}
