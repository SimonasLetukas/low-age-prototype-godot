using Godot;
using System;
using LowAgeData.Domain.Common;

/// <summary>
/// Engine adapter of a core <see cref="EndsAt"/> (a behaviour's duration or an ability's cooldown): forwards the
/// phase/action/destruction notifications that count it down. It stays a node so that it subscribes to them at the
/// same point in the scene tree lifecycle as before (handler order matters for deterministic replays).
/// </summary>
public partial class EndsAtNode : Node2D, INodeFromBlueprint<LowAgeData.Domain.Common.Durations.EndsAt>, IComparable<EndsAtNode>
{
    public const string ScenePath = @"res://app/shared/game/misc/EndsAtNode.tscn";
    public static EndsAtNode Instance() => CachedResources.Instantiate<EndsAtNode>(ScenePath);
    public static EndsAtNode InstantiateAsChild(LowAgeData.Domain.Common.Durations.EndsAt blueprint, Node parentNode, EntityNode ownerEntity)
    {
        var endsAt = Instance();
        parentNode.AddChild(endsAt);
        endsAt.SetBlueprint(blueprint);
        endsAt.OwnerEntity = ownerEntity;
        return endsAt;
    }
    
    /// <summary>
    /// Adapts a core <see cref="EndsAt"/> owned by another core object (e.g. a behaviour's duration).
    /// </summary>
    public static EndsAtNode InstantiateAsChild(EndsAt endsAt, Node parentNode, EntityNode ownerEntity)
    {
        var node = Instance();
        parentNode.AddChild(node);
        node.Adapt(endsAt);
        node.OwnerEntity = ownerEntity;
        return node;
    }

    public event Action<EndsAtNode> Updated = delegate { };
    public event Action<EndsAtNode> Completed = delegate { };

    public Guid InstanceId { get; set; } = Guid.NewGuid();
    
    public EndsAt EndsAt { get; private set; } = null!;

    private EntityNode OwnerEntity { get; set; } = null!;

    public override void _Ready()
    {
        base._Ready();

        EventBus.Instance.PhaseStarted += OnPhaseStarted;
        EventBus.Instance.PhaseEnded += OnPhaseEnded;
        EventBus.Instance.ActionStarted += OnActionStarted;
        EventBus.Instance.ActionEnded += OnActionEnded;
        EventBus.Instance.EntityDestroyed += OnEntityDestroyed;
    }

    public override void _ExitTree()
    {
        EventBus.Instance.PhaseStarted -= OnPhaseStarted;
        EventBus.Instance.PhaseEnded -= OnPhaseEnded;
        EventBus.Instance.ActionStarted -= OnActionStarted;
        EventBus.Instance.ActionEnded -= OnActionEnded;
        EventBus.Instance.EntityDestroyed -= OnEntityDestroyed;

        if (EndsAt is not null)
        {
            EndsAt.Updated -= OnEndsAtUpdated;
            EndsAt.Completed -= OnEndsAtCompleted;
        }
        
        base._ExitTree();
    }

    public void SetBlueprint(LowAgeData.Domain.Common.Durations.EndsAt endsAt) => Adapt(new EndsAt(endsAt));

    private void Adapt(EndsAt endsAt)
    {
        EndsAt = endsAt;
        EndsAt.Updated += OnEndsAtUpdated;
        EndsAt.Completed += OnEndsAtCompleted;
    }

    /// <inheritdoc cref="LowAgeCore.Common.EndsAt.DurationIsFullyReset"/>
    public bool DurationIsFullyReset() => EndsAt.DurationIsFullyReset();

    /// <inheritdoc cref="LowAgeCore.Common.EndsAt.ResetDuration"/>
    public void ResetDuration() => EndsAt.ResetDuration();

    /// <inheritdoc cref="LowAgeCore.Common.EndsAt.HasCompleted"/>
    public bool HasCompleted() => EndsAt.HasCompleted();

    /// <inheritdoc cref="LowAgeCore.Common.EndsAt.HasDuration"/>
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

    private void OnEntityDestroyed(EntityNode entity, EntityNode? source, bool triggersOnDeathBehaviours)
    {
        if (entity.Equals(OwnerEntity))
            EndsAt.OnOwnerDestroyed();
    }

    private void OnEndsAtUpdated(EndsAt endsAt) => Updated(this);

    private void OnEndsAtCompleted(EndsAt endsAt) => Completed(this);
}
