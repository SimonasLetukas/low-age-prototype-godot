namespace LowAgeVisualData;

/// <summary>The visuals of something drawn on the map which no content defines.</summary>
/// <param name="Id">What is drawn.</param>
/// <param name="Look">How it is drawn.</param>
public sealed record MapVisual(LookId Id, TileLook Look);
