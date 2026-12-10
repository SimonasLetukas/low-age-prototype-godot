namespace LowAgeCore;

/// <summary>
/// The engine side of applying game events (<see cref="Game.Apply"/>): the parts that are not core yet, and the views
/// of what the core applied.
/// </summary>
public interface IGameHost
{
    /// <summary>Shows the map's changes (available once the map is created).</summary>
    IMapView MapView { get; }

    /// <summary>The map was created: creates it (<see cref="Game.CreateMap"/>) and its views.</summary>
    void OnMapCreated(MapCreatedEvent @event);

    /// <summary>The game finished initializing (its random seed and id are set).</summary>
    void OnInitializationCompleted(InitializationCompletedEvent @event);

    /// <summary>The unit is about to move (e.g. to stop showing it as selected).</summary>
    void OnUnitMoving(Unit unit);

    /// <summary>Places (or creates and places) the entity the server confirmed.</summary>
    void PlaceEntity(EntityPlacedResponseEvent @event);

    /// <summary>Shows that a player lost (the core already destroyed their entities).</summary>
    void OnGameLost(GameLostEvent @event);

    /// <summary>Sends a new game event from this peer (requests and acknowledgements).</summary>
    void Send(IGameEvent gameEvent);
}
