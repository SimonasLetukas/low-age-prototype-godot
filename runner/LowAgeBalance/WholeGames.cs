using System.Diagnostics;
using LowAgeAI;

namespace LowAgeBalance;

/// <summary>What a side has when a turn starts.</summary>
/// <param name="Army">Its fighters in Scraps (<see cref="Knowledge.WorthOf"/>).</param>
/// <param name="Income">What it gains each turn, by resource.</param>
/// <param name="Structures">How many stand.</param>
public sealed record Standings(float Army, IReadOnlyDictionary<string, int> Income, IReadOnlyDictionary<string, int> Structures,
    IReadOnlyDictionary<string, int> Units, int Scraps);

/// <summary>A game two plans played.</summary>
/// <param name="Turns">Both sides at the start of each turn.</param>
/// <param name="Winner">0 or 1, none while undecided.</param>
public sealed record PlayedGame(Plan First, Plan Second, int Seed, int? Winner, int LastTurn,
    IReadOnlyList<(Standings First, Standings Second)> Turns, double Seconds, string Commands)
{
    /// <summary>
    /// Who is ahead at the start of a turn, from -1 (the second) to 1: the mean of what each has more of in army and in
    /// what both gain each turn, (a - b) / (a + b) each.
    /// </summary>
    public double LeadAt(int turn)
    {
        var (first, second) = Turns[Math.Clamp(turn, 1, Turns.Count) - 1];
        var gains = first.Income.Keys.Intersect(second.Income.Keys).Select(resource => (A: (double)first.Income[resource], B: (double)second.Income[resource]));
        return gains.Append((first.Army, second.Army)).Select(lane => lane.A + lane.B <= 0 ? 0 : (lane.A - lane.B) / (lane.A + lane.B)).Average();
    }

    /// <summary>How far past even the lead has to go to count as changed.</summary>
    private const double Clearly = 0.1;

    /// <summary>The turns in which the lead went over to the other side.</summary>
    public IReadOnlyList<int> Swings
    {
        get
        {
            var swings = new List<int>();
            var last = 0;
            for (var turn = 1; turn <= Turns.Count; turn++)
            {
                var side = LeadAt(turn) is var lead && Math.Abs(lead) >= Clearly ? Math.Sign(lead) : 0;
                if (side == 0)
                    continue;
                if (last != 0 && side != last)
                    swings.Add(turn);
                last = side;
            }

            return swings;
        }
    }
}

/// <summary>Plays whole games between plans: the original start, research played, a real map.</summary>
public sealed class WholeGames(string dataJson, string map, IReadOnlyDictionary<(string Unit, string Foe), double> values)
{
    private readonly Data.Blueprint _content = ArenaContent.Read(dataJson);
    private readonly IReadOnlyDictionary<string, int> _prices = new Practices(dataJson).ScrapsOf(new Matchups());

    public PlayedGame Play(Plan first, Plan second, int seed, int turns, Action<string>? tell = null)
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
        session.Start();

        var game = session.Peers[0].Game;
        var knowledge = session.Peers.Select(peer => new Knowledge(peer, _prices)).ToList();
        var rows = new List<(Standings, Standings)>();
        void Note() => rows.Add((Of(game, players[0], knowledge[0]), Of(game, players[1], knowledge[1])));

        var bots = new List<PlannedBot>();
        var played = new BotGame(session, seed, peer =>
        {
            var bot = new PlannedBot(peer, plans[peer.Player.StableId], _prices, values, new Random(seed * 31 + peer.Player.StableId));
            bots.Add(bot);
            return bot;
        });
        var turn = 1;
        while (turn < turns && game.Defeat.IsGameOver is false)
        {
            Note();
            tell?.Invoke($"T{turn,-3} {Told(rows[^1].Item1)}\n       {bots[0].Told}\n     {Told(rows[^1].Item2)}\n       {bots[1].Told}");
            turn = played.Play(turn + 1);
        }

        Note();
        int? winner = game.Defeat.IsGameOver ? game.Defeat.IsDefeated(players[0]) ? 1 : 0 : null;
        return new PlayedGame(first, second, seed, winner, turn, rows, watch.Elapsed.TotalSeconds, string.Join("; ", bots.Select(bot =>
            string.Join(", ", bot.Accepted.Select(each => $"{each.Value} {each.Key}")) + " (refused: "
            + string.Join(", ", bot.Refused.SelectMany(kind => kind.Value.Select(each => $"{each.Value} {kind.Key}: {each.Key}"))) + ")")));
    }

    private static Standings Of(Game game, Player player, Knowledge knowledge)
    {
        var own = game.Entities.All.OfType<Actor>().Where(actor => actor.Player.Equals(player) && actor.Lifecycle.IsCompleted).ToList();
        IReadOnlyDictionary<string, int> Counted(IEnumerable<Actor> actors) => actors.GroupBy(actor => actor.Blueprint.Id.ToString().Split('-', 2)[1])
            .OrderBy(each => each.Key).ToDictionary(each => each.Key, each => each.Count());
        return new Standings(own.Sum(knowledge.WorthOf),
            game.Resources.GetActualPlayerIncome(player, 1, 1).GroupBy(each => each.Resource.ToString()["resource-".Length..])
                .ToDictionary(each => each.Key, each => each.Sum(payment => payment.Amount)),
            Counted(own.OfType<Structure>()), Counted(own.OfType<Unit>()),
            game.Resources.GetCurrentPlayerStockpile(player).Where(each => each.Resource.ToString() == "resource-scraps").Sum(each => each.Amount));
    }

    private static string Told(Standings side) => $"army {side.Army,4:0}, {side.Scraps,3} Scraps, " +
        $"+{string.Join(" +", side.Income.Where(each => each.Value != 0).Select(each => $"{each.Value} {each.Key}"))} | " +
        string.Join(" ", side.Structures.Concat(side.Units).Select(each => $"{each.Value} {each.Key}"));
}
