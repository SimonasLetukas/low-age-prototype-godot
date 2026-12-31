namespace LowAgeVisualData;

/// <summary>The visuals of an ability.</summary>
/// <param name="Id">The ability shown.</param>
/// <param name="Look">Its icon, e.g. on its button.</param>
/// <param name="Preview">
/// What its player sees around the hovered tile while aiming it, then around its target until it executes or is
/// cancelled: areas drawn in <see cref="LookId.Preview"/>, the first one strongest, each next one fainter. The first
/// area's top-most tile is on the hovered tile or the target (as with every selection bigger than one tile), and the
/// other areas keep their place to it. Of an ability without an aim (anything but a target ability): what it affects
/// around its owner, seen while the ability is shown in the panel.
/// </param>
public sealed record AbilityVisual(AbilityId Id, Look Look, IList<PreviewArea>? Preview = null);
