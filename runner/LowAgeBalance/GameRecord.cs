namespace LowAgeBalance;

/// <summary>Blows the sides exchanged in one place without a longer break.</summary>
/// <param name="Place">The nearest structure to the first blow and whose it is; none in the open.</param>
/// <param name="First">Whom the first side had in it, by id.</param>
public sealed record FightReport(int From, int To, (string Id, int Side)? Place, IReadOnlyList<string> First, IReadOnlyList<string> Second,
    int LostFirst, int LostSecond);

/// <summary>
/// A game between two players, as its metrics tell it (<see cref="MetricsFiles"/>): everything the tools say about a game
/// comes from here, whoever played it. The first side is the player with the lower number.
/// </summary>
public sealed class GameRecord
{
    /// <summary>How far past even the lead has to go to count as changed.</summary>
    private const double Clearly = 0.1;

    /// <summary>Blows farther apart than this, in tiles, are different fights.</summary>
    private const int Apart = 10;

    /// <summary>So are blows with more than so many turns without one between them.</summary>
    private const int Break = 2;

    private readonly IReadOnlyList<IReadOnlyDictionary<int, MetricsRow>> _rows;
    private readonly IReadOnlyList<int> _players;

    public Guid Id { get; }

    /// <summary>Everything that happened to either, in order.</summary>
    public IReadOnlyList<MetricsHappening> Happenings { get; }

    /// <summary>The last turn there are numbers of.</summary>
    public int LastTurn { get; }

    private GameRecord(Guid id, IReadOnlyList<int> players, IReadOnlyList<MetricsRow> rows, IReadOnlyList<MetricsHappening> happenings)
    {
        (Id, _players) = (id, players);
        _rows = players.Select(player => rows.Where(row => row.PlayerStableId == player && row.Turn > 0).GroupBy(row => row.Turn)
            .ToDictionary(turn => turn.Key, turn => turn.Last())).ToList();
        LastTurn = _rows.Min(side => side.Keys.Max());
        Happenings = happenings.OrderBy(each => each.Turn).ToList();
    }

    /// <summary>
    /// None when the metrics don't tell a whole game of two: they are from before every player and what happened was
    /// recorded, or a turn is missing.
    /// </summary>
    public static GameRecord? Of(Guid id, IReadOnlyList<MetricsRow> rows, IReadOnlyList<MetricsHappening> happenings)
    {
        var players = rows.Where(row => row.Turn > 0).Select(row => row.PlayerStableId).Distinct().Order().ToList();
        if (players.Count != 2 || players.Any(player => happenings.All(each => each.PlayerStableId != player)))
            return null;

        var record = new GameRecord(id, players, rows, happenings);
        return record._rows.All(side => Enumerable.Range(1, record.LastTurn).All(side.ContainsKey)) ? record : null;
    }

    public static GameRecord? Read(MetricsFiles files, Guid id) => Of(id, files.RowsOf(id), files.HappeningsOf(id));

    /// <summary>A side's numbers of a turn.</summary>
    public MetricsRow At(int side, int turn) => _rows[side][Math.Clamp(turn, 1, LastTurn)];

    /// <summary>A side's numbers with what it gained when the turn started: that is booked into the turn before.</summary>
    public MetricsRow GainedAt(int side, int turn) => At(side, turn - 1);

    /// <summary>What doesn't change from turn to turn, such as its name and faction.</summary>
    public MetricsRow About(int side) => At(side, 1);

    public int SideOf(MetricsHappening happening) => happening.PlayerStableId == _players[0] ? 0 : 1;

    public IEnumerable<MetricsHappening> Of(int side, params MetricsHappeningKind[] kinds)
        => Happenings.Where(each => SideOf(each) == side && kinds.Contains(each.Kind));

    /// <summary>Who won (0 or 1), none while undecided.</summary>
    public int? Winner => Loss is { } loss ? 1 - SideOf(loss) : null;

    /// <summary>Whether the loser gave up.</summary>
    public bool IsResigned => Loss is { Kind: MetricsHappeningKind.Resigned };

    private MetricsHappening? Loss => Happenings.FirstOrDefault(each => each.Kind is MetricsHappeningKind.Defeated or MetricsHappeningKind.Resigned);

    /// <summary>
    /// Who is ahead at the start of a turn, from -1 (the second) to 1: the mean of what each has more of in army and in
    /// what both gain, (a - b) / (a + b) each.
    /// </summary>
    public double LeadAt(int turn)
    {
        var (a, b) = (GainedAt(0, turn), GainedAt(1, turn));
        return new (double A, double B)[]
        {
            (At(0, turn).ArmyScraps, At(1, turn).ArmyScraps), (a.ResourcesScrapsGained, b.ResourcesScrapsGained),
            (a.ResourcesCelestiumGained, b.ResourcesCelestiumGained)
        }.Average(lane => lane.A + lane.B <= 0 ? 0 : (lane.A - lane.B) / (lane.A + lane.B));
    }

    /// <summary>The turns in which the lead went over to the other side.</summary>
    public IReadOnlyList<int> Swings => SwingsOf(Enumerable.Range(1, LastTurn).Select(LeadAt).ToList());

    /// <param name="leads">Turn after turn, from the first on.</param>
    public static IReadOnlyList<int> SwingsOf(IReadOnlyList<double> leads)
    {
        var (swings, last) = (new List<int>(), 0);
        for (var turn = 1; turn <= leads.Count; turn++)
        {
            var side = Math.Abs(leads[turn - 1]) >= Clearly ? Math.Sign(leads[turn - 1]) : 0;
            if (side == 0)
                continue;
            if (last != 0 && side != last)
                swings.Add(turn);
            last = side;
        }

        return swings;
    }

    #region Fights

    private sealed class Fight(MetricsHappening first, (string, int)? place)
    {
        public int From { get; } = first.Turn;
        public (string, int)? Place { get; } = place;
        public MetricsHappening Last { get; set; } = first;
        public Dictionary<Guid, (int Side, string Id)> Present { get; } = [];
        public int[] Lost { get; } = [0, 0];
    }

    /// <summary>In the order they started. Whoever dies counts for the last fight they were in.</summary>
    public IReadOnlyList<FightReport> Fights
    {
        get
        {
            var fights = new List<Fight>();
            foreach (var each in Happenings.Where(happening => happening.Kind is MetricsHappeningKind.Hit && happening.IsAgainstEnemy))
            {
                var fight = fights.LastOrDefault(known => each.Turn - known.Last.Turn <= Break && Far(known.Last, each) <= Apart);
                if (fight is null)
                    fights.Add(fight = new Fight(each, PlaceOf(each)));
                fight.Last = each;
                fight.Present[each.InstanceId] = (SideOf(each), each.Id);
                fight.Present[each.OtherInstanceId] = (1 - SideOf(each), each.OtherId);
            }

            foreach (var loss in Happenings.Where(each => each.Kind is MetricsHappeningKind.Lost))
                if (fights.LastOrDefault(fight => fight.From <= loss.Turn && fight.Present.ContainsKey(loss.InstanceId)) is { } fight)
                    fight.Lost[SideOf(loss)] += loss.Amount;

            return fights.Select(fight => new FightReport(fight.From, fight.Last.Turn, fight.Place, On(fight, 0), On(fight, 1),
                fight.Lost[0], fight.Lost[1])).ToList();
        }
    }

    private static IReadOnlyList<string> On(Fight fight, int side)
        => fight.Present.Values.Where(each => each.Side == side).Select(each => each.Id).Order(StringComparer.Ordinal).ToList();

    private (string, int)? PlaceOf(MetricsHappening hit)
    {
        var gone = Happenings.Where(each => each.Kind is MetricsHappeningKind.Lost && each.Turn < hit.Turn).Select(each => each.InstanceId).ToHashSet();
        return Happenings.Where(each => each.Kind is MetricsHappeningKind.Placed && IsStructure(each.Id) && each.Turn <= hit.Turn
                                        && gone.Contains(each.InstanceId) is false && Far(each, hit) <= Apart)
            .OrderBy(each => Far(each, hit)).Select(each => ((string, int)?)(each.Id, SideOf(each))).FirstOrDefault();
    }

    private static int Far(MetricsHappening one, MetricsHappening other) => Math.Max(Math.Abs(one.X - other.X), Math.Abs(one.Y - other.Y));

    #endregion

    public static bool IsStructure(string id) => id.StartsWith("structure-");
}
