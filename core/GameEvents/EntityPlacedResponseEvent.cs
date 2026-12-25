using System;
using System.Collections.Generic;
using LowAgeCommon;

namespace LowAgeCore;

public class EntityPlacedResponseEvent : IGameEvent, ICommandEvent
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required EntityId BlueprintId { get; init; }
    public required Vector2Int MapPosition { get; init; }
    public required List<Payment> Cost { get; init; }
    public required Guid InstanceId { get; init; }
    public required IsometricRotation ActorRotation { get; init; }
    public required int PlayerStableId { get; init; }
    public required int CreationToken { get; init; }

    /// <summary>The placement of the player's own entity, which they planned.</summary>
    bool ICommandEvent.IsCommandOf(Player player, GameWorld world) => PlayerStableId == player.StableId;

    public static EntityPlacedResponseEvent From(EntityPlacedRequestEvent request, int creationToken) => new()
    {
        BlueprintId = request.BlueprintId,
        MapPosition = request.MapPosition,
        Cost = request.Cost,
        InstanceId = request.InstanceId,
        ActorRotation = request.ActorRotation,
        PlayerStableId = request.PlayerStableId,
        CreationToken = creationToken
    };
}
