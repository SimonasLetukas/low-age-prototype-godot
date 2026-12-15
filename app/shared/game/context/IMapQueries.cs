using System.Collections.Generic;
using Godot;
using LowAgeCommon;
using MultipurposePathfinding;

/// <summary>
/// Tile lookups and map geometry. Implemented by <see cref="ClientMap"/> (client only).
/// </summary>
public interface IMapQueries
{
    // TODO presentation concern used by TargetNode; should move out of the rules when TargetNode is refactored.
    Vector2 GetGlobalPositionFromMapPosition(Vector2Int mapPosition);
    IList<Tiles.TileInstance?> GetTiles(IList<Vector2Int> at, bool isHighGround);
    IList<Tiles.TileInstance?> GetHighestTiles(IList<Vector2Int> at);
    Tiles.TileInstance? GetTile(Vector2Int at, bool isHighGround);
    Tiles.TileInstance? GetTile(Point point);
    ICollection<Tiles.TileInstance> RevealedTilesByAllPlayers { get; }
    
    /// <summary>
    /// The game's core tiles (occupation, vision, high ground); the tile instances above are views of them.
    /// </summary>
    TileGrid Grid { get; }

    /// <summary>The game's core map (tiles and pathfinding).</summary>
    GameMap GameMap { get; }
}
