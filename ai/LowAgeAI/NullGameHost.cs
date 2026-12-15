namespace LowAgeAI;

/// <summary>The engine side of an AI's game: nothing is shown.</summary>
public sealed class NullGameHost : IGameHost
{
    public IMapView MapView { get; } = new NullMapView();

    public void OnMapCreated(MapCreatedEvent @event) { }
    public void OnInitializationCompleted(InitializationCompletedEvent @event) { }
    public void OnUnitMoving(Unit unit) { }
    public void OnEntityPlaced(Entity entity, bool shown) { }
    public void OnGameLost(GameLostEvent @event) { }
}
