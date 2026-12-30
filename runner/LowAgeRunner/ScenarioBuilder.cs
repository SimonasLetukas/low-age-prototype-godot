using LowAgeAI;

namespace LowAgeRunner;

/// <summary>
/// Builds a session: content, players (their factions and teams), a map (a text grid, see
/// <see cref="MapDefinition.FromTextGrid"/>; the standard map by default), gameplay options, the session's seed,
/// optionally a delivery seed (requests interleaved and events applied in random batches) and the human player hosting
/// the AI seats.
/// </summary>
public sealed class ScenarioBuilder(Data.Blueprint content)
{
    private readonly List<Player> _players = [];
    private MapDefinition _map = MapDefinition.FromTextGrid(StandardMaps.TwentyByTwenty, "standard-20x20");
    private GameOptions _options = new();
    private int _seed = 1;
    private int? _deliverySeed;
    private Player? _aiHost;
    private Func<Player, Game, IAiDecisions>? _aiDecisions;
    private Save? _save;
    private readonly Dictionary<int, IReadOnlyList<LowAgeCommon.Vector2Int>> _startingPositions = [];

    public ScenarioBuilder WithPlayers(params Player[] players)
    {
        _players.AddRange(players);
        return this;
    }

    public ScenarioBuilder WithMap(string textGrid)
    {
        _map = MapDefinition.FromTextGrid(textGrid);
        return this;
    }

    /// <summary>Where the player's starting entities go, in their order (<see cref="GameWorld.StartingPositions"/>).</summary>
    public ScenarioBuilder WithStartingPositions(Player player, IReadOnlyList<LowAgeCommon.Vector2Int> positions)
    {
        _startingPositions[player.StableId] = positions;
        return this;
    }

    public ScenarioBuilder WithOptions(GameOptions options)
    {
        _options = options;
        return this;
    }

    public ScenarioBuilder WithSeed(int seed)
    {
        _seed = seed;
        return this;
    }

    public ScenarioBuilder WithShuffledDelivery(int seed)
    {
        _deliverySeed = seed;
        return this;
    }

    /// <summary>
    /// The human player whose peer hosts the AI seats (the players with <see cref="Player.IsAi"/>), and what decides
    /// for each seat (none: the random bot).
    /// </summary>
    public ScenarioBuilder WithAiSeatsHostedBy(Player host, Func<Player, Game, IAiDecisions>? decide = null)
    {
        _aiHost = host;
        _aiDecisions = decide;
        return this;
    }

    /// <summary>
    /// The session continues the saved game (its map and events) instead of creating a map; its players take the save
    /// players' seats by stable id.
    /// </summary>
    public ScenarioBuilder Continuing(Save save)
    {
        _save = save;
        return this;
    }

    public Session Build() => new(content, _players, _map, _options, _seed, _deliverySeed, _aiHost, _save,
        _aiDecisions, _startingPositions);

    /// <summary>Builds the session and runs it until the first planning phase.</summary>
    public Session Start() => Build().Start();
}

/// <summary>Maps the runner plays on.</summary>
public static class StandardMaps
{
    /// <summary>
    /// 20×20 with some terrain variance, two free 4×4 starting areas close enough for random play to reach combat, and
    /// scraps and celestium in pairs (a 2×2 collector, extractor or Obelisk needs two of its resource's tiles under it),
    /// a celestium pair three tiles from each starting area (past where the starting entities spill), the two placed
    /// alike.
    /// </summary>
    public const string TwentyByTwenty = """
        ....................
        .****.......^^......
        .****..c....^^..~~..
        .****..c.......~~~..
        .****...............
        ......ss.......cc...
        ...^^...............
        ...^^.....~~........
        ..........~~...^....
        ........ss.....^....
        ....cc..............
        ...........~~.......
        ....^.......~~......
        ....^..........****.
        ...............****.
        ..~~...........****.
        ..~~....ss..c..****.
        ..........^^c.......
        .....cc...^^........
        ....................
        """;

    /// <summary>
    /// 30×30 with room for everything a faction has from the start (its structures, and a pair of scraps and of
    /// celestium tiles next to each starting area for those that need them), the same for both players: the lower half
    /// is the upper one turned around.
    /// </summary>
    public const string ThirtyByThirty = """
        ..............................
        ..******......................
        ..******......ss......^^......
        ..******..cc..........^^......
        ..******..............^.......
        ..******...........~~.........
        ..******....^......~~~....cc..
        ............^^................
        ..ss..........................
        ..ss......................ss..
        ......cc.......^..............
        ......cc.......^^.......^^....
        ...................~~...^^....
        .^^.........~..............cc.
        .^^.........~~................
        ................~~.........^^.
        .cc..............~.........^^.
        ....^^...~~...................
        ....^^.......^^.......cc......
        ..............^.......cc......
        ..ss......................ss..
        ..........................ss..
        ................^^............
        ..cc....~~~......^....******..
        .........~~...........******..
        .......^..............******..
        ......^^..........cc..******..
        ......^^......ss......******..
        ......................******..
        ..............................
        """;
}
