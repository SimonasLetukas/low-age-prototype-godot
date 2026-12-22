namespace LowAgeVisualData;

/// <summary>Where a search effect of the rules data looks around the preview's centre.</summary>
/// <param name="Search">The search effect.</param>
/// <param name="OnlyFound">
/// Only the tiles of the entities the search would find there (with its own height and filters), instead of every
/// tile it looks on.
/// </param>
public sealed record SearchArea(EffectId Search, bool OnlyFound = false) : PreviewArea;
