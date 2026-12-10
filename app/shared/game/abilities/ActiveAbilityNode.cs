using System;
using System.Collections.Generic;

/// <summary>
/// View of a core <see cref="ActiveAbility{TRequest,TFocus}"/>: turns the UI's requests into core requests, forwards
/// the turn flow and destruction notifications to it (subscribed here, where the order of handlers was set) and
/// passes its notifications on.
/// Note: since visualisation in-game is not needed, this abstract class has no node/scene. 
/// </summary>
public abstract partial class ActiveAbilityNode<TRequest, TFocus> : AbilityNode, IActiveAbilityNode
    where TRequest : IActiveAbilityRequest
    where TFocus : IActiveAbilityFocus
{
    public event Action<IActiveAbilityNode> ActivationsCancelled = delegate { };
    public event Action<IActiveAbilityFocus> FocusRemoved = delegate { };
    
    public bool IsActivated => Core.IsActivated;

    protected ActiveAbility<TRequest, TFocus> Core => (ActiveAbility<TRequest, TFocus>)Ability;
    protected IList<TFocus> FocusQueue => Core.FocusQueue;
    
    private TurnFlow<LowAgeCore.Actor> _turnFlow = null!;
    private EntityRegistry _registry = null!;
    
    public override void _Ready()
    {
        base._Ready();
        
        _turnFlow = Context.TurnFlow;
        _registry = Context.EntityRegistry;
        _turnFlow.PhaseEnded += OnPhaseEnded;
        _turnFlow.ActionEnded += OnActionEnded;
        _registry.EntityDestroyed += OnEntityDestroyed;
        Core.ExecutionRequested += OnCoreExecutionRequested;
        Core.ActivationsCancelled += OnActivationsCancelled;
        Core.FocusRemoved += OnFocusRemoved;
    }

    public override void _ExitTree()
    {
        _turnFlow.PhaseEnded -= OnPhaseEnded;
        _turnFlow.ActionEnded -= OnActionEnded;
        _registry.EntityDestroyed -= OnEntityDestroyed;
        Core.ExecutionRequested -= OnCoreExecutionRequested;
        Core.ActivationsCancelled -= OnActivationsCancelled;
        Core.FocusRemoved -= OnFocusRemoved;

        base._ExitTree();
    }

    public override ValidationResult Activate(IAbilityActivationRequest request) 
        => Core.Activate(ToCoreRequest(request)).Result;

    public void CancelActivations() => Core.CancelActivations();

    public void CancelActivation(IAbilityActivationRequest request) => Core.CancelActivation(ToCoreRequest(request));

    public override void OnExecutionRequested(IAbilityFocus focus)
    {
        if (focus is not TFocus typedFocus)
        {
            Log.Error(nameof(ActiveAbilityNode<,>), nameof(OnExecutionRequested), 
                $"Invalid {nameof(IAbilityFocus)} type. Expected '{typeof(TFocus).Name}', but got " +
                $"'{focus.GetType().Name}'");
            return;
        }

        Core.OnExecutionRequested(typedFocus);
    }

    /// <summary>The core request for a request from the UI.</summary>
    protected abstract TRequest ToCoreRequest(IAbilityActivationRequest request);

    private void OnPhaseEnded(int turn, TurnPhase phase) => Core.OnPhaseEnded(phase);

    private void OnActionEnded(LowAgeCore.Actor actor) => Core.OnActionEnded(actor);

    private void OnEntityDestroyed(LowAgeCore.Entity entity, LowAgeCore.Entity? source, bool triggersOnDeathBehaviours) 
        => Core.OnEntityDestroyed(entity);

    private void OnCoreExecutionRequested(TFocus focus) => RaiseExecutionRequested(focus);

    private void OnActivationsCancelled() => ActivationsCancelled(this);

    private void OnFocusRemoved(TFocus focus) => FocusRemoved(focus);
}
