namespace LowAgeVisualData;

/// <summary>The visuals of a unit, structure or doodad.</summary>
/// <param name="Id">The entity drawn.</param>
/// <param name="Look">The entity seen from its front side.</param>
/// <param name="BackSide">
/// The entity rotated to its back side, <see cref="Look"/> when there is none. The other two rotations flip the front
/// and the back side horizontally.
/// </param>
/// <param name="Flattened">
/// The entity in the flattened view. A structure without one shows its icon on its foundation there.
/// </param>
public sealed record EntityVisual(EntityId Id, Look Look, Look? BackSide = null, Look? Flattened = null);
