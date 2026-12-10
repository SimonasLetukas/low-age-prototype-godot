using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using LowAgeCommon.Extensions;
using Behaviour = LowAgeCore.Behaviour;

/// <summary>
/// View of a core <see cref="Core.Behaviour"/>, created when the behaviour is put on its entity: shows it and wires
/// its duration, triggers and the owner's destruction to the core behaviour; frees itself when it ended. Subclasses
/// add engine-side work once the behaviour started (<see cref="OnStarted"/>).
/// </summary>
public partial class BehaviourNode : Node2D, INodeFromBlueprint<Data.Behaviour>, IBehaviour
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
    public EffectChain? History => Behaviour.History;

    protected EntityNode Parent { get; private set; } = null!;
    protected GameContext Context => Parent.Context;
    protected bool IsBeingDestroyed => Behaviour.IsBeingDestroyed;

    private Data.Behaviour Blueprint { get; set; } = null!;

    private readonly IList<TriggerHandlerNode> _triggerHandlers = [];

    /// <summary>
    /// Creates the view of a core behaviour that was just put on the entity, as a child of the entity's behaviours.
    /// </summary>
    protected static TNode InstantiateAsChild<TNode>(string scenePath, Behaviour behaviour, Node parentNode,
        EntityNode parentEntity) where TNode : BehaviourNode
    {
        var node = CachedResources.Instantiate<TNode>(scenePath);
        parentNode.AddChild(node);
        node.Adopt(behaviour, parentEntity);
        return node;
    }

    public void SetBlueprint(Data.Behaviour blueprint)
    {
        Blueprint = blueprint;
        Description = Blueprint.Description;
        SpriteLocation = Blueprint.Sprite;
        Alignment = Blueprint.Alignment;
    }

    private void Adopt(Behaviour behaviour, EntityNode parentEntity)
    {
        Parent = parentEntity;
        Behaviour = behaviour;
        SetBlueprint(behaviour.Blueprint);
        Behaviour.Ended += OnEnded;
        Behaviour.Duration.Attach(Context.Game.Notifications, Parent.Entity);
        CurrentDuration = EndsAtNode.InstantiateAsChild(Behaviour.Duration, this, Parent);
        InitializeTriggers();

        CurrentDuration.Completed += OnDurationEnded;
        Context.EntityRegistry.EntityDestroyed += OnCoreEntityDestroyed;
    }

    /// <summary>
    /// Engine-side work once the core behaviour started (e.g. registering income, updating pathfinding).
    /// </summary>
    public virtual void OnStarted() { }

    public override void _ExitTree()
    {
        CurrentDuration.Completed -= OnDurationEnded;
        Context.EntityRegistry.EntityDestroyed -= OnCoreEntityDestroyed;

        DisposeTriggers();
        Behaviour.Ended -= OnEnded;

        base._ExitTree();
    }

    public EntityNode GetParentEntity() => Parent;

    public bool IsParentEntity(EntityNode entity) => Parent.InstanceId.Equals(entity.InstanceId);

    public void Remove() => Behaviour.Remove();

    private void InitializeTriggers()
    {
        var highestTiles = Context.Map
            .GetHighestTiles(Parent.EntityOccupyingPositions)
            .WhereNotNull()
            .ToList();

        foreach (var trigger in Blueprint.Triggers)
        {
            var triggerHandler = TriggerHandlerNode
                .Setup(trigger, Context)
                .With(Parent.Player)
                .With(highestTiles)
                .With(History!)
                .With(Parent);

            triggerHandler.Triggered += OnTriggered;
            _triggerHandlers.Add(triggerHandler);
        }
    }

    private void DisposeTriggers()
    {
        foreach (var triggerHandler in _triggerHandlers)
        {
            triggerHandler.Triggered -= OnTriggered;
            triggerHandler.Dispose();
        }
        _triggerHandlers.Clear();
    }

    private void OnEnded(Behaviour behaviour) => QueueFree();

    private void OnDurationEnded(EndsAtNode duration) => Behaviour.OnDurationEnded();

    private void OnTriggered() => Behaviour.OnTriggered();

    private void OnCoreEntityDestroyed(Core.Entity entity, Core.Entity? source, bool triggersOnDeathBehaviours) 
        => OnEntityDestroyed(entity.ToNode(), source?.ToNode(), triggersOnDeathBehaviours);

    private void OnEntityDestroyed(EntityNode entity, EntityNode? source, bool triggersOnDeathBehaviours)
    {
        if (entity.Equals(Parent) is false)
            return;

        Behaviour.OnOwnerDestroyed(triggersOnDeathBehaviours);
    }

    public override bool Equals(object? obj) => NodeFromBlueprint.Equals(this, obj);
    public override int GetHashCode() => NodeFromBlueprint.GetHashCode(this);

    public override string ToString() => $"{Blueprint.DisplayName} behaviour '{InstanceId}' on {Parent}";
}
