namespace LowAgeCore;

/// <summary>
/// What shows the map: told by <see cref="GameMap"/> as it applies changes, in order, so it can show them.
/// </summary>
public interface IMapView
{
    /// <summary>These tiles were just hidden from all players.</summary>
    void HideVision(IList<Tile> hidden);

    /// <summary>These tiles were just revealed to the player.</summary>
    void ShowVision(Player player, IList<Tile> revealed);

    /// <summary>The entity left these tiles.</summary>
    void HideOccupation(Entity entity, IList<Tile> left);

    /// <summary>The unit moved along the path (its first tile is where it started).</summary>
    void ShowMove(Unit unit, IList<Tile> path);

    /// <summary>
    /// The entity was dragged along the path (one tile for each step of what drags it, the first where it started).
    /// </summary>
    void ShowDragged(Entity entity, IList<Tile> path);

    /// <summary>
    /// The entity was pushed along the path (one tile for each step, the first where it started), spending nothing.
    /// </summary>
    void ShowPushed(Entity entity, IList<Tile> path);
    /// <summary>The unit went from one tile to the other at once (no path between them).</summary>
    void ShowTeleport(Unit unit, Tile from, Tile to);

    /// <summary>Tiles are now held for an entity coming there.</summary>
    void ShowReservation(Reservation reservation);

    /// <summary>The reservation's tiles are no longer held.</summary>
    void HideReservation(Reservation reservation);

    /// <summary>The entity became a candidate where it stands (waiting for the server to confirm it).</summary>
    void ShowCandidate(Entity entity);

    /// <summary>
    /// The high ground below the entity is gone: it is on low ground now (and took fall damage, which may have
    /// destroyed it).
    /// </summary>
    void ShowDroppedToLowGround(Entity entity);

    /// <summary>
    /// An effect created the unit or structure where it stands (its occupation is shown as for a placed entity).
    /// </summary>
    void ShowCreated(Actor actor);

    /// <summary>The entity newly occupies these tiles (a resized doodad: all it covers).</summary>
    void ShowOccupation(Entity entity, IList<Tile> occupied);
}
