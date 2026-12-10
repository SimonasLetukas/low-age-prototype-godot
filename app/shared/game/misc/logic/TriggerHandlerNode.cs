using System;
using System.Collections.Generic;

/// <summary>
/// Adapter of the core <see cref="TriggerHandler"/>: forwards the phase-start, entity-destroyed and
/// resources-updated notifications to it.
/// </summary>
public sealed class TriggerHandlerNode : IDisposable
{
    public event Action Triggered = delegate { };
    
    public static TriggerHandlerNode Setup(Trigger trigger, GameContext context) => new(trigger, context);

    private readonly ValidationHandlerNode _validation;
    private readonly TriggerHandler _handler;
    private bool _disposed;

    private readonly IResourceService _resources;

    private readonly EntityRegistry _registry;
    private readonly TurnFlow<Core.Actor> _turnFlow;

    private TriggerHandlerNode(Trigger trigger, GameContext context)
    {
        _validation = ValidationHandlerNode.Validate(trigger.Validators, context);
        _handler = TriggerHandler.Setup(trigger, _validation.ToCore());
        _handler.Triggered += OnTriggered;
        
        _turnFlow = context.TurnFlow;
        _registry = context.EntityRegistry;
        _turnFlow.PhaseStarted += OnPhaseStarted;
        _registry.EntityDestroyed += OnCoreEntityDestroyed;
        _resources = context.Resources;
        _resources.PlayerResourcesUpdated += OnPlayerResourcesUpdated;
    }

    public void Dispose()
    {
        if (_disposed) 
            return;
        
        _turnFlow.PhaseStarted -= OnPhaseStarted;
        _registry.EntityDestroyed -= OnCoreEntityDestroyed;
        _resources.PlayerResourcesUpdated -= OnPlayerResourcesUpdated;
        _handler.Triggered -= OnTriggered;

        _disposed = true;
    }

    public TriggerHandlerNode With(Player playerSource)
    {
        _handler.With(playerSource);
        return this;
    }

    public TriggerHandlerNode With(IEnumerable<ITargetable> targetSource)
    {
        _validation.With(targetSource);
        return this;
    }

    public TriggerHandlerNode With(EffectChain effectHistorySource)
    {
        _handler.With(effectHistorySource, validator => _validation.SearchResult(validator, effectHistorySource));
        return this;
    }

    /// <summary>
    /// The entity the trigger listens on (kept for the callers; the core trigger does not need it).
    /// </summary>
    public TriggerHandlerNode With(EntityNode entitySource) => this;

    private void OnPhaseStarted(int turn, TurnPhase phase) => _handler.OnPhaseStarted(phase);

    private void OnCoreEntityDestroyed(Core.Entity entity, Core.Entity? source, bool triggersOnDeathBehaviours) 
        => OnEntityDestroyed(entity.ToNode(), source?.ToNode(), triggersOnDeathBehaviours);

    private void OnEntityDestroyed(EntityNode entity, EntityNode? source, bool triggersOnDeathBehaviours) 
        => _handler.OnEntityDestroyed(entity.Entity);

    private void OnPlayerResourcesUpdated(Player player, IList<Payment> currentStockpile) 
        => _handler.OnPlayerResourcesUpdated(player);

    private void OnTriggered() => Triggered();
}
