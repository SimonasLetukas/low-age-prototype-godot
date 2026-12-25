using System;
using System.Collections.Generic;
using System.Linq;

namespace LowAgeCore;

public class UnitMovedAlongPathEvent(
    Guid entityInstanceId,
    IEnumerable<int> path)
    : IGameEvent, ICommandEvent
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid EntityInstanceId { get; } = entityInstanceId;
    public IEnumerable<int> Path { get; } = path.ToArray();

    /// <summary>The move of the player's unit in action.</summary>
    bool ICommandEvent.IsCommandOf(Player player, GameWorld world)
        => world.Turns.ActorInAction is { } inAction
           && inAction.InstanceId == EntityInstanceId
           && inAction.Player.Equals(player);
}
