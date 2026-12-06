using System;

namespace LowAgeCore.Events;

public class EntityCandidatePlacementCancelledEvent : IGameEvent
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required Guid InstanceId { get; init; }
    public required int PlayerStableId { get; init; }
}
