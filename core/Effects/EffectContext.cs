namespace LowAgeCore;

/// <summary>
/// What effect chains of one game need: content, services, the entities and tiles, and the engine host.
/// </summary>
public sealed class EffectContext
{
    public required Blueprint Content { get; init; }
    public required IResourceService Resources { get; init; }
    public required IResearchService Research { get; init; }
    public required EntityRegistry Entities { get; init; }
    public required TileGrid Tiles { get; init; }
    public required LowAgeCommon.Vector2Int MapSize { get; init; }
    public required IEffectHost Host { get; init; }

    /// <summary>A player lost the game (an effect said so).</summary>
    public event Action<Player> GameLost = delegate { };

    internal void RaiseGameLost(Player player) => GameLost(player);

    /// <summary>
    /// An effect about to execute no longer validated and tells its player why (<see cref="Effect.RefusalToTell"/>):
    /// e.g. a creation whose tile was taken. Raised on every peer alike, without a game event.
    /// </summary>
    public event Action<Player, string> RefusalTold = delegate { };

    internal void RaiseRefusalTold(Player player, string message) => RefusalTold(player, message);
}
