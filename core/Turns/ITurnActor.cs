using LowAgeCore.Players;

namespace LowAgeCore.Turns;

/// <summary>
/// An entity that takes turns in the action phase (has a place in the initiative queue).
/// </summary>
public interface ITurnActor
{
    Guid InstanceId { get; }
    Player Player { get; }
}
