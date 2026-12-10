using LowAgeCommon;

namespace LowAgeCore;

/// <summary>
/// One game as seen from one perspective: its session facts, players, resources, research, entities and map. Every
/// peer runs its own <see cref="Game"/>, built for its local player (the server's has no perspective), and all of
/// them apply the same game events. See docs/claude/core-entity-model.md.
/// </summary>
public class Game : IGameSession
{
    public Guid GameId { get; set; }

    /// <summary>Set when the map is created.</summary>
    public Vector2Int MapSize { get; set; }

    public bool LoadingSavedGame { get; set; }

    public Player? Perspective { get; }

    public IReadOnlyList<Player> Players { get; }

    /// <summary>The content definitions the game is played with.</summary>
    public Data.Blueprint Content { get; }

    public ResourceLedger Resources { get; }
    public ResearchState Research { get; }
    public EntityRegistry Entities { get; } = new();

    public Game(Data.Blueprint content, IReadOnlyList<Player> players, Player? perspective)
    {
        Content = content;
        Players = players;
        Perspective = perspective;
        Resources = new ResourceLedger(content, players);
        Research = new ResearchState(content, players);
    }
}
