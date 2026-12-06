using System;
using LowAgeCommon;

/// <summary>
/// Per-game session facts. Implemented by <see cref="Game"/>.
/// </summary>
public interface IGameSession
{
    Guid GameId { get; }
    Vector2Int MapSize { get; }
    bool LoadingSavedGame { get; }
}
