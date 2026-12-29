using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using LowAgeCommon.Extensions;
using LowAgeVisualData;
using Behaviour = LowAgeCore.Behaviour;

/// <summary>
/// The view of a core <see cref="Core.Behaviour"/> on its entity, one per behaviour, created when the core puts the
/// behaviour on the entity and freed when it ends: what the behaviour shows on the entity in the world (animations,
/// overlays) lives here, and the entity panels read it for the behaviour boxes. The rules are the core behaviour's.
/// With a <see cref="Link"/> in its visual, it draws the line between its entity and the one it links it to
/// (<see cref="LinkedTo"/>). A behaviour type gets a subclass only for view work of its own (<see cref="OnStarted"/>,
/// e.g. building progress, a changing description); every other type uses this class.
/// </summary>
public partial class BehaviourNode : Node2D, INodeFromBlueprint<Data.Behaviour>, IBehaviour
{
    private const string ScenePath = @"res://app/shared/game/behaviours/BehaviourNode.tscn";

    /// <summary>The view of a behaviour type without view work of its own.</summary>
    public static BehaviourNode InstantiateAsChild(Behaviour behaviour, Node parentNode, EntityNode parentEntity)
        => InstantiateAsChild<BehaviourNode>(ScenePath, behaviour, parentNode, parentEntity);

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

    /// <summary>What its box counts: its stacks when there are several (types counting something else say so).</summary>
    public virtual int? Counter => Behaviour.Count > 1 ? Behaviour.Count : null;

    /// <summary>Its count changed (see <see cref="Core.Behaviour.Count"/>): its box shows it anew.</summary>
    public event Action Changed = delegate { };

    protected EntityNode Parent { get; private set; } = null!;
    protected GameContext Context => Parent.Context;
    protected bool IsBeingDestroyed => Behaviour.IsBeingDestroyed;

    /// <summary>The entity its line is drawn to: whose behaviour it is (<see cref="Core.Behaviour.BelongsTo"/>).</summary>
    protected virtual Core.Entity? LinkedTo => Behaviour.BelongsTo;

    private Data.Behaviour Blueprint { get; set; } = null!;
    private LinkLine? _linkLine;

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
        SpriteLocation = VisualData.Instance.Of(Blueprint.Id)?.Look.Image;
        Alignment = Blueprint.Alignment;
    }

    private void Adopt(Behaviour behaviour, EntityNode parentEntity)
    {
        Parent = parentEntity;
        Behaviour = behaviour;
        SetBlueprint(behaviour.Blueprint);
        Behaviour.Ended += OnEnded;
        Behaviour.CountChanged += OnCoreCountChanged;
        CurrentDuration = EndsAtNode.InstantiateAsChild(Behaviour.Duration, this, Parent);
    }

    /// <summary>View work once its count changed (e.g. a description saying it), before its box shows it anew.</summary>
    protected virtual void OnCountChanged() { }

    private void OnCoreCountChanged(Behaviour behaviour)
    {
        OnCountChanged();
        Changed();
    }

    /// <summary>
    /// View work once the core behaviour started (the game-side work is the core's, <see cref="Behaviour.StartInGame"/>).
    /// </summary>
    public virtual void OnStarted()
    {
        if (VisualData.Instance.Of(BlueprintId)?.Link is not { } link)
            return;

        _linkLine = new LinkLine(link, Parent);
        SetProcess(true);
    }

    public override void _Ready()
    {
        base._Ready();
        SetProcess(false);
    }

    public override void _Process(double delta) => _linkLine?.Update(LinkedTo?.ToNode());

    public override void _ExitTree()
    {
        _linkLine?.Free();
        _linkLine = null;
        Behaviour.Ended -= OnEnded;
        Behaviour.CountChanged -= OnCoreCountChanged;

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
