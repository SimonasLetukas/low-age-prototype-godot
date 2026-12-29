using System.Collections.Generic;
using Godot;

/// <summary>
/// The tiles of one look in the <see cref="MapTileSet"/>, and how a layer using the tile set draws them.
/// </summary>
/// <param name="TerrainSet">The terrain set of the look's terrain.</param>
/// <param name="Terrain">The look's terrain.</param>
/// <param name="SourceId">The atlas source of the look's image.</param>
/// <param name="Plain">The tile shown everywhere when tiles aren't connected.</param>
/// <param name="Alone">The tile without any neighbours, as a texture of its own.</param>
/// <param name="HasEdges">Whether there are tiles for positions next to empty ones.</param>
public sealed record MapTiles(int TerrainSet, int Terrain, int SourceId, Vector2I Plain, Texture2D Alone, 
    bool HasEdges)
{
    /// <summary>The colour a mask's image is multiplied with (white for the other looks: as they are).</summary>
    public Color Tint { get; init; } = Colors.White;

    private const int Nothing = -1;

    /// <summary>Draws the tiles connected with each other and with those already there.</summary>
    /// <remarks>
    /// Godot leaves a position next to an empty one empty when no tile fits there, unless the empty neighbours count
    /// as something to connect with, of which it then takes the closest tile.
    /// </remarks>
    public void DrawConnected(TileMapLayer layer, IEnumerable<Vector2I> at)
        => layer.SetCellsTerrainConnect(at.ToGodotArray(), TerrainSet, Terrain, ignoreEmptyTerrains: HasEdges);

    /// <summary>Removes the tiles and connects those left around them.</summary>
    public void EraseConnected(TileMapLayer layer, IEnumerable<Vector2I> at)
        => layer.SetCellsTerrainConnect(at.ToGodotArray(), TerrainSet, Nothing);

    /// <summary>Draws the plain tile.</summary>
    public void DrawPlain(TileMapLayer layer, IEnumerable<Vector2I> at)
    {
        foreach (var position in at)
            layer.SetCell(position, SourceId, Plain);
    }

    /// <summary>Removes the tiles and leaves those around them as they are.</summary>
    public void ErasePlain(TileMapLayer layer, IEnumerable<Vector2I> at)
    {
        foreach (var position in at)
            layer.EraseCell(position);
    }
}
