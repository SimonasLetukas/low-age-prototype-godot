using System;

namespace LowAgeCore;

public class InitializationCompletedEvent : IGameEvent
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required int RandomSeed { get; init; }
    public required Guid GameId { get; init; }
}
