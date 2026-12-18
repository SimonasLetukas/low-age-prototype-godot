namespace LowAgeVisualData;

/// <summary>The visuals of a resource.</summary>
/// <param name="Id">The resource shown.</param>
/// <param name="Look">Its icon in the resource panel.</param>
public sealed record ResourceVisual(ResourceId Id, Look Look);
