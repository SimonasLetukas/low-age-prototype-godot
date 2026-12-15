using System.Diagnostics;

namespace LowAgeRunner;

/// <summary>
/// <para>
/// Liveness and runaway checks of a session (on one peer's game, the turn flow is the same on every peer):
/// </para>
/// <list type="bullet">
/// <item>every ability execution is acknowledged by every player once the session settled (the server waits for that
/// before the game goes on);</item>
/// <item>an action phase takes at most as many actions as its initiative queue had actors;</item>
/// <item>a turn holds at most <see cref="MaximumEventsPerTurn"/> events: past that the game is a runaway (e.g. an
/// endless chain of triggers) and is stopped (<see cref="RunawayException"/>), reported with the event types that
/// dominate it.</item>
/// </list>
/// <para>
/// It also measures each turn (events, the event types that dominate, how long it took) for the report's slowest and
/// busiest turns; timing is reported, not checked, since parallel games make it vary.
/// </para>
/// See docs/claude/bot-verification-plan.md.
/// </summary>
public sealed class Liveness(IReadOnlyList<int> players, Func<IReadOnlyList<IGameEvent>> log,
    int maximumEventsPerTurn = Liveness.DefaultMaximumEventsPerTurn)
{
    /// <summary>
    /// The busiest turn of 300 bot games had 65 events (2026-12-15); a turn with this many is a runaway.
    /// </summary>
    public const int DefaultMaximumEventsPerTurn = 1_000;

    public int MaximumEventsPerTurn { get; } = maximumEventsPerTurn;

    /// <summary>A broken liveness rule (described on the game it was found on, if any).</summary>
    public event Action<Game?, BotFinding> Found = delegate { };

    /// <summary>Each turn played so far: its events, the types that dominate them and how long it took.</summary>
    public IReadOnlyList<TurnMeasure> Turns => _turns;

    public sealed record TurnMeasure(int Turn, int Events, string DominantEvents, TimeSpan Duration);

    private readonly List<TurnMeasure> _turns = [];
    private readonly Dictionary<Guid, HashSet<int>> _unacknowledged = [];
    private int _logChecked;

    private int _turn = -1;
    private readonly Dictionary<string, int> _eventsThisTurn = [];
    private readonly Stopwatch _turnTime = new();
    private int _actionsAllowed;
    private int _actionsTaken;
    private bool _runaway;

    /// <summary>
    /// Follows a session: its players, its event log, and the first peer's game as it applies events.
    /// </summary>
    public static Liveness Of(Session session)
    {
        var liveness = new Liveness(session.Peers.Select(peer => peer.Player.StableId).ToList(), () => session.Log);
        session.Peers[0].EventApplied += (peer, gameEvent, _) => liveness.Applied(peer.Game, gameEvent);
        return liveness;
    }

    /// <summary>The game applied the event: the turn's measures, its action count and the runaway cap.</summary>
    public void Applied(Game game, IGameEvent gameEvent)
    {
        if (game.Turns.CurrentTurn != _turn)
            StartTurn(game.Turns.CurrentTurn);

        var type = gameEvent.GetType().Name;
        _eventsThisTurn[type] = _eventsThisTurn.GetValueOrDefault(type) + 1;
        var events = _eventsThisTurn.Values.Sum();
        if (events > MaximumEventsPerTurn && _runaway is false)
        {
            _runaway = true;
            Found(game, new BotFinding("Runaway: too many events in a turn", "the game", $"runaway/{_turn}",
                $"turn {_turn} reached {events} events (at most {MaximumEventsPerTurn}), mostly {Dominant()}"));
            throw new RunawayException($"Turn {_turn} ran away: {events} events, mostly {Dominant()}.");
        }

        switch (gameEvent)
        {
            case ActionPhaseStartedEvent:
                _actionsAllowed = game.Turns.CurrentInitiativeQueue.Count;
                _actionsTaken = 0;
                break;
            case ActionEndedRequestEvent when ++_actionsTaken > _actionsAllowed:
                Found(game, new BotFinding("Liveness: an action phase took more actions than it had actors",
                    "the turn flow", $"actions/{_turn}",
                    $"action {_actionsTaken} of turn {_turn}'s action phase ended, but its initiative queue had " +
                    $"{_actionsAllowed} actors"));
                break;
        }
    }

    /// <summary>
    /// Once the session settled: every ability execution requested so far was acknowledged by every player.
    /// </summary>
    public void Verify()
    {
        var events = log();
        foreach (var gameEvent in events.Skip(_logChecked))
        {
            switch (gameEvent)
            {
                case AbilityExecutionRequestedEvent requested:
                    _unacknowledged[requested.Id] = players.ToHashSet();
                    break;
                case AbilityExecutionCompletedEvent completed:
                    _unacknowledged.GetValueOrDefault(completed.AbilityExecutionRequestedEventId)?
                        .Remove(completed.PlayerStableId);
                    break;
            }
        }

        _logChecked = events.Count;
        foreach (var (id, missing) in _unacknowledged.Where(pair => pair.Value.Count > 0).ToList())
        {
            var requested = events.OfType<AbilityExecutionRequestedEvent>().First(e => e.Id == id);
            Found(null, new BotFinding("Liveness: an ability execution wasn't acknowledged by every player",
                $"{requested.AbilityId} of {requested.SourceActorId.ToString()[..8]}", $"ack/{id}",
                $"players {string.Join(", ", missing)} never acknowledged its execution, which the server waits for"));
        }

        _unacknowledged.Clear(); // acknowledged, or reported once
    }

    /// <summary>Ends the turn being measured (e.g. when the game stops).</summary>
    public void Finish() => StartTurn(_turn + 1);

    private void StartTurn(int turn)
    {
        if (_turn >= 0 && _eventsThisTurn.Count > 0)
            _turns.Add(new TurnMeasure(_turn, _eventsThisTurn.Values.Sum(), Dominant(), _turnTime.Elapsed));

        _turn = turn;
        _eventsThisTurn.Clear();
        _turnTime.Restart();
    }

    /// <summary>The three most frequent event types of the turn, with their counts.</summary>
    private string Dominant() => string.Join(", ", _eventsThisTurn.OrderByDescending(pair => pair.Value)
        .ThenBy(pair => pair.Key).Take(3).Select(pair => $"{pair.Key} {pair.Value}"));
}

/// <summary>A game produced so many events in one turn that it was stopped (see <see cref="Liveness"/>).</summary>
public sealed class RunawayException(string message) : Exception(message);
