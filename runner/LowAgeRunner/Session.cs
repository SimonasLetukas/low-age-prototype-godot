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
/// </summary>
public sealed class Session
{
    public SessionCoordinator Coordinator { get; }
    public IReadOnlyList<Peer> Peers { get; }

    /// <summary>Every relayed event in order (what a save of this session holds).</summary>
    public IReadOnlyList<IGameEvent> Log => _log;

    /// <summary>How many sync points were compared so far.</summary>
    public int ConsistencyChecks { get; private set; }

    private readonly MapDefinition _map;
    private readonly Random? _delivery;
    private readonly List<IGameEvent> _log = [];
    private readonly HashSet<Guid> _relayed = [];
    private readonly List<(Peer Peer, IGameEvent Event)> _inbox = [];

    internal Session(Data.Blueprint content, IReadOnlyList<Player> players, MapDefinition map, GameOptions options,
        int seed, int? deliverySeed)
    {
        _map = map;
        _delivery = deliverySeed is { } value ? new Random(value) : null;
        Coordinator = new SessionCoordinator(() => players.Select(player => player.StableId).ToList(), () => false,
            new SharedRandom(seed))
        {
            Options = options
        };
        Coordinator.EventRaised += Relay;
        Peers = players
            .Select(player => new Peer(player, new Game(content, players, player, options),
                (peer, gameEvent) => _inbox.Add((peer, gameEvent))))
            .ToList();
    }

    /// <summary>
    /// Called when the peers differ at a sync point instead of throwing <see cref="PeersDivergedException"/> (e.g. to
    /// log it and play on).
    /// </summary>
    public Action<PeersDivergedException>? OnDivergence { get; set; }

    /// <summary>An event is being relayed, serialized as it travels (e.g. to check its serialization).</summary>
    public event Action<IGameEvent, string> Relaying = delegate { };

    public Peer Peer(Player player) => Peers.Single(peer => peer.Player.Equals(player));

    /// <summary>Creates the map and runs until the first planning phase (every peer initialized and ended turn 0).</summary>
    public Session Start()
    {
        Coordinator.CreateMap(_map);
        Run();
        return this;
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

    /// <summary>Whether the session is waiting for nothing (every event applied and every request relayed).</summary>
    public bool IsSettled => _inbox.Count == 0 && Peers.All(peer => peer.PendingCount == 0);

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
            ConsistencyChecks++;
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

    private static string Describe(IGameEvent syncPoint, Peer first, string firstSnapshot, Peer other,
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
