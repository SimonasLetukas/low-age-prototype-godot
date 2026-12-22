using System;

namespace LowAgeCore;

/// <summary>
/// The server ends the planned actions of the turn (every planned ability was executed on every peer): each peer ends
/// them and resolves it (<see cref="ActionEndResolvedEvent"/>), then the action phase starts.
/// </summary>
public class PlannedActionsEndedEvent : IGameEvent
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required int Turn { get; init; }
}
