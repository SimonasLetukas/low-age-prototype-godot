namespace LowAgeVisualData;

/// <summary>The colour a <see cref="Mark"/> tints its entity with.</summary>
/// <param name="Colour">The colour, e.g. "#a5e4bb" (a colour of the palette).</param>
/// <param name="Strength">How strongly the entity takes the colour: 0 not at all, 1 fully.</param>
public sealed record MarkTint(string Colour, float Strength);
