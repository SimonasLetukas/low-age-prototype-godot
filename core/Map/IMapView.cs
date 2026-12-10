namespace LowAgeCore;

/// <summary>
/// What shows the map: told by <see cref="GameMap"/> as it applies changes, in order, so it can show them.
/// </summary>
public interface IMapView
{
    /// <summary>The unit moves along these tiles: add (and show) what it sees from them.</summary>
    void AddVision(Unit unit, IList<Tile> alongTiles);

    /// <summary>The entity left these tiles.</summary>
    void HideOccupation(Entity entity, IList<Tile> left);

    /// <summary>The unit moved along the path (its first tile is where it started).</summary>
    void ShowMove(Unit unit, IList<Tile> path);

    /// <summary>The entity newly occupies these tiles.</summary>
    void ShowOccupation(Entity entity, IList<Tile> occupied);
}
