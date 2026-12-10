namespace LowAgeCore;

/// <summary>
/// What the core objects of one game listen to (its turn flow, entities and resources) and how they request new
/// game events; given to them when they are attached to the game.
/// </summary>
public sealed class GameNotifications
{
    public required TurnFlow<Actor> Turns { get; init; }
    public required EntityRegistry Entities { get; init; }
    public required IResourceService Resources { get; init; }

    /// <summary>Sends a new game event from this peer (e.g. an ability's execution request).</summary>
    public required Action<IGameEvent> Request { get; init; }
}
