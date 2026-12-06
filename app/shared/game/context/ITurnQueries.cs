using LowAgeData.Domain.Common;

/// <summary>
/// Current turn flow state as seen by the rules. Implemented by <see cref="Map"/>.
/// </summary>
public interface ITurnQueries
{
    TurnPhase CurrentPhase { get; }
    ActorNode? ActorInAction { get; }
}
