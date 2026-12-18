using LowAgeCommon;

namespace LowAgeVisualData;

/// <summary>An entity drawn as one image standing on the map.</summary>
/// <param name="Image">The image drawn.</param>
/// <param name="Anchor">
/// The image's pixel (counted from its top-left) which stands in the centre of the area the entity covers.
/// </param>
public sealed record Sprite(string Image, Vector2Int Anchor) : Look(Image);
