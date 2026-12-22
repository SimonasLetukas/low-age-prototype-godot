namespace LowAgeVisualData;

/// <summary>A shape drawn freely, with no connection to the rules.</summary>
/// <param name="Shape">The shape around the preview's centre.</param>
public sealed record ShapeArea(IShape Shape) : PreviewArea;
