using System.Diagnostics;
using LowAgeAI;

namespace LowAgeBalance;

/// <summary>A game two plans played, with its metrics.</summary>
/// <param name="Commands">How often the bots gave and were refused which, for whoever looks into it.</param>
public sealed record PlayedGame(Plan First, Plan Second, int Seed, GameRecord Record, double Seconds, string Commands);

/// <summary>Plays whole games between plans: the original start, research played, a real map.</summary>
/// <param name="map">As a text grid.</param>
/// <param name="values">How a unit does against another for the same price, -1 to 1.</param>
public sealed class WholeGames(string dataJson, string map, string mapName, IReadOnlyDictionary<(string Unit, string Foe), double> values)
{
    private readonly Data.Blueprint _content = ArenaContent.Read(dataJson);

    /// <param name="metrics">Where the game's metrics go, as every game's do.</param>
    /// <param name="saved">Gets the game's save at the end.</param>
    public PlayedGame Play(Plan first, Plan second, int seed, int turns, MetricsFiles metrics, Action<string>? tell = null, Action<Save>? saved = null)
    {
        var watch = Stopwatch.StartNew();
        Plan[] plans = [first, second];
        var players = plans.Select((plan, i) => new Player
        {
            Id = i + 1, StableId = i, Name = plan.Name, Faction = _content.Factions.Single(each => each.Id.ToString() == plan.Faction).Id,
            Team = new MultipurposePathfinding.Team(i + 1), Ready = true
        }).ToArray();
        var session = new ScenarioBuilder(_content).WithPlayers(players).WithSeed(seed).WithMap(map)
            .WithOptions(new GameOptions(ResearchEnabled: true)).Build();
        session.ComparesPeers = false;
        var game = session.Peers[0].Game;
        var (id, playedAt, hash) = (Guid.NewGuid(), DateTimeOffset.UtcNow, Data.Blueprint.ComputeHash(dataJson));
        SaveMetrics.WriteTo(metrics, game, id, mapName, hash, playedAt, isAi: _ => true);
        session.Start();

        var bots = new List<PlannedBot>();
        var worth = new ScrapsWorth(_content);
        var played = new BotGame(session, seed, peer =>
        {
            var bot = new PlannedBot(peer, plans[peer.Player.StableId], worth, values, new Random(seed * 31 + peer.Player.StableId));
            bots.Add(bot);
            return bot;
        });
        // A turn's numbers are complete once the next one starts
        for (var turn = 1; turn <= turns && game.Defeat.IsGameOver is false;)
        {
            tell?.Invoke($"Turn {turn}: {bots[0].Told}\n         {bots[1].Told}");
            turn = played.Play(turn + 1);
        }

        saved?.Invoke(Save.Of(game, SaveReplay.Serializer.Serialize, hash, playedAt) with { GameId = id, MapLocation = mapName });
        var record = GameRecord.Read(metrics, id) ?? throw new InvalidOperationException("The game left no metrics.");
        return new PlayedGame(first, second, seed, record, watch.Elapsed.TotalSeconds, string.Join("; ", bots.Select(bot =>
            string.Join(", ", bot.Accepted.Select(each => $"{each.Value} {each.Key}")) + " (refused: "
            + string.Join(", ", bot.Refused.SelectMany(kind => kind.Value.Select(each => $"{each.Value} {kind.Key}: {each.Key}"))) + ")")));
    }
}
