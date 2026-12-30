using MultipurposePathfinding;

namespace LowAgeBalance;

/// <summary>One fight fought.</summary>
/// <param name="Value">
/// What is left of the first army minus what is left of the second, each by its vitals as a share of the most it had: from
/// -1 to 1.
/// </param>
/// <param name="Lost">What each side lost, in Scraps.</param>
public sealed record Outcome(Fight Fight, Variant Variant, int Seed, double Value, int Turns, bool IsDecided,
    (double First, double Second) Lost, IReadOnlyList<Choice> Choices, Session Session)
{
    /// <summary>Whether a side that had stayed away was made to charge (<see cref="Fight.StormedBy"/>).</summary>
    public bool WasMadeToCome { get; init; }
}

/// <summary>Fights fights: two armies on open ground, by the real rules.</summary>
public sealed class Arena(Experiment experiment, string dataJson)
{
    private readonly IReadOnlyDictionary<string, int> _scraps = new Practices(dataJson).ScrapsOf(experiment.Matchups ?? new Matchups());

    private static readonly Player First = PlayerOf(0, Data.FactionId.Revelators);
    private static readonly Player Second = PlayerOf(1, Data.FactionId.Uee);

    private static Player PlayerOf(int id, Data.FactionId faction) => new()
        { Id = id + 1, StableId = id, Name = $"Player {id}", Faction = faction, Team = new Team(id + 1), Ready = true };

    /// <param name="fighters">Who plays the first and the second army.</param>
    /// <param name="seed">Its dice and places; the armies' sides of the field swap from one seed to the next.</param>
    public Outcome Fight(Fight fight, Variant variant, int seed, Func<int, IFighter> fighters)
    {
        var session = Start(fight, variant, seed);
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

    /// <summary>Both armies on the field, before anybody did anything.</summary>
    public Session Start(Fight fight, Variant variant, int seed)
    {
        var (first, second) = (Entities(fight.First), Entities(fight.Second));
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
        Station(session, First, fight.First);
        Station(session, Second, fight.Second);
        if (fight.SecondFort.Count > 0)
            Fortify(session, fight.SecondFort, Middle(fight, size, isSwapped is false));
        return session;
    }

    /// <summary>
    /// Units that stand on a structure of their own are put onto it as a player would place them, once it stands: at the
    /// very start there is nothing to stand on yet.
    /// </summary>
    private void Station(Session session, Player player, IReadOnlyDictionary<string, int> army)
    {
        var peer = session.Peer(player);
        var game = peer.Game;
        foreach (var (unit, count) in army.Where(entity => IsStationed(entity.Key)))
        {
            var structures = game.Entities.All.OfType<Structure>().Where(structure => structure.Player.Equals(player)).Take(count).ToList();
            if (structures.Count < count)
                throw new InvalidOperationException($"Only {structures.Count} of {count} {unit} have something to stand on.");
            foreach (var structure in structures)
                Place(session, player, $"unit-{unit}", structure.PrimaryPosition);
        }
    }

    /// <summary>
    /// The fort's structures are placed, stand after a turn in which nobody does anything, and then its units are put onto
    /// them.
    /// </summary>
    private static void Fortify(Session session, IReadOnlyList<Placed> fort, Vector2Int middle)
    {
        foreach (var structure in fort.Where(each => IsStructure(each.Entity)))
            Place(session, Second, structure.Entity, middle + new Vector2Int(structure.X, structure.Y), structure.Turns);
        Fighting.PlayOn(session, [new IdleFighter(), new IdleFighter()], session.Peers[0].Game.Turns.CurrentTurn + 1);
        foreach (var unit in fort.Where(each => IsStructure(each.Entity) is false))
            Place(session, Second, unit.Entity, middle + new Vector2Int(unit.X, unit.Y));
    }

    private static void Place(Session session, Player player, string id, Vector2Int at, int turns = 0)
    {
        var peer = session.Peer(player);
        var game = peer.Game;
        var blueprint = game.Content.Entities.Units.Cast<Data.Entity>().Concat(game.Content.Entities.Structures)
            .Single(each => each.Id.ToString() == id);
        var entity = game.CreateEntity(blueprint, player, game.NewEntityId(), []);
        entity.PrimaryPosition = at;
        for (var turn = 0; turn < turns; turn++)
            (entity as Actor)?.RotateClockwise();
        entity.DeterminePlacementValidity(game.Map!.Grid.GetHighestTiles(entity.OccupyingPositions), null, false, game.Resources,
            game.Research, game.Content, game.Map.Grid.EntitiesOn, game.Map.CanStandWhereItIs);
        if (peer.LocalPlayer.PlaceCandidate(entity) is false)
            throw new InvalidOperationException($"No {id} can stand at {at}.");
        session.Run();
    }

    private bool IsStationed(string unit) => experiment.Matchups?.With.GetValueOrDefault(unit, []).Any(IsStructure) is true;

    /// <summary>So many of the unit, with what it can't do without (<see cref="Matchups.With"/>).</summary>
    public IReadOnlyDictionary<string, int> WithCompany(string unit, int count)
        => experiment.Matchups?.Army(unit, count) ?? new Dictionary<string, int> { [unit] = count };

    /// <summary>The ids of the entities that start by themselves; anything but a unit is named by its whole id.</summary>
    private List<string> Entities(IReadOnlyDictionary<string, int> army) => army.Where(entity => IsStationed(entity.Key) is false)
        .SelectMany(entity => Enumerable.Repeat(IsStructure(entity.Key) ? entity.Key : $"unit-{entity.Key}", entity.Value)).ToList();

    private static bool IsStructure(string name) => name.StartsWith("structure-");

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

    private static Vector2Int Middle(Fight fight, int size, bool isFar)
        => new((int)((size + (isFar ? fight.Distance : -fight.Distance)) / 2.0), size / 2);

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
                return Enumerable.Repeat(Middle(fight, size, isFar), units).ToList();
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
        private readonly Dictionary<Player, double> _mostScraps = [];

        public Standing(Game game, IReadOnlyDictionary<string, int> scraps)
        {
            _game = game;
            _scraps = scraps;
            Look();
        }

        private double Left(Player player) => Units(player).Sum(unit => Side.VitalsOf(unit));

        /// <summary>What they stand on doesn't count: whoever has no units left has lost.</summary>
        private IEnumerable<Unit> Units(Player player) => _game.Entities.All.OfType<Unit>()
            .Where(actor => actor.Player.Equals(player) && actor.Lifecycle.IsBeingDestroyed is false);

        /// <summary>The most a side had counts as all of it: some units leave more behind than they were, some come late.</summary>
        private void Look()
        {
            foreach (var player in new[] { First, Second })
            {
                _most[player] = Math.Max(_most.GetValueOrDefault(player, 1), Left(player));
                _mostScraps[player] = Math.Max(_mostScraps.GetValueOrDefault(player), ScrapsOf(player));
            }
        }

        public bool IsDecided() => Units(First).Any() is false || Units(Second).Any() is false;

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

        /// <summary>The most the side had minus what stands now, counting what units left behind.</summary>
        public double Lost(Player player) => Math.Max(0, _mostScraps[player] - ScrapsOf(player));

        private double ScrapsOf(Player player) => Units(player)
            .Sum(unit => _scraps.GetValueOrDefault(unit.Blueprint.Id.ToString()["unit-".Length..]));
    }
}
