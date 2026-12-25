using LowAgeCommon;

namespace LowAgeVisualData;

/// <summary>
/// Where an entity that came onto another's tiles (by a tether on a leash of 0, see the tether's joining entity) sits on
/// it: a pixel of its sprite placed on a pixel of the other's, each mirrored with its sprite. The one that came is drawn
/// in front of the other.
/// </summary>
/// <param name="ComerPixel">The pixel of the sprite of the one that came, counted from its image's top-left.</param>
/// <param name="HostPixel">The pixel of the other's sprite it is placed on, counted from that image's top-left.</param>
public sealed record Clinging(Vector2Int ComerPixel, Vector2Int HostPixel);
