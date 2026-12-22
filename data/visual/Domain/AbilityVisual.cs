namespace LowAgeVisualData;

/// <summary>The visuals of an ability.</summary>
/// <param name="Id">The ability shown.</param>
/// <param name="Look">Its icon, e.g. on its button.</param>
/// <param name="Preview">
/// What its player sees around the hovered tile while aiming it, then around its target until it executes or is
/// cancelled: areas drawn in <see cref="LookId.Preview"/>, the first one strongest, each next one fainter.
/// </param>
public sealed record AbilityVisual(AbilityId Id, Look Look, IList<PreviewArea>? Preview = null);
