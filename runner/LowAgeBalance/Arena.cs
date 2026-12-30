using MultipurposePathfinding;

namespace LowAgeBalance;

/// <summary>One fight fought.</summary>
/// <param name="Value">
/// What is left of the first army minus what is left of the second, each by its vitals as a share of the most it had: from
/// -1 to 1.
/// </param>
/// <param name="Lost">What each side lost, in Scraps.</param>
public sealed record Outcome(Fight Fight, Variant Variant, int Seed, double Value, int Turns, bool IsDecided,
    (double First, double Second) Lost, IReadOnlyList<Choice> Choices, Session Session);

/// <summary>Fights fights: two armies on open ground, by the real rules.</summary>
public sealed class Arena(Experiment experiment, string dataJson)
{
    private readonly IReadOnlyDictionary<string, int> _scraps = ArenaContent.Scraps(dataJson);

    private static readonly Player First = PlayerOf(0, Data.FactionId.Revelators);
    private static readonly Player Second = PlayerOf(1, Data.FactionId.Uee);

    private static Player PlayerOf(int id, Data.FactionId faction) => new()
        { Id = id + 1, StableId = id, Name = $"Player {id}", Faction = faction, Team = new Team(id + 1), Ready = true };

    /// <param name="fighters">Who plays the first and the second army.</param>
    /// <param name="seed">Its dice and places; the armies' sides of the field swap from one seed to the next.</param>
    public Outcome Fight(Fight fight, Variant variant, int seed, Func<int, IFighter> fighters)
    {
        var (first, second) = (Units(fight.First), Units(fight.Second));
        var content = ArenaContent.Of(dataJson, [..experiment.Content, ..variant.Content],
            new Dictionary<Data.FactionId, IReadOnlyList<string>>
                { [First.Faction] = first, [Second.Faction] = second });
        var size = fight.Distance + 2 * Room;
        var isSwapped = seed % 2 == 0;
        var session = new ScenarioBuilder(content).WithPlayers(First, Second).WithSeed(seed).WithMap(Field(size))
            .WithOptions(new GameOptions(ResearchEnabled: experiment.Researched is false))
            .WithStartingPositions(First, Places(fight.FirstStarts, fight, first.Count, size, isSwapped))
            .WithStartingPositions(Second, Places(fight.SecondStarts, fight, second.Count, size, isSwapped is false))
            .Start();

        var peer = session.Peers[0];
        var standing = new Standing(peer.Game, _scraps);
        var choices = new List<Choice>();
        IFighter[] players = [fighters(0), fighters(1)];
        foreach (var player in players.OfType<TryingFighter>())
            player.Chosen += choices.Add;

        Fighting.PlayOn(session, players, experiment.Turns + 1, standing.GoesOn);
        return new Outcome(fight, variant, seed, standing.Value(), peer.Game.Turns.CurrentTurn, standing.IsDecided(),
            (standing.Lost(First), standing.Lost(Second)), choices, session);
    }

    private static List<string> Units(IReadOnlyDictionary<string, int> army)
        => army.SelectMany(unit => Enumerable.Repeat($"unit-{unit.Key}", unit.Value)).ToList();

    #region The field

    /// <summary>The ground around the armies' starts, on each side.</summary>
    private const int Room = 9;

    private static string Field(int size) => string.Join("\n", Enumerable.Range(0, size).Select(y => string.Concat(
        Enumerable.Range(0, size).Select(x => (x, y) switch
        {
            (0, 0) => '0', // the start areas a map needs; the armies start elsewhere
            _ when x == size - 1 && y == size - 1 => '1',
            _ => '.'
        }))));

    /// <summary>
    /// Where the units of an army start: around its middle, or around three middles as far from the enemy's, a third of the
    /// circle from each other.
    /// </summary>
    private static List<Vector2Int> Places(string starts, Fight fight, int units, int size, bool isFar)
    {
        var centre = size / 2.0;
        var (own, enemy) = isFar
            ? (centre + fight.Distance / 2.0, centre - fight.Distance / 2.0)
            : (centre - fight.Distance / 2.0, centre + fight.Distance / 2.0);
        switch (starts)
        {
            case "together":
                return Enumerable.Repeat(At(own, centre), units).ToList();
            case "apart":
                var facing = own > enemy ? 0 : Math.PI;
                return Enumerable.Range(0, units).Select(unit => facing + (unit % 3 - 1) * 2 * Math.PI / 3)
                    .Select(angle => At(enemy + fight.Distance * Math.Cos(angle), centre + fight.Distance * Math.Sin(angle)))
                    .ToList();
            default:
                throw new ArgumentException($"An army starts \"together\" or \"apart\", not \"{starts}\".");
        }

        Vector2Int At(double x, double y)
            => new((int)Math.Clamp(x, 1, size - 3), (int)Math.Clamp(y, 1, size - 3));
    }

    #endregion

    /// <summary>After so many turns without anybody hurt, nobody will be: long enough to walk up to each other.</summary>
    private const int QuietTurns = 7;

    /// <summary>How a fight stands.</summary>
    private sealed class Standing
    {
        private readonly Game _game;
        private readonly IReadOnlyDictionary<string, int> _scraps;
        private readonly Dictionary<Player, double> _most = [];
        private (double Vitals, int Turn) _changed;
        private readonly Dictionary<Player, double> _scrapsAtFirst;

        public Standing(Game game, IReadOnlyDictionary<string, int> scraps)
        {
            _game = game;
            _scraps = scraps;
            _scrapsAtFirst = new[] { First, Second }.ToDictionary(player => player, ScrapsOf);
            Look();
        }

        private double Left(Player player) => Actors(player).Sum(actor => Side.VitalsOf(actor));

        private IEnumerable<Actor> Actors(Player player) => _game.Entities.All.OfType<Actor>()
            .Where(actor => actor.Player.Equals(player) && actor.Lifecycle.IsBeingDestroyed is false);

        /// <summary>The most a side had counts as all of it: some units leave more behind than they were.</summary>
        private void Look()
        {
            foreach (var player in new[] { First, Second })
                _most[player] = Math.Max(_most.GetValueOrDefault(player, 1), Left(player));
        }

        public bool IsDecided() => Actors(First).Any() is false || Actors(Second).Any() is false;

        /// <summary>Whether it is worth going on: nobody won yet, and somebody was hurt or healed lately.</summary>
        public bool GoesOn()
        {
            Look();
            var vitals = Left(First) + Left(Second);
            if (vitals.Equals(_changed.Vitals) is false)
                _changed = (vitals, _game.Turns.CurrentTurn);
            return IsDecided() is false && _game.Turns.CurrentTurn - _changed.Turn < QuietTurns;
        }

        public double Value() => Left(First) / _most[First] - Left(Second) / _most[Second];

        /// <summary>What the side had at first minus what stands now, counting what units left behind.</summary>
        public double Lost(Player player) => Math.Max(0, _scrapsAtFirst[player] - ScrapsOf(player));

        private double ScrapsOf(Player player) => Actors(player).OfType<Unit>()
            .Sum(unit => _scraps.GetValueOrDefault(unit.Blueprint.Id.ToString()["unit-".Length..]));
    }
}
