namespace LowAgeVisualData;

/// <summary>
/// An entity drawn as a tile look on the tiles it covers, connected within itself and drawn again when the entity
/// covers other tiles. Patches of two entities overlap like two puddles.
/// </summary>
/// <param name="Tiles">The tile look drawn on the entity's tiles.</param>
public sealed record Patch(TileLook Tiles) : Look(Tiles.Image)
{
    /// <summary>For a doodad whose look is not drawn yet.</summary>
    public static Patch Placeholder => new(new TileLook("res://assets/sprites/tiles/default-patch.png",
        TileLayoutId.Edges));
}
