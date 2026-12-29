namespace LowAgeRunner;

/// <summary>
/// Stands in for the engine while a peer applies events: records what the engine would show, so tests can assert on
/// it.
/// </summary>
public sealed class RecordingHost : IGameHost
{
    public List<string> Log { get; } = [];
    public RecordingMapView RecordingMapView { get; } = new();
    public IMapView MapView => RecordingMapView;

    public void OnMapCreated(MapCreatedEvent @event) => Log.Add($"map created {@event.MapSize}");
    public void OnInitializationCompleted(InitializationCompletedEvent @event) => Log.Add("initialized");
    public void OnUnitMoving(Unit unit) => Log.Add($"moving {unit.InstanceId}");
    public void OnEntityPlaced(Entity entity, bool shown) => Log.Add($"placed {entity.InstanceId} shown: {shown}");
    public void OnGameLost(GameLostEvent @event) => Log.Add($"lost {@event.PlayerStableId}");
}

/// <summary>Stands in for the engine's map view: records the map changes it is told about.</summary>
public sealed class RecordingMapView : IMapView
{
    public List<string> Log { get; } = [];

    public void HideVision(IList<Tile> hidden) => Log.Add($"vision hidden ({hidden.Count} tiles)");
    public void ShowVision(Player player, IList<Tile> revealed)
        => Log.Add($"vision of {player.StableId} ({revealed.Count} tiles)");
    public void HideOccupation(Entity entity, IList<Tile> left) => Log.Add($"left {entity.InstanceId}");
    public void ShowMove(Unit unit, IList<Tile> path) => Log.Add($"moved {unit.InstanceId} ({path.Count} tiles)");
    public void ShowDragged(Entity entity, IList<Tile> path) => Log.Add($"dragged {entity.InstanceId} ({path.Count} tiles)");
    public void ShowPushed(Entity entity, IList<Tile> path) => Log.Add($"pushed {entity.InstanceId} ({path.Count} tiles)");
    public void ShowCreated(Actor actor) => Log.Add($"created {actor.InstanceId} at {actor.PrimaryPosition}");
    public void ShowTeleport(Unit unit, Tile from, Tile to)
        => Log.Add($"teleported {unit.InstanceId} from {from.Position} to {to.Position}");
    public void ShowReservation(Reservation reservation)
        => Log.Add($"reserved {reservation.Tile.Position} for {reservation.For.InstanceId}");
    public void HideReservation(Reservation reservation)
        => Log.Add($"released {reservation.Tile.Position} for {reservation.For.InstanceId}");
    public void ShowCandidate(Entity entity) => Log.Add($"candidate {entity.InstanceId}");
    public void ShowDroppedToLowGround(Entity entity) => Log.Add($"dropped {entity.InstanceId}");
    public void ShowOccupation(Entity entity, IList<Tile> occupied) => Log.Add($"occupied {entity.InstanceId}");
}
