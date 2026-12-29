namespace LowAgeAI;

/// <summary>The map view of an AI's game: nothing is shown.</summary>
public sealed class NullMapView : IMapView
{
    public void HideVision(IList<Tile> hidden) { }
    public void ShowVision(Player player, IList<Tile> revealed) { }
    public void HideOccupation(Entity entity, IList<Tile> left) { }
    public void ShowMove(Unit unit, IList<Tile> path) { }
    public void ShowDragged(Entity entity, IList<Tile> path) { }
    public void ShowPushed(Entity entity, IList<Tile> path) { }
    public void ShowTeleport(Unit unit, Tile from, Tile to) { }
    public void ShowReservation(Reservation reservation) { }
    public void HideReservation(Reservation reservation) { }
    public void ShowCandidate(Entity entity) { }
    public void ShowDroppedToLowGround(Entity entity) { }
    public void ShowCreated(Actor actor) { }
    public void ShowOccupation(Entity entity, IList<Tile> occupied) { }
}
