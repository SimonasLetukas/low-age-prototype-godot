using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using LowAgeCommon.Extensions;
using LowAgeData.Domain.Behaviours;
using LowAgeData.Domain.Common;
using LowAgeData.Domain.Effects;
using Behaviour = LowAgeCore.Behaviours.Behaviour;

/// <summary>
/// Engine adapter of a core <see cref="LowAgeCore.Behaviours.Behaviour"/> (duration and stacking rules): wires its
/// duration, triggers and conditional effects to the game and ends it (subclasses add their own effects on ending).
/// </summary>
public partial class BehaviourNode : Node2D, INodeFromBlueprint<LowAgeData.Domain.Behaviours.Behaviour>, IBehaviour
{
    public BehaviourId BlueprintId => Blueprint.Id;
    public Guid InstanceId { get; set; } = Guid.NewGuid();
    public string Description { get; protected set; } = null!;
    public string? SpriteLocation { get; private set; }
    public Alignment Alignment { get; private set; } = null!;
    public bool CanResetDuration => Blueprint.CanResetDuration;
    public Guid? OwnerActorId { get; protected set; }
    public EndsAtNode CurrentDuration { get; private set; } = null!;
    public Behaviour Behaviour { get; private set; } = null!;
    public IReadOnlyCollection<Behaviour> Stack => Behaviour.Stack;
    public Effects History { get; protected set; } = null!;

    protected EntityNode Parent { get; set; } = null!;
    protected GameContext Context => Parent.Context;
    protected bool IsBeingDestroyed => Behaviour.IsBeingDestroyed;
    
    private LowAgeData.Domain.Behaviours.Behaviour Blueprint { get; set; } = null!;
    
    private readonly IList<TriggerHandler> _triggerHandlers = [];
    
    public void SetBlueprint(LowAgeData.Domain.Behaviours.Behaviour blueprint)
    {
        Blueprint = blueprint;
        Description = Blueprint.Description;
        SpriteLocation = Blueprint.Sprite;
        Alignment = Blueprint.Alignment;
        Behaviour = CreateBehaviour();
        CurrentDuration = EndsAtNode.InstantiateAsChild(Behaviour.Duration, this, Parent);
        InitializeTriggers();
        
        CurrentDuration.Completed += OnDurationEnded;
        EventBus.Instance.EntityDestroyed += OnEntityDestroyed;

        InitializeStackedBehaviours();
        CurrentDuration.ResetDuration();
    }

    /// <summary>
    /// Creates the core behaviour; subclasses with a more specific core behaviour override it.
    /// </summary>
    protected virtual Behaviour CreateBehaviour() => new(Blueprint);

    public override void _ExitTree()
    {
        CurrentDuration.Completed -= OnDurationEnded;
        EventBus.Instance.EntityDestroyed -= OnEntityDestroyed;
        
        DisposeTriggers();

        base._ExitTree();
    }
    
    public EntityNode GetParentEntity() => Parent;

    public bool IsParentEntity(EntityNode entity) => Parent.InstanceId.Equals(entity.InstanceId);

    public void Remove() => EndBehaviour(true);
    
    protected virtual void EndBehaviour(bool triggersOnDeathBehaviours) => Destroy();

    private void Destroy()
    {
        if (Log.DebugEnabled)
            Log.Info(nameof(BehaviourNode), nameof(Destroy), ToString());

        Behaviour.MarkDestroyed();
        QueueFree();
    }
    
    protected void HandleEffects(IList<EffectId> effects)
    {
        foreach (var effectId in effects)
        {
            var chain = new Effects(History, effectId, [Parent], Parent.Player, Parent);
            var validationResult = chain.ValidateLast();

            if (validationResult.IsValid is false)
            {
                if (Log.DebugEnabled)
                    Log.Info(nameof(BuffNode), nameof(HandleEffects), 
                        $"{this} failed to execute effect '{effectId}' because '{validationResult.Message}'.");
                
                continue;
            }
            
            chain.ExecuteLast();
        }
    }

    private void InitializeTriggers()
    {
        if (Log.VerboseDebugEnabled)
            Log.Info(nameof(BehaviourNode), nameof(InitializeTriggers), ToString());
        
        var highestTiles = Context.Map
            .GetHighestTiles(Parent.EntityOccupyingPositions)
            .WhereNotNull()
            .ToList();
        
        foreach (var trigger in Blueprint.Triggers)
        {
            var triggerHandler = TriggerHandler
                .Setup(trigger, Context)
                .With(Parent.Player)
                .With(highestTiles)
                .With(History)
                .With(Parent);

            triggerHandler.Triggered += OnTriggered;
            _triggerHandlers.Add(triggerHandler);
        }
    }

    private void DisposeTriggers()
    {
        if (Log.VerboseDebugEnabled)
            Log.Info(nameof(BehaviourNode), nameof(DisposeTriggers), ToString());
        
        foreach (var triggerHandler in _triggerHandlers)
        {
            triggerHandler.Triggered -= OnTriggered;
            triggerHandler.Dispose();
        }
        _triggerHandlers.Clear();
    }

    private void InitializeStackedBehaviours()
    {
        if (Log.VerboseDebugEnabled)
            Log.Info(nameof(BehaviourNode), nameof(InitializeStackedBehaviours), ToString());
        
        Behaviour.InitializeStack(Parent.Behaviours.GetAll().Select(behaviour => behaviour.Behaviour));
        
        if (Log.DebugEnabled && Blueprint.CanStack)
            Log.Info(nameof(BehaviourNode), nameof(InitializeStackedBehaviours), 
                $"{this} stack initialized. Current stack size: {Stack.Count}.");
    }
    
    public void OnBehaviourAdded(BehaviourNode addedBehaviour)
    {
        var outcome = Behaviour.OnBehaviourAdded(addedBehaviour.Behaviour);
        
        if (Log.VerboseDebugEnabled)
            Log.Info(nameof(BehaviourNode), nameof(OnBehaviourAdded), 
                $"Current: '{this}', added: '{addedBehaviour}', outcome: {outcome}, stack size: {Stack.Count}.");
        
        if (outcome is Behaviour.AddedOutcome.Ignored)
            return;
        
        if (outcome is Behaviour.AddedOutcome.AddedMustEnd)
            addedBehaviour.EndBehaviour(false);

        Behaviour.ResetDurationsAfterAdded();
    }
    
    protected virtual void OnDurationEnded(EndsAtNode duration)
    {
        if (IsBeingDestroyed)
            return;
        
        if (Log.DebugEnabled)
            Log.Info(nameof(BehaviourNode), nameof(OnDurationEnded), ToString());
        
        EndBehaviour(true);
    }
    
    private void OnTriggered()
    {
        if (IsBeingDestroyed)
            return;
        
        var removeOnConditionsMet = Blueprint.RemoveOnConditionsMet;
        
        if (Log.DebugEnabled)
            Log.Info(nameof(BehaviourNode), nameof(OnTriggered), 
                $"{this} conditions triggered ({nameof(removeOnConditionsMet)}: '{removeOnConditionsMet}').");
        
        HandleEffects(Blueprint.ConditionalEffects);
        
        if (removeOnConditionsMet)
            Destroy();
    }

    private void OnEntityDestroyed(EntityNode entity, EntityNode? source, bool triggersOnDeathBehaviours)
    {
        if (entity.Equals(Parent) is false)
            return;
     
        if (IsBeingDestroyed)
            return;
        
        if (Log.DebugEnabled)
            Log.Info(nameof(BehaviourNode), nameof(OnEntityDestroyed), 
                $"{this} parent destroyed by {source}");
        
        EndBehaviour(triggersOnDeathBehaviours);
    }

    public override bool Equals(object? obj) => NodeFromBlueprint.Equals(this, obj);
    public override int GetHashCode() => NodeFromBlueprint.GetHashCode(this);

    public override string ToString() => $"{Blueprint.DisplayName} behaviour '{InstanceId}' on {Parent}";
}
