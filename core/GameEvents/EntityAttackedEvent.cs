using System;

namespace LowAgeCore;

public class EntityAttackedEvent : IGameEvent, ICommandEvent
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required Guid SourceId { get; init; }
    public required Guid TargetId { get; init; }
    public required AttackType AttackType { get; init; }

    /// <summary>The attack of the player's actor in action.</summary>
    bool ICommandEvent.IsCommandOf(Player player, GameWorld world)
        => world.Turns.ActorInAction is { } inAction
           && inAction.InstanceId == SourceId
           && inAction.Player.Equals(player);
}
