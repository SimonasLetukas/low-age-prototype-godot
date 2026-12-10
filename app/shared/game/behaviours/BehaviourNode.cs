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
        CurrentDuration = EndsAtNode.InstantiateAsChild(Behaviour.Duration, this, Parent);
    }

    /// <summary>
    /// View work once the core behaviour started (the game-side work is the core's, <see cref="Behaviour.StartInGame"/>).
    /// </summary>
    public virtual void OnStarted() { }

    public override void _ExitTree()
    {
        Behaviour.Ended -= OnEnded;

        // Runs when the view is freed (end of the frame) on purpose; moves into the core's destruction processing, see
        // docs/claude/core-entity-model.md "Follow-ups".
        Behaviour.StopListening();

        base._ExitTree();
    }

    public EntityNode GetParentEntity() => Parent;

    public bool IsParentEntity(EntityNode entity) => Parent.InstanceId.Equals(entity.InstanceId);

    public void Remove() => Behaviour.Remove();

    private void OnEnded(Behaviour behaviour) => QueueFree();

    public override bool Equals(object? obj) => NodeFromBlueprint.Equals(this, obj);
    public override int GetHashCode() => NodeFromBlueprint.GetHashCode(this);

    public override string ToString() => $"{Blueprint.DisplayName} behaviour '{InstanceId}' on {Parent}";
}
