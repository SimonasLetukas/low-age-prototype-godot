namespace LowAgeVisualData;

/// <summary>
/// An entity drawn as a tile look on the tiles it covers, connected within itself and drawn again when the entity
/// covers other tiles. Patches of two entities overlap like two puddles.
/// </summary>
/// <param name="Tiles">The tile look drawn on the entity's tiles.</param>
/// <param name="Appear">How it appears when its entity is created; at once when not given.</param>
/// <param name="Resize">How it changes when its entity covers other tiles; at once when not given.</param>
/// <param name="Disappear">How it goes when its entity is destroyed; at once when not given.</param>
public sealed record Patch(TileLook Tiles, Transition? Appear = null, Transition? Resize = null,
    Transition? Disappear = null) : Look(Tiles.Image)
{
    /// <summary>For a doodad whose look is not drawn yet.</summary>
    public static Patch Placeholder => new(
        new TileLook("res://assets/sprites/tiles/default-patch.png", TileLayoutId.Edges),
        Appear: new Transition(TransitionKind.RadialReveal, Steps: 2, TransitionEasing.Out),
        Resize: new Transition(TransitionKind.RadialReveal, Steps: 3),
        Disappear: new Transition(TransitionKind.RadialReveal, Steps: 2, TransitionEasing.In));
}
