using System;

namespace LowAgeCore.Events;

public class ClientFinishedInitializingEvent : IGameEvent
{
    public ClientFinishedInitializingEvent(int playerStableId)
    {
        PlayerStableId = playerStableId;
    }

    public Guid Id { get; init; } = Guid.NewGuid();
    public int PlayerStableId { get; }
}
