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

    /// <summary>
    /// The turn flow as this game's perspective sees it (driven by the turn game events).
    /// </summary>
    public TurnFlow<Actor> Turns { get; }

    /// <summary>The map; created when the game's map is (<see cref="CreateMap"/>).</summary>
    public GameMap? Map { get; private set; }

    private Func<IList<Actor>>? _getActorsSortedByInitiative;

    public Game(Data.Blueprint content, IReadOnlyList<Player> players, Player? perspective)
    {
        Content = content;
        Players = players;
        Perspective = perspective;
        Resources = new ResourceLedger(content, players);
        Research = new ResearchState(content, players);
        Turns = new TurnFlow<Actor>(
            () => _getActorsSortedByInitiative?.Invoke() ?? [],
            () => Entities.GetCandidates()
                .Select(entity => new CandidateEntity
                {
                    EntityId = entity.InstanceId,
                    OccupyingPositions = entity.OccupyingPositions.ToList(),
                })
                .ToList(),
            () => Perspective?.StableId 
                  ?? throw new InvalidOperationException("A game without a perspective has no turn requests."));
    }

    public GameMap CreateMap(LowAgeCommon.Vector2Int size)
    {
        MapSize = size;
        Map = new GameMap(size, Content);
        return Map;
    }

    /// <summary>
    /// How the initiative queue of an action phase is built (until the initiative rules move here).
    /// </summary>
    public void SetInitiativeOrder(Func<IList<Actor>> getActorsSortedByInitiative)
        => _getActorsSortedByInitiative = getActorsSortedByInitiative;
}
