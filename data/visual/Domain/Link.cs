using LowAgeCommon;

namespace LowAgeVisualData;

/// <summary>
/// A line a behaviour tying its entity to another (a tether: to its source) draws between the two, following both while
/// they move, e.g. a chain: from a pixel of its entity's sprite to a pixel of the other's, each mirrored with its sprite.
/// Drawn in front of whichever of the two is further back and behind the other.
/// </summary>
/// <param name="Colour">The line's colour, e.g. "#0d1a18" (a colour of the palette).</param>
/// <param name="OwnerPixel">Where it is tied on its entity's sprite, counted from the image's top-left.</param>
/// <param name="OtherPixel">Where it is tied on the other entity's sprite, counted from that image's top-left.</param>
/// <param name="Sag">How many pixels its middle hangs below the straight line between its ends.</param>
/// <param name="OwnerFacing">How its entity's sprite turns by where the other is, while neither moves.</param>
/// <param name="OtherFacing">How the other's sprite turns by where its entity is, while neither moves.</param>
public sealed record Link(string Colour, Vector2Int OwnerPixel, Vector2Int OtherPixel, int Sag = 0,
    LinkFacing OwnerFacing = LinkFacing.Free, LinkFacing OtherFacing = LinkFacing.Free);
