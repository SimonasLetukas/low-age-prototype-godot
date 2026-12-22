namespace LowAgeVisualData;

/// <summary>The visuals of a behaviour.</summary>
/// <param name="Id">The behaviour shown.</param>
/// <param name="Look">Its icon in the entity panel.</param>
/// <param name="HighGroundHeights">
/// For a behaviour providing high ground: how many pixels up its levels are drawn, with everything standing on them.
/// One height per area of <see cref="HighGround.HighGroundAreas"/> or <see cref="Ascendable.Path"/>, in their order.
/// </param>
/// <param name="Preview">
/// What everyone who sees its entity sees around it while the behaviour lasts: areas drawn in
/// <see cref="LookId.Preview"/>, the first one strongest, each next one fainter.
/// </param>
public sealed record BehaviourVisual(BehaviourId Id, Look Look, IList<int>? HighGroundHeights = null,
    IList<PreviewArea>? Preview = null);
