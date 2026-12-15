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

    /// <summary>The entity became a candidate where it stands (waiting for the server to confirm it).</summary>
    void ShowCandidate(Entity entity);

    /// <summary>
    /// The high ground below the entity is gone: it is on low ground now (and took fall damage, which may have
    /// destroyed it).
    /// </summary>
    void ShowDroppedToLowGround(Entity entity);

    /// <summary>The entity newly occupies these tiles.</summary>
    void ShowOccupation(Entity entity, IList<Tile> occupied);
}
