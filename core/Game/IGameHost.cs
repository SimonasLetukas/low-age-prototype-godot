namespace LowAgeCore;

/// <summary>
/// The engine side of applying game events (<see cref="Game.Apply"/>): the parts that are not core yet, and the views
/// of what the core applied.
/// </summary>
public interface IGameHost
{
    /// <summary>Shows the game's map (given to it when the map is created).</summary>
    IMapView MapView { get; }

    /// <summary>
    /// The game created its map: its views are created (they see the map's tiles being added right after).
    /// </summary>
    void OnMapCreated(MapCreatedEvent @event);

    /// <summary>The game finished initializing (its random seed and id are set).</summary>
    void OnInitializationCompleted(InitializationCompletedEvent @event);

    /// <summary>The unit is about to move (e.g. to stop showing it as selected).</summary>
    void OnUnitMoving(Unit unit);

    /// <summary>
    /// The server confirmed an entity's placement; shown at its position when placed, or when it was created by the
    /// confirmation (another player's entity).
    /// </summary>
    void OnEntityPlaced(Entity entity, bool shown);

    /// <summary>Shows that a player lost (the core already destroyed their entities).</summary>
    void OnGameLost(GameLostEvent @event);

}
