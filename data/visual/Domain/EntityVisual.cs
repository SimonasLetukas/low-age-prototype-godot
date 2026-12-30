namespace LowAgeVisualData;

/// <summary>The visuals of a unit, structure or doodad.</summary>
/// <param name="Id">The entity drawn.</param>
/// <param name="Look">The entity seen from its front side.</param>
/// <param name="BackSide">
/// The entity rotated to its back side, <see cref="Look"/> when there is none. The other two rotations flip the front
/// and the back side horizontally.
/// </param>
/// <param name="Flattened">
/// The entity in the flattened view: a structure's part that isn't walkable, its anchor set like the front look's (the
/// centre of the whole unrotated structure); in the other rotations that part stays on its own tiles, mirrored like the
/// front and back sides. A structure without one shows its icon on its foundation there.
/// </param>
/// <param name="ArrowFromCreator">
/// Whether an arrow goes to it from the actor that created it (the closest in the chain that did) while either of the two
/// is selected (decided: only then) and both are shown, in front of every entity, e.g. to what that actor aims at.
/// </param>
/// <param name="AboveMapOverlays">
/// For a doodad lying on the ground (one that doesn't occupy space): whether it is drawn above everything the map lays
/// over the ground (the fog, the available, path and target tiles, previews) and in front of every entity, so that nothing
/// hides it, e.g. a warning or something located in the fog. By default it lies on the terrain, below all of them.
/// </param>
public sealed record EntityVisual(EntityId Id, Look Look, Look? BackSide = null, Look? Flattened = null,
    bool ArrowFromCreator = false, bool AboveMapOverlays = false);
