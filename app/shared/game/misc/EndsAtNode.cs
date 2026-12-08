using Godot;
using System;
using LowAgeData.Domain.Common;
using LowAgeData.Domain.Common.Durations;

/// <summary>
/// Engine adapter of a core <see cref="Duration"/> (a behaviour's duration or an ability's cooldown): forwards the
/// phase/action/destruction notifications that count it down. It stays a node so that it subscribes to them at the
/// same point in the scene tree lifecycle as before (handler order matters for deterministic replays).
/// </summary>
public partial class EndsAtNode : Node2D, INodeFromBlueprint<EndsAt>, IComparable<EndsAtNode>
{
    public const string ScenePath = @"res://app/shared/game/misc/EndsAtNode.tscn";
    public static EndsAtNode Instance() => CachedResources.Instantiate<EndsAtNode>(ScenePath);
    public static EndsAtNode InstantiateAsChild(EndsAt blueprint, Node parentNode, EntityNode ownerEntity)
    {
        var endsAt = Instance();
        parentNode.AddChild(endsAt);
        endsAt.SetBlueprint(blueprint);
        endsAt.OwnerEntity = ownerEntity;
        return endsAt;
    }

    public event Action<EndsAtNode> Updated = delegate { };
    public event Action<EndsAtNode> Completed = delegate { };

    public Guid InstanceId { get; set; } = Guid.NewGuid();
    
    public Duration Duration { get; private set; } = null!;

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

        if (Duration is not null)
        {
            Duration.Updated -= OnDurationUpdated;
            Duration.Completed -= OnDurationCompleted;
        }
        
        base._ExitTree();
    }

    public void SetBlueprint(EndsAt endsAt)
    {
        Duration = new Duration(endsAt);
        Duration.Updated += OnDurationUpdated;
        Duration.Completed += OnDurationCompleted;
    }

    /// <inheritdoc cref="LowAgeCore.Common.Duration.DurationIsFullyReset"/>
    public bool DurationIsFullyReset() => Duration.DurationIsFullyReset();

    /// <inheritdoc cref="LowAgeCore.Common.Duration.ResetDuration"/>
    public void ResetDuration() => Duration.ResetDuration();

    /// <inheritdoc cref="LowAgeCore.Common.Duration.HasCompleted"/>
    public bool HasCompleted() => Duration.HasCompleted();

    /// <inheritdoc cref="LowAgeCore.Common.Duration.HasDuration"/>
    public bool HasDuration() => Duration.HasDuration();

    public string GetText(bool current = true, bool capitalizeFirstLetter = false, bool cooldownPhrasing = true) 
        => Duration.GetText(current, capitalizeFirstLetter, cooldownPhrasing);

    public string GetCounterOrEmpty(bool current = true) => Duration.GetCounterOrEmpty(current);
    
    public override bool Equals(object? obj) => NodeFromBlueprint.Equals(this, obj);
    public override int GetHashCode() => NodeFromBlueprint.GetHashCode(this);

    public int CompareTo(EndsAtNode? other)
    {
        if (ReferenceEquals(this, other)) return 0;
        if (other is null) return 1;
        return Duration.CompareTo(other.Duration);
    }

    private void OnPhaseStarted(int turn, TurnPhase turnPhase) => Duration.OnPhaseStarted(turnPhase);

    private void OnPhaseEnded(int turn, TurnPhase turnPhase) => Duration.OnPhaseEnded(turnPhase);

    private void OnActionStarted(ActorNode actor)
    {
        if (actor.Equals(OwnerEntity))
            Duration.OnOwnerActionStarted();
    }

    private void OnActionEnded(ActorNode actor)
    {
        if (actor.Equals(OwnerEntity))
            Duration.OnOwnerActionEnded();
    }

    private void OnEntityDestroyed(EntityNode entity, EntityNode? source, bool triggersOnDeathBehaviours)
    {
        if (entity.Equals(OwnerEntity))
            Duration.OnOwnerDestroyed();
    }

    private void OnDurationUpdated(Duration duration) => Updated(this);

    private void OnDurationCompleted(Duration duration) => Completed(this);
}
