using LowAgeCommon.Copying;
using LowAgeAI;

namespace LowAgeRunner;

/// <summary>
/// <para>
/// A game session played in one process: the relay (the server's part: an ordered event log and the core
/// <see cref="SessionCoordinator"/>) and one <see cref="Peer"/> per player. Peers send their requests to the relay,
/// which logs each event once, delivers it to every peer in the same order and lets the coordinator react (what it
/// raises is logged right after) — like the server does.
/// </para>
/// <para>
/// Like the network, the relay serializes each event once and every peer (and the coordinator) gets its own
/// deserialized copy: no peer shares an object (e.g. an ability focus) with another, or with the request it raised.
/// </para>
/// <para>
/// Delivery: requests a peer raises while applying events are relayed after them. Requests of several peers pending
/// at once are relayed in peer order by default; with a delivery seed they are interleaved at random (each peer's own
/// order kept) and peers apply random batches of events, like network timing varies.
/// </para>
/// <para>
/// Consistency check: at each sync point (right after <see cref="ActionPhaseStartedEvent"/> and each
/// <see cref="ActionEndedResponseEvent"/>, when no player's plans are pending) every peer's shared snapshot must be the
/// same; otherwise <see cref="PeersDivergedException"/>.
/// </para>
/// <para>
/// AI seats (players with <see cref="Player.IsAi"/>) have no peer: one human player's peer hosts them, like the host's
/// client does in the engine (<see cref="AiSeatHost"/>: each seat gets every event the host receives, as it travelled,
/// and its requests are relayed as the host's). The seats are ticked (<see cref="TickAiSeats"/>,
/// <see cref="RunWithAiSeats"/>), not run; their games are compared with the peers' at every sync point too (otherwise
/// <see cref="AiSeatDivergedException"/>).
/// </para>
/// <para>
/// A session can continue a saved game (<see cref="ScenarioBuilder.Continuing"/>): every peer and AI seat loads the
/// save's events, the relay starts with them logged, and the coordinator applies them while loading (it raises
/// nothing), like the server does.
/// </para>
/// </summary>
public sealed class Session
{
    public SessionCoordinator Coordinator { get; }
    public IReadOnlyList<Peer> Peers { get; }

    /// <summary>Ids drawn from a random source seeded by the game's seed and the player.</summary>
    private static Func<Guid> SeededIds(int seed, int playerStableId)
    {
        var random = new Random(unchecked(seed * 397) ^ playerStableId);
        return () =>
        {
            var bytes = new byte[16];
            random.NextBytes(bytes);
            return new Guid(bytes);
        };
    }

    /// <summary>Every relayed event in order (what a save of this session holds).</summary>
    public IReadOnlyList<IGameEvent> Log => _log;

    /// <summary>How many sync points were compared so far.</summary>
    public int ConsistencyChecks { get; private set; }

    /// <summary>
    /// Whether the peers are compared at every sync point (by default). Without it a game is played faster: for measuring
    /// the balance or trying something out, when finding bugs isn't the point. Not for a session with AI seats.
    /// </summary>
    public bool ComparesPeers
    {
        get => Peers.All(peer => peer.TakesSnapshots);
        set
        {
            if (value is false && AiSeats is not null)
                throw new NotSupportedException("The AI seats are compared with the peers' snapshots.");
            foreach (var peer in Peers)
                peer.TakesSnapshots = value;
        }
    }

    /// <summary>The AI seats, hosted by <see cref="AiHost"/>'s peer (none: no AI seat).</summary>
    public AiSeatHost? AiSeats { get; }

    /// <summary>The peer hosting the AI seats.</summary>
    public Peer? AiHost { get; }

    private readonly MapDefinition _map;
    private readonly Save? _save;
    private bool _loadingSave;
    private readonly Random? _delivery;
    private readonly List<IGameEvent> _log = [];
    private readonly HashSet<Guid> _relayed = [];
    private readonly List<(Peer Peer, IGameEvent Event)> _inbox = [];

    /// <summary>Each AI seat's snapshots at sync points not compared yet (by the event's id).</summary>
    private readonly Dictionary<Player, Dictionary<Guid, string>> _seatSnapshots = [];

    /// <summary>The peers' agreed snapshots at sync points the AI seats haven't all compared yet.</summary>
    private readonly Dictionary<Guid, string> _agreedSnapshots = [];

    internal Session(Data.Blueprint content, IReadOnlyList<Player> players, MapDefinition map, GameOptions options,
        int seed, int? deliverySeed, Player? aiHost = null, Save? save = null,
        Func<Player, Game, IAiDecisions>? aiDecisions = null,
        IReadOnlyDictionary<int, IReadOnlyList<LowAgeCommon.Vector2Int>>? startingPositions = null)
    {
        _map = map;
        _save = save;
        _delivery = deliverySeed is { } value ? new Random(value) : null;
        Coordinator = new SessionCoordinator(() => players.Select(player => player.StableId).ToList(),
            () => _loadingSave, new SharedRandom(seed))
        {
            Options = options
        };
        Coordinator.EventRaised += Relay;
        Peers = players
            .Where(player => player.IsAi is false)
            .Select(player => new Peer(player, new Game(content, players, player, options)
                {
                    // Reproducible ids make a seed play the same twice; a continued save keeps fresh ones (a restarted
                    // sequence would repeat the ids of its entities)
                    NewEntityId = save is null ? SeededIds(seed, player.StableId) : Guid.NewGuid,
                    StartingPositions = startingPositions?.GetValueOrDefault(player.StableId)
                },
                (peer, gameEvent) => _inbox.Add((peer, gameEvent))))
            .ToList();

        if (players.Any(player => player.IsAi) is false)
            return;

        AiHost = Peer(aiHost ?? throw new ArgumentException("AI seats need a human player's peer to host them."));
        AiSeats = new AiSeatHost(content, players, options, SaveReplay.Serializer.Deserialize,
            seat => new Random(seed + seat.StableId), decide: aiDecisions);
        AiSeats.EventRequested += gameEvent => _inbox.Add((AiHost, gameEvent));
        foreach (var seat in AiSeats.Seats)
        {
            var snapshots = _seatSnapshots[seat.Player] = [];
            seat.Game.Events.Executed += gameEvent =>
            {
                if (IsSyncPoint(gameEvent))
                    snapshots[gameEvent.Id] = GameSnapshot.Capture(seat.Game, sharedOnly: true);
            };
        }
    }

    /// <summary>
    /// Called when the peers differ at a sync point instead of throwing <see cref="PeersDivergedException"/> (e.g. to
    /// log it and play on).
    /// </summary>
    public Action<PeersDivergedException>? OnDivergence { get; set; }

    /// <summary>An event is being relayed, serialized as it travels (e.g. to check its serialization).</summary>
    public event Action<IGameEvent, string> Relaying = delegate { };

    public Peer Peer(Player player) => Peers.Single(peer => peer.Player.Equals(player));

    private static readonly CopyRules CopyRules = GameCopies.Rules(typeof(Session), typeof(Peer), typeof(RecordingHost),
        typeof(RecordingMapView));

    /// <summary>
    /// A copy of the session as it stands, every peer's game included, which goes on by itself (e.g. to try something
    /// out): with the same commands it goes on as this one would, dice included. What listens to this session from outside
    /// (bots, checks) doesn't listen to the copy. Not for a session with AI seats.
    /// </summary>
    public Session Copy() => new ObjectCopier(CopyRules).Copy(this);

    /// <summary>
    /// Creates the map and runs (ticking the AI seats, if any) until the first planning phase: every player initialized
    /// and ended turn 0.
    /// </summary>
    public Session Start()
    {
        if (_save is not null)
            LoadSave(_save);
        else
            Coordinator.CreateMap(_map);

        if (AiSeats is null)
            return Run();

        return RunWithAiSeats(() => Peers.All(peer => peer.Game.Turns.CurrentTurn >= 1)
                                    && AiSeats.Seats.All(seat => seat.Game.LoadingSavedGame is false));
    }

    /// <summary>
    /// The saved game's events: logged as relayed, loaded by every peer and AI seat, applied by the coordinator while
    /// loading.
    /// </summary>
    private void LoadSave(Save save)
    {
        foreach (var peer in Peers)
            peer.Game.Events.Load(save.Events.Select(SaveReplay.Serializer.Deserialize).ToList());
        AiSeats?.Load(save.Events.ToList());

        _loadingSave = true;
        foreach (var json in save.Events)
        {
            var logged = SaveReplay.Serializer.Deserialize(json);
            _relayed.Add(logged.Id);
            _log.Add(logged);
            Coordinator.HandleEvent(logged);
        }

        _loadingSave = false;
    }

    /// <summary>
    /// The AI seats apply what they received and take their next step (see <see cref="AiSeatHost.Tick"/>); their
    /// requests wait for the next <see cref="Run"/>.
    /// </summary>
    /// <param name="elapsed">The time since the last tick (none: no time passed; see
    /// <see cref="AiPlayer.ActionStepDelay"/>).</param>
    /// <returns>Whether any seat did something.</returns>
    public bool TickAiSeats(TimeSpan? elapsed = null)
    {
        if (AiSeats is null)
            return false;

        var active = AiSeats.Tick(elapsed);
        CompareAiSeats();
        return active;
    }

    /// <summary>
    /// Runs and ticks the AI seats in turn until the condition holds, or until nothing is left to do: everything
    /// relayed and applied, and no seat acting (e.g. they wait for a human player).
    /// </summary>
    public Session RunWithAiSeats(Func<bool>? until = null, int maximumRounds = 10_000)
    {
        for (var round = 0; round < maximumRounds; round++)
        {
            Run();
            if (until?.Invoke() is true)
                return this;

            var active = TickAiSeats();
            if (active is false && IsSettled)
                return this;
        }

        throw new InvalidOperationException($"The session with AI seats didn't settle within {maximumRounds} rounds.");
    }

    /// <summary>
    /// Runs until nothing is pending: peers apply their events, their requests are relayed, sync points compared.
    /// </summary>
    public Session Run(int maximumSteps = 100_000)
    {
        for (var step = 0; step < maximumSteps; step++)
        {
            var applied = 0;
            foreach (var peer in InDeliveryOrder(Peers))
                applied += peer.ApplyPending(_delivery is null ? int.MaxValue : _delivery.Next(1, 9));

            CompareSyncPoints();

            if (_inbox.Count == 0 && applied == 0 && Peers.All(peer => peer.PendingCount == 0))
                return this;

            RelayInbox();
        }

        throw new InvalidOperationException($"The session didn't settle within {maximumSteps} steps.");
    }

    /// <summary>
    /// Whether the session is waiting for nothing: every request relayed and every event applied (by the AI seats too).
    /// </summary>
    public bool IsSettled => _inbox.Count == 0 && Peers.All(peer => peer.PendingCount == 0)
                             && (AiSeats?.Seats.All(seat => seat.Game.Events.PendingCount == 0) ?? true);

    internal static bool IsSyncPoint(IGameEvent gameEvent)
        => gameEvent is ActionPhaseStartedEvent or ActionEndedResponseEvent;

    private void RelayInbox()
    {
        var requests = _inbox.ToList();
        _inbox.Clear();

        foreach (var (_, gameEvent) in _delivery is null ? requests : Interleaved(requests))
        {
            if (_relayed.Contains(gameEvent.Id) is false)
                Relay(gameEvent);
        }
    }

    private void Relay(IGameEvent gameEvent)
    {
        _relayed.Add(gameEvent.Id);
        var json = SaveReplay.Serializer.Serialize(gameEvent);
        Relaying(gameEvent, json);
        var logged = SaveReplay.Serializer.Deserialize(json);
        _log.Add(logged);
        foreach (var peer in Peers)
            peer.Game.Events.Receive(SaveReplay.Serializer.Deserialize(json));
        AiSeats?.Receive(json);

        Coordinator.HandleEvent(logged);
    }

    private void CompareSyncPoints()
    {
        var complete = Peers[0].SyncSnapshots.Keys
            .Where(id => Peers.All(peer => peer.SyncSnapshots.ContainsKey(id)))
            .ToList();

        foreach (var id in complete)
        {
            var expected = Peers[0].SyncSnapshots[id];
            foreach (var peer in Peers.Skip(1))
            {
                if (peer.SyncSnapshots[id] == expected)
                    continue;

                var divergence = new PeersDivergedException(_log.First(e => e.Id == id), Peers[0], expected, peer,
                    peer.SyncSnapshots[id]);
                if (OnDivergence is null)
                    throw divergence;
                OnDivergence(divergence);
            }

            foreach (var peer in Peers)
                peer.SyncSnapshots.Remove(id);
            if (AiSeats is not null)
                _agreedSnapshots[id] = expected;
            ConsistencyChecks++;
        }

        CompareAiSeats();
    }

    /// <summary>Each AI seat's snapshots at sync points the peers agreed on must be theirs.</summary>
    private void CompareAiSeats()
    {
        if (AiSeats is null)
            return;

        foreach (var (seat, snapshots) in _seatSnapshots)
        {
            foreach (var (id, snapshot) in snapshots.Where(pair => _agreedSnapshots.ContainsKey(pair.Key)).ToList())
            {
                if (snapshot != _agreedSnapshots[id])
                    throw new AiSeatDivergedException(_log.First(e => e.Id == id), AiHost!, _agreedSnapshots[id], seat,
                        snapshot);
                snapshots.Remove(id);
            }
        }

        foreach (var id in _agreedSnapshots.Keys.ToList())
        {
            if (_seatSnapshots.Values.All(snapshots => snapshots.ContainsKey(id) is false)
                && AiSeats.Seats.All(seat => seat.Game.Events.PendingCount == 0))
                _agreedSnapshots.Remove(id);
        }
    }

    private IEnumerable<Peer> InDeliveryOrder(IReadOnlyList<Peer> peers)
        => _delivery is null ? peers : peers.OrderBy(_ => _delivery.Next()).ToList();

    /// <summary>The requests interleaved at random, each peer's own requests staying in their order.</summary>
    private List<(Peer Peer, IGameEvent Event)> Interleaved(List<(Peer Peer, IGameEvent Event)> requests)
    {
        var byPeer = requests.GroupBy(request => request.Peer)
            .Select(group => new Queue<(Peer, IGameEvent)>(group))
            .ToList();
        var result = new List<(Peer, IGameEvent)>();
        while (byPeer.Any(queue => queue.Count > 0))
        {
            var candidates = byPeer.Where(queue => queue.Count > 0).ToList();
            result.Add(candidates[_delivery!.Next(candidates.Count)].Dequeue());
        }

        return result;
    }
}

/// <summary>Peers that should agree had different shared states at a sync point.</summary>
public sealed class PeersDivergedException(IGameEvent syncPoint, Peer first, string firstSnapshot, Peer other,
    string otherSnapshot) : Exception(Describe(syncPoint, first, firstSnapshot, other, otherSnapshot))
{
    public IGameEvent SyncPoint { get; } = syncPoint;
    public Peer First { get; } = first;
    public Peer Other { get; } = other;

    /// <summary>Each peer's shared snapshot at the sync point.</summary>
    public string FirstSnapshot { get; } = firstSnapshot;
    public string OtherSnapshot { get; } = otherSnapshot;

    /// <summary>The first differing snapshot line on each peer.</summary>
    public (string First, string Other) FirstDifference
    {
        get
        {
            var firstLines = firstSnapshot.Split('\n');
            var otherLines = otherSnapshot.Split('\n');
            var line = Enumerable.Range(0, Math.Max(firstLines.Length, otherLines.Length))
                .First(i => i >= firstLines.Length || i >= otherLines.Length || firstLines[i] != otherLines[i]);
            return (line < firstLines.Length ? firstLines[line].Trim() : "(nothing)",
                line < otherLines.Length ? otherLines[line].Trim() : "(nothing)");
        }
    }

    internal static string Describe(IGameEvent syncPoint, object first, string firstSnapshot, object other,
        string otherSnapshot)
    {
        var firstLines = firstSnapshot.Split('\n');
        var otherLines = otherSnapshot.Split('\n');
        var line = Enumerable.Range(0, Math.Max(firstLines.Length, otherLines.Length))
            .First(i => i >= firstLines.Length || i >= otherLines.Length || firstLines[i] != otherLines[i]);
        string At(string[] lines) => line < lines.Length ? lines[line].Trim() : "(nothing)";
        string Context(string[] lines) => string.Join("\n", lines.Skip(Math.Max(0, line - 30)).Take(40));
        return $"The peers differ after {syncPoint.GetType().Name} at snapshot line {line + 1}: " +
               $"{first} has '{At(firstLines)}', {other} has '{At(otherLines)}'.\n" +
               $"--- {first}:\n{Context(firstLines)}\n--- {other}:\n{Context(otherLines)}";
    }
}

/// <summary>An AI seat's game had a different shared state than the peers' at a sync point.</summary>
public sealed class AiSeatDivergedException(IGameEvent syncPoint, Peer host, string hostSnapshot, Player seat,
    string seatSnapshot) : Exception(PeersDivergedException.Describe(syncPoint, host, hostSnapshot,
    $"AI seat of player {seat.StableId}", seatSnapshot))
{
    public IGameEvent SyncPoint { get; } = syncPoint;
    public Player Seat { get; } = seat;
}
