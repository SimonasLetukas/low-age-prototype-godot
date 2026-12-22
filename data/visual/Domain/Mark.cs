namespace LowAgeVisualData;

/// <summary>
/// What a behaviour shows on its entity while it lasts: a tint, an overlay, or both. Of several marks on one entity the
/// latest one shows.
/// </summary>
/// <param name="Tint">The colour the entity is tinted with.</param>
/// <param name="Overlay">A sprite drawn with the entity.</param>
public sealed record Mark(MarkTint? Tint = null, MarkOverlay? Overlay = null);
