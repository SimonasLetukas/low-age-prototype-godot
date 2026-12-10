using Godot;
using System;
using EndsAt = LowAgeCore.EndsAt;

/// <summary>
/// Engine adapter of a core <see cref="EndsAt"/> (a behaviour's duration or an ability's cooldown): forwards the
/// phase/action/destruction notifications that count it down. It stays a node so that it subscribes to them at the
/// same point in the scene tree lifecycle as before (handler order matters for deterministic replays).
/// </summary>
public partial class EndsAtNode : Node2D, INodeFromBlueprint<Data.EndsAt>, IComparable<EndsAtNode>
{
    public const string ScenePath = @"res://app/shared/game/misc/EndsAtNode.tscn";
    public static EndsAtNode Instance() => CachedResources.Instantiate<EndsAtNode>(ScenePath);
    public static EndsAtNode InstantiateAsChild(Data.EndsAt blueprint, Node parentNode, EntityNode ownerEntity)
    {
        var endsAt = Instance();
        endsAt.OwnerEntity = ownerEntity;
        parentNode.AddChild(endsAt);
        endsAt.SetBlueprint(blueprint);
        return endsAt;
    }
    
    /// <summary>
    /// Adapts a core <see cref="EndsAt"/> owned by another core object (e.g. a behaviour's duration).
    /// </summary>
    public static EndsAtNode InstantiateAsChild(EndsAt endsAt, Node parentNode, EntityNode ownerEntity)
    {
        var node = Instance();
        node.OwnerEntity = ownerEntity;
        parentNode.AddChild(node);
        node.Adapt(endsAt);
        return node;
    }

    public event Action<EndsAtNode> Updated = delegate { };
    public event Action<EndsAtNode> Completed = delegate { };

    public Guid InstanceId { get; set; } = Guid.NewGuid();
    
    public EndsAt EndsAt { get; private set; } = null!;

    private EntityNode OwnerEntity { get; set; } = null!;

    private TurnFlow<Core.Actor> _turnFlow = null!;
    private EntityRegistry _registry = null!;

    public override void _Ready()
    {
        base._Ready();

        _turnFlow = OwnerEntity.Context.TurnFlow;
        _registry = OwnerEntity.Context.EntityRegistry;
        _turnFlow.PhaseStarted += OnPhaseStarted;
        _turnFlow.PhaseEnded += OnPhaseEnded;
        _turnFlow.ActionStarted += OnCoreActionStarted;
        _turnFlow.ActionEnded += OnCoreActionEnded;
        _registry.EntityDestroyed += OnCoreEntityDestroyed;
    }

    public override void _ExitTree()
    {
        _turnFlow.PhaseStarted -= OnPhaseStarted;
        _turnFlow.PhaseEnded -= OnPhaseEnded;
        _turnFlow.ActionStarted -= OnCoreActionStarted;
        _turnFlow.ActionEnded -= OnCoreActionEnded;
        _registry.EntityDestroyed -= OnCoreEntityDestroyed;

        if (EndsAt is not null)
        {
            EndsAt.Updated -= OnEndsAtUpdated;
            EndsAt.Completed -= OnEndsAtCompleted;
        }
        
        base._ExitTree();
    }

    public void SetBlueprint(Data.EndsAt endsAt) => Adapt(new EndsAt(endsAt));

    private void Adapt(EndsAt endsAt)
    {
        EndsAt = endsAt;
        EndsAt.Updated += OnEndsAtUpdated;
        EndsAt.Completed += OnEndsAtCompleted;
    }

    /// <inheritdoc cref="Core.EndsAt.DurationIsFullyReset"/>
    public bool DurationIsFullyReset() => EndsAt.DurationIsFullyReset();

    /// <inheritdoc cref="Core.EndsAt.ResetDuration"/>
    public void ResetDuration() => EndsAt.ResetDuration();

    /// <inheritdoc cref="Core.EndsAt.HasCompleted"/>
    public bool HasCompleted() => EndsAt.HasCompleted();

    /// <inheritdoc cref="Core.EndsAt.HasDuration"/>
    public bool HasDuration() => EndsAt.HasDuration();

    public string GetText(bool current = true, bool capitalizeFirstLetter = false, bool cooldownPhrasing = true) 
        => EndsAt.GetText(current, capitalizeFirstLetter, cooldownPhrasing);

    public string GetCounterOrEmpty(bool current = true) => EndsAt.GetCounterOrEmpty(current);
    
    public override bool Equals(object? obj) => NodeFromBlueprint.Equals(this, obj);
    public override int GetHashCode() => NodeFromBlueprint.GetHashCode(this);

    public int CompareTo(EndsAtNode? other)
    {
        if (ReferenceEquals(this, other)) return 0;
        if (other is null) return 1;
        return EndsAt.CompareTo(other.EndsAt);
    }

    private void OnPhaseStarted(int turn, TurnPhase turnPhase) => EndsAt.OnPhaseStarted(turnPhase);

    private void OnPhaseEnded(int turn, TurnPhase turnPhase) => EndsAt.OnPhaseEnded(turnPhase);

    private void OnActionStarted(ActorNode actor)
    {
        if (actor.Equals(OwnerEntity))
            EndsAt.OnOwnerActionStarted();
    }

    private void OnActionEnded(ActorNode actor)
    {
        if (actor.Equals(OwnerEntity))
            EndsAt.OnOwnerActionEnded();
    }

    private void OnCoreEntityDestroyed(Core.Entity entity, Core.Entity? source, bool triggersOnDeathBehaviours) 
        => OnEntityDestroyed(entity.ToNode(), source?.ToNode(), triggersOnDeathBehaviours);

    private void OnEntityDestroyed(EntityNode entity, EntityNode? source, bool triggersOnDeathBehaviours)
    {
        if (entity.Equals(OwnerEntity))
            EndsAt.OnOwnerDestroyed();
    }

    private void OnEndsAtUpdated(EndsAt endsAt) => Updated(this);

    private void OnEndsAtCompleted(EndsAt endsAt) => Completed(this);

    private void OnCoreActionStarted(Core.Actor actor) => OnActionStarted((ActorNode)actor.ToNode());

    private void OnCoreActionEnded(Core.Actor actor) => OnActionEnded((ActorNode)actor.ToNode());
}
