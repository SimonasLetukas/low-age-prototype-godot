using System;

namespace LowAgeCore.Events;

public class ActionEndResolvedEvent : IGameEvent
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required int PlayerStableId { get; init; }
}
