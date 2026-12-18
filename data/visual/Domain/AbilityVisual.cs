namespace LowAgeVisualData;

/// <summary>The visuals of an ability.</summary>
/// <param name="Id">The ability shown.</param>
/// <param name="Look">Its icon, e.g. on its button.</param>
public sealed record AbilityVisual(AbilityId Id, Look Look);
