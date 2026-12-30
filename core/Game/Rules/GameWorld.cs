namespace LowAgeCore;

/// <summary>
/// What the rule components of one game share: its content, players and options, its state (resources, research,
/// entities, turn flow, map) and how it sends requests. Created by <see cref="Game"/>; the map and its view exist
/// once the map is created.
/// </summary>
public sealed class GameWorld
{
    public required Data.Blueprint Content { get; init; }
    public required IReadOnlyList<Player> Players { get; init; }

    /// <summary>This peer's player (none on the server).</summary>
    public required Player? Perspective { get; init; }

    public required IGameOptions Options { get; init; }

    /// <summary>The game's random source (seeded the same on every peer).</summary>
    public required SharedRandom Random { get; init; }
    public required ResourceLedger Resources { get; init; }
    public required ResearchState Research { get; init; }
    public required EntityRegistry Entities { get; init; }
    public required TurnFlow<Actor> Turns { get; init; }

    /// <summary>Whether a saved game is being loaded (its events already hold this peer's requests).</summary>
    public required Func<bool> LoadingSavedGame { get; init; }

    /// <summary>Sends a new game event from this peer.</summary>
    public required Action<IGameEvent> Request { get; init; }

    public required Func<GameMap?> GetMap { get; init; }
    public required Func<IMapView?> GetMapView { get; init; }
    public required Func<EffectContext> GetEffects { get; init; }

    /// <summary>
    /// The ids of the entities this peer creates to place (starting entities, placements; the ids travel in the
    /// placement events): fresh ones by default. A reproducible source makes two plays of a game alike (the initiative
    /// order may break a tie by instance id).
    /// </summary>
    public Func<Guid> NewEntityId { get; set; } = Guid.NewGuid;

    /// <summary>
    /// Where this peer's player's starting entities go, in their order, each there or as near to it as it fits (none: from
    /// the far edge of their starting area on, see <see cref="StartingPlacement"/>). For arranged games, e.g. a fight to
    /// measure.
    /// </summary>
    public IReadOnlyList<LowAgeCommon.Vector2Int>? StartingPositions { get; set; }

    /// <summary>Creates and sets up an entity of the game (see <see cref="Game.CreateEntity"/>).</summary>
    public required Func<Data.Entity, Player, Guid, IList<Payment>, Entity> CreateEntity { get; init; }

    public GameMap? Map => GetMap();
    public IMapView? MapView => GetMapView();

    /// <summary>The map (once created).</summary>
    public GameMap RequiredMap => Map ?? throw new InvalidOperationException("The game has no map yet.");

    /// <summary>The map's view (once the map is created).</summary>
    public IMapView RequiredMapView 
        => MapView ?? throw new InvalidOperationException("The game's map has no view yet.");

    public Player PlayerOf(int stableId) => Players.First(p => p.StableId == stableId);

    public Data.Entity EntityBlueprint(EntityId id)
        => (Content.Entities.Units.FirstOrDefault(x => x.Id.Equals(id))
            ?? Content.Entities.Structures.FirstOrDefault(x => x.Id.Equals(id)) as Data.Entity)
           ?? Content.Entities.Doodads.First(x => x.Id.Equals(id));
}
