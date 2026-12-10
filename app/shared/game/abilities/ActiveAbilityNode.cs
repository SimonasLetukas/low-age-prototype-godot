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
    
    public override void _Ready()
    {
        base._Ready();
        
        Core.ActivationsCancelled += OnActivationsCancelled;
        Core.FocusRemoved += OnFocusRemoved;
    }

    public override void _ExitTree()
    {
        Core.ActivationsCancelled -= OnActivationsCancelled;
        Core.FocusRemoved -= OnFocusRemoved;

        // Runs when the view is freed (end of the frame) on purpose; moves into the core's destruction processing, see
        // docs/claude/core-entity-model.md "Follow-ups".
        Core.Detach();

        base._ExitTree();
    }

    public override ValidationResult Activate(IAbilityActivationRequest request) 
        => Core.Activate(ToCoreRequest(request)).Result;

    public void CancelActivations() => Core.CancelActivations();

    public void CancelActivation(IAbilityActivationRequest request) => Core.CancelActivation(ToCoreRequest(request));

    /// <summary>The core request for a request from the UI.</summary>
    protected abstract TRequest ToCoreRequest(IAbilityActivationRequest request);

    private void OnActivationsCancelled() => ActivationsCancelled(this);

    private void OnFocusRemoved(TFocus focus) => FocusRemoved(focus);
}
