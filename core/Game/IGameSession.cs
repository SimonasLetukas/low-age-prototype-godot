using LowAgeCommon;

namespace LowAgeCore;

/// <summary>
/// Per-game session facts. Implemented by <see cref="Game"/>.
/// </summary>
public interface IGameSession
{
    Guid GameId { get; }
    Vector2Int MapSize { get; }
    bool LoadingSavedGame { get; }

    /// <summary>
    /// The player this game is played (and seen) by; null for a game without a perspective (the server's).
    /// </summary>
    Player? Perspective { get; }
}
