namespace LowAgeVisualData;

/// <summary>The visuals of a behaviour.</summary>
/// <param name="Id">The behaviour shown.</param>
/// <param name="Look">Its icon in the entity panel.</param>
/// <param name="HighGroundHeights">
/// For a behaviour providing high ground: how many pixels up its levels are drawn, with everything standing on them.
/// One height per area of <see cref="HighGround.HighGroundAreas"/> or <see cref="Ascendable.Path"/>, in their order.
/// </param>
/// <param name="Mark">What the behaviour shows on its entity while it lasts.</param>
/// <param name="Preview">
/// What the behaviour will do, shown on its entity while the entity is selected: areas drawn like an ability's preview
/// (<see cref="AbilityVisual.Preview"/>), the first layer's top-most tile on the entity's primary tile.
/// </param>
/// <param name="Link">For a tether: the line drawn between its entity and its source while it lasts.</param>
/// <param name="EntityLook">
/// The look its entity takes while the behaviour lasts, seen from its front side, in place of its own (drawn, hovered,
/// selected and sorted as the entity's own); its own comes back when the behaviour ends. With several such behaviours,
/// the latest one's shows.
/// </param>
/// <param name="EntityBackSide">
/// <see cref="EntityLook"/> rotated to its back side (as <see cref="EntityVisual.BackSide"/>), the front one when not
/// given.
/// </param>
/// <param name="Clinging">For a tether whose entities stand on the same tiles: where the one that came sits on the other.
/// </param>
public sealed record BehaviourVisual(BehaviourId Id, Look Look, IList<int>? HighGroundHeights = null,
    Mark? Mark = null, IList<PreviewArea>? Preview = null, Link? Link = null, Look? EntityLook = null,
    Look? EntityBackSide = null, Clinging? Clinging = null);
