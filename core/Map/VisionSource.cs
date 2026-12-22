using LowAgeCommon;

namespace LowAgeCore;

/// <summary>
/// A position an actor sees from, and whether it sees from high ground there (then high ground doesn't block its line
/// of sight, see <see cref="TileGrid.AddVision"/>).
/// </summary>
public readonly record struct VisionSource(Vector2Int Position, bool OnHighGround);
