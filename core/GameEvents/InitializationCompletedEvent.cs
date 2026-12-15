using System;

namespace LowAgeCore;

public class InitializationCompletedEvent : IGameEvent
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required int RandomSeed { get; init; }
    public required Guid GameId { get; init; }

    /// <summary>
    /// The session's gameplay options (the starting player's), the same for every peer. Null in saves from before
    /// v0.6.6: each peer then plays with its own options, as it did.
    /// </summary>
    public GameOptions? Options { get; init; }
}
