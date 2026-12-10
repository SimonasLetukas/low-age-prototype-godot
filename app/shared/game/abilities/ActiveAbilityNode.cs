using System;
using System.Collections.Generic;
using System.Linq;
using LowAgeCommon.Extensions;
using Newtonsoft.Json;

/// <summary>
/// Note: since visualisation in-game is not needed, this abstract class has no node/scene. 
/// </summary>
public abstract partial class ActiveAbilityNode<
    TActivationRequest, 
    TPreProcessingResult, 
    TFocus> 
    : AbilityNode<TActivationRequest, TPreProcessingResult, TFocus>, IActiveAbilityNode
    where TActivationRequest : IConsumableAbilityActivationRequest
    where TPreProcessingResult : IActiveAbilityActivationPreProcessingResult
    where TFocus : IActiveAbilityFocus
{
    public event Action<IActiveAbilityNode> ActivationsCancelled = delegate { };
    public event Action<IActiveAbilityFocus> FocusRemoved = delegate { };
    
    public bool IsActivated => Lifecycle.IsActivated;
    
    protected bool CasterConsumesAction { get; set; } = true;

    private ActiveAbilityLifecycle<TActivationRequest, TFocus> Lifecycle => _lifecycle ??= CreateLifecycle();
    private ActiveAbilityLifecycle<TActivationRequest, TFocus>? _lifecycle;
    
    private TurnFlow<Core.Actor> _turnFlow = null!;
    private EntityRegistry _registry = null!;

    public override void _Ready()
    {
        base._Ready();
        
        _turnFlow = Context.TurnFlow;
        _registry = Context.EntityRegistry;
        _turnFlow.PhaseEnded += OnPhaseEnded;
        _turnFlow.ActionEnded += OnCoreActionEnded;
        _registry.EntityDestroyed += OnCoreOwnerActorDestroyed;
    }

    public override void _ExitTree()
    {
        _turnFlow.PhaseEnded -= OnPhaseEnded;
        _turnFlow.ActionEnded -= OnCoreActionEnded;
        _registry.EntityDestroyed -= OnCoreOwnerActorDestroyed;

        if (_lifecycle is not null)
        {
            _lifecycle.ActivationsCancelled -= OnActivationsCancelled;
            _lifecycle.FocusRemoved -= OnFocusRemoved;
        }

        base._ExitTree();
    }

    private ActiveAbilityLifecycle<TActivationRequest, TFocus> CreateLifecycle()
    {
        var lifecycle = new ActiveAbilityLifecycle<TActivationRequest, TFocus>(new Host(this), Ability, 
            OwnerActor.Actor, FocusQueue, Context.Resources, () => Context.Session.Perspective!.StableId, 
            () => Context.Session.LoadingSavedGame);
        lifecycle.ActivationsCancelled += OnActivationsCancelled;
        lifecycle.FocusRemoved += OnFocusRemoved;
        return lifecycle;
    }

    public void CancelActivations() => Lifecycle.CancelActivations();

    public void CancelActivation(IAbilityActivationRequest request)
    {
        if (request is not TActivationRequest typedRequest)
        {
            Log.Error(nameof(ActiveAbilityNode<,,>), nameof(CancelActivation), 
                $"Invalid {nameof(IAbilityActivationRequest)} type. Expected " +
                        $"'{typeof(TActivationRequest).Name}', but got '{request.GetType().Name}'");
            return;
        }

        CancelActivation(typedRequest);
    }
    
    public override void SetDisabled(bool disabled)
    {
        base.SetDisabled(disabled);

        if (Disabled)
            CancelActivations();
    }
    
    protected abstract void CancelActivation(TActivationRequest request);

    /// <summary>
    /// The activation request a focus came from (to cancel it, or to activate it again when requeued).
    /// </summary>
    protected abstract TActivationRequest ToActivationRequest(TFocus focus, bool forRequeue);

    protected void RefundAction()
    {
        var currentPhase = Context.Turns.CurrentPhase;
        OwnerActor.RestoreActionEconomy(currentPhase, true);

        if (currentPhase.Equals(TurnPhase.Action))
        {
            // TODO re-add into the initiative queue calculation if the actor isn't already part of the
            // initiative queue (i.e. it's its turn), or just always recalculate for each such instance.
            // Think of how to handle this in the multiplayer, maybe this does not need to be sent over 
            // the multiplayer because each client will handle the ability execution anyway, during which
            // the work would be cancelled.
            // Alternatively, just move the initiative queue creation to always happen one step after
            // ability executions.
        }
    }

    protected void RefundResources(IList<Payment> resources)
    {
        Context.Resources.RequestPayment(OwnerActor.Player, resources, true);
    }

    protected override TPreProcessingResult PreProcessActivation(TActivationRequest request)
    {
        CancelActivation(request);
        var reservation = HandleReservation(request);
        return CreatePreProcessingResult(request, reservation);
    }

    protected virtual AbilityReservationResult HandleReservation(TActivationRequest request)
    {
        var reservedConsumableResources = ReserveResources(request);
        
        var actionWasReserved = false;
        if (CasterConsumesAction && OwnerActor.AddWorkingOnAbility(this, TurnPhase, CasterConsumesAction))
        {
            OwnerActor.ActionEconomy.UsedAbilityAction();
            actionWasReserved = true;
        }
        
        var reservation = new AbilityReservationResult
        {
            PlayerStableId = OwnerActor.Player.StableId,
            ActionWasReserved = actionWasReserved,
            ReservedConsumableResources = reservedConsumableResources
        };
        
        if (Log.DebugEnabled)
            Log.Info(nameof(ActiveAbilityNode<,,>), nameof(HandleReservation), 
                $"{OwnerActor} finishing to reserve with result '{JsonConvert.SerializeObject(reservation)}'");
        
        return reservation;
    }
    
    protected abstract IList<Payment> ReserveResources(TActivationRequest request);

    protected IList<Payment> ReserveResources()
    {
        Context.Resources.RequestPayment(OwnerActor.Player, ConsumableCost, false);
        return ConsumableCost;
    }
    
    protected abstract TPreProcessingResult CreatePreProcessingResult(TActivationRequest request, 
        AbilityReservationResult reservation);

    protected override void RequestExecution() => Lifecycle.RequestExecution();

    protected override void OnExecutionRequested(TFocus focus) => Lifecycle.OnExecutionRequested(focus);

    /// <inheritdoc cref="ActiveAbilityLifecycle{TRequest,TFocus}.ExecuteNonConsumablePayment"/>
    protected void ExecuteNonConsumablePayment(TFocus focus, IList<Payment>? nonConsumableCost) 
        => Lifecycle.ExecuteNonConsumablePayment(focus, nonConsumableCost);
    
    protected abstract bool ExecutePostPaymentAndDetermineIfPaymentCompleted(TFocus focus);

    protected void RemoveFocus(TFocus focus) => Lifecycle.RemoveFocus(focus);

    /// <summary>
    /// Relevant for abilities that allow helpers.
    /// </summary>
    protected virtual bool WasAlreadyCompleted(TFocus focus) => false;

    private void OnPhaseEnded(int turn, TurnPhase currentPhase) => Lifecycle.OnPhaseEnded(currentPhase);

    private void OnCoreActionEnded(Core.Actor actor) => OnActionEnded((ActorNode)actor.ToNode());

    private void OnActionEnded(ActorNode actor)
    {
        if (OwnerActor.Equals(actor) is false)
            return;
        
        Lifecycle.OnOwnerActionEnded();
    }

    private void OnActivationsCancelled() => ActivationsCancelled(this);

    private void OnFocusRemoved(TFocus focus) => FocusRemoved(focus);
    
    private void OnCoreOwnerActorDestroyed(Core.Entity entity, Core.Entity? source, bool triggersOnDeathBehaviours) 
        => OnOwnerActorDestroyed(entity.ToNode(), source?.ToNode(), triggersOnDeathBehaviours);

    private void OnOwnerActorDestroyed(EntityNode entity, EntityNode? source, bool triggersOnDeathBehaviours)
    {
        if (entity is not ActorNode actor)
            return;

        if (OwnerActor.Equals(actor) is false)
            return;
        
        CancelActivations();
    }

    /// <summary>
    /// The node's type-specific steps, for the core lifecycle.
    /// </summary>
    private class Host(ActiveAbilityNode<TActivationRequest, TPreProcessingResult, TFocus> node) 
        : IActiveAbilityHost<TActivationRequest, TFocus>
    {
        public ValidationResult ValidateActivation(TActivationRequest request) => node.ValidateActivation(request);
        public AbilityReservationResult HandleReservation(TActivationRequest request) => node.HandleReservation(request);
        public void CancelActivation(TActivationRequest request) => node.CancelActivation(request);
        public TActivationRequest ToActivationRequest(TFocus focus, bool forRequeue) 
            => node.ToActivationRequest(focus, forRequeue);
        public void RequestExecution(TFocus focus) => node.RequestExecution(focus);
        public bool ExecutePostPaymentAndDetermineIfPaymentCompleted(TFocus focus) 
            => node.ExecutePostPaymentAndDetermineIfPaymentCompleted(focus);
        public void ExecuteFocus(TFocus focus) => node.ExecuteFocus(focus);
        public bool WasAlreadyCompleted(TFocus focus) => node.WasAlreadyCompleted(focus);
        public void StopWorkingOn() => node.OwnerActor.RemoveWorkingOnAbility(node);
        public void RefundAction() => node.RefundAction();
    }
}

public interface IConsumableAbilityActivationRequest : IAbilityActivationRequest
{
    bool IsRequeued { get; init; }
    bool UseConsumableResources { get; init; }
}

public interface IActiveAbilityActivationPreProcessingResult : IAbilityActivationPreProcessingResult
{
    AbilityReservationResult Reservation { get; init; }
}