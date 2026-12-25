using LowAgeCommon;

namespace LowAgeVisualData;

/// <summary>
/// Where an entity that came onto another's tiles (by a tether on a leash of 0, see the tether's joining entity) sits on
/// it: a pixel of its sprite placed on a point of the other's, each mirrored with its sprite, whatever the other's size.
/// The one that came is drawn in front of the other.
/// </summary>
/// <param name="ComerPixel">The pixel of the sprite of the one that came, counted from its image's top-left.</param>
/// <param name="HostPixel">Where on the other's sprite it is placed: an offset from the top centre of what that sprite
/// shows (its head; x towards the side it faces, y down).</param>
public sealed record Clinging(Vector2Int ComerPixel, Vector2Int HostPixel);
