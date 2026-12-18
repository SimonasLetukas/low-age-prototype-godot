namespace LowAgeVisualData;

/// <summary>The visuals of a research.</summary>
/// <param name="Id">The research shown.</param>
/// <param name="Look">Its icon, e.g. on its button.</param>
public sealed record ResearchVisual(ResearchId Id, Look Look);
