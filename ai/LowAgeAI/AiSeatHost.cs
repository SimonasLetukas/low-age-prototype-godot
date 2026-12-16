namespace LowAgeAI;

/// <summary>
/// The AI seats of a session, hosted by one human player's client (the host: the player who started the game): an
/// <see cref="AiPlayer"/> per seat. Each seat gets its own copy of every event the host receives, in the host's order
/// (no seat shares an object with the host's game or another seat's, as no two peers do); their requests go out
/// through <see cref="EventRequested"/>, to the server like the host's own; the host ticks them, e.g. every frame.
/// </summary>
public sealed class AiSeatHost : IDisposable
{
    public IReadOnlyList<AiPlayer> Seats { get; }

    /// <summary>A game event one of the seats sends to the server.</summary>
    public event Action<IGameEvent> EventRequested = delegate { };

    private readonly Func<string, IGameEvent> _deserialize;

    /// <param name="content">The session's content.</param>
    /// <param name="players">Every player of the session; the AI ones (<see cref="Player.IsAi"/>) are hosted.</param>
    /// <param name="options">The session's gameplay options.</param>
    /// <param name="deserialize">Reads an event as it travelled (the host's serializer).</param>
    /// <param name="random">Each seat's own random source (none: a new one per seat).</param>
    /// <param name="weights">The seats' bot weights (none: the defaults).</param>
    /// <param name="decide">What decides for each seat, given the seat and its game (none: the random bot).</param>
    public AiSeatHost(Data.Blueprint content, IReadOnlyList<Player> players, IGameOptions options,
        Func<string, IGameEvent> deserialize, Func<Player, Random>? random = null, BotWeights? weights = null,
        Func<Player, Game, IAiDecisions>? decide = null)
    {
        _deserialize = deserialize;
        Seats = players
            .Where(player => player.IsAi)
            .Select(seat => decide is null
                ? new AiPlayer(content, players, seat, random?.Invoke(seat) ?? new Random(), weights, options)
                : new AiPlayer(content, players, seat, game => decide(seat, game), options))
            .ToList();
        foreach (var seat in Seats)
            seat.EventRequested += OnEventRequested;
    }

    public bool IsEmpty => Seats.Count == 0;

    /// <summary>
    /// Every seat's least time between its steps in the action phase (see <see cref="AiPlayer.ActionStepDelay"/>).
    /// </summary>
    public TimeSpan ActionStepDelay
    {
        set
        {
            foreach (var seat in Seats)
                seat.ActionStepDelay = value;
        }
    }

    /// <summary>An event the host received, serialized as it travelled: each seat gets its own copy.</summary>
    public void Receive(string serializedEvent)
    {
        foreach (var seat in Seats)
            seat.Receive(_deserialize(serializedEvent));
    }

    /// <summary>A saved game's events (as saved), to continue it: each seat loads its own copy.</summary>
    public void Load(IReadOnlyList<string> savedEvents)
    {
        foreach (var seat in Seats)
            seat.Load(savedEvents.Select(_deserialize).ToList());
    }

    /// <summary>Each seat applies what it received so far and takes its next step (when it doesn't wait).</summary>
    /// <param name="elapsed">The time since the last tick (none: no time passed).</param>
    /// <returns>Whether any seat did something (wasn't idle).</returns>
    public bool Tick(TimeSpan? elapsed = null)
    {
        var active = false;
        foreach (var seat in Seats)
            active |= seat.Tick(elapsed ?? TimeSpan.Zero) is not AiTick.Idle;
        return active;
    }

    public void Dispose()
    {
        foreach (var seat in Seats)
        {
            seat.EventRequested -= OnEventRequested;
            seat.Dispose();
        }
    }

    private void OnEventRequested(IGameEvent gameEvent) => EventRequested(gameEvent);
}
