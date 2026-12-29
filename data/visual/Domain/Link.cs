using LowAgeCommon;

namespace LowAgeVisualData;

/// <summary>
/// A line a behaviour tying its entity to another (a tether: to its source; any other behaviour: to the entity it
/// belongs to, <see cref="ApplyBehaviour.BehaviourOwner"/>) draws between the two, following both while they move, e.g. a
/// chain: from a pixel of its entity's sprite to a pixel of the other's, each mirrored with its sprite.
/// Drawn in front of whichever of the two is further back and behind the other, unless it is <paramref name="OnTop"/>.
/// </summary>
/// <param name="Colour">The line's colour, e.g. "#0d1a18" (a colour of the palette).</param>
/// <param name="OwnerPixel">Where it is tied on its entity's sprite, counted from the image's top-left; the centre of what
/// the sprite shows when not given (e.g. for one any entity can have).</param>
/// <param name="OtherPixel">Where it is tied on the other entity's sprite, counted from that image's top-left; its centre
/// when not given.</param>
/// <param name="Sag">How many pixels its middle hangs below the straight line between its ends.</param>
/// <param name="OwnerFacing">How its entity's sprite turns by where the other is, while neither moves.</param>
/// <param name="OtherFacing">How the other's sprite turns by where its entity is, while neither moves.</param>
/// <param name="Dot">For a dotted line: the length of a dot, in pixels.</param>
/// <param name="Gap">For a dotted line: the pixels between two dots (0: a solid line).</param>
/// <param name="ShownWithEither">
/// Whether a player seeing only one of the two sees the line too, to where the other stands; otherwise both have to be
/// seen.
/// </param>
/// <param name="OnTop">Whether it is drawn in front of every entity, so nothing standing between hides it.</param>
public sealed record Link(string Colour, Vector2Int? OwnerPixel = null, Vector2Int? OtherPixel = null, int Sag = 0,
    LinkFacing OwnerFacing = LinkFacing.Free, LinkFacing OtherFacing = LinkFacing.Free, int Dot = 1, int Gap = 0,
    bool ShownWithEither = false, bool OnTop = false);
