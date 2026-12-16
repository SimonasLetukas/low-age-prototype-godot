namespace LowAgeCore;

/// <summary>
/// <para>
/// The game events of one game in the order every peer applies them: the events of a loaded save first, then the
/// events received live. It records every event (what a save holds), drops duplicates, and executes the pending ones
/// in order, each completely, so the outcome doesn't depend on how many arrive at once.
/// </para>
/// <para>
/// While a save loads, the game is "loading a saved game" (rules guarded by it behave differently, and the game sends
/// no requests); loading finishes with the last saved event, and live events only run after that. After
/// <see cref="MapCreatedEvent"/>, execution waits until the host says it is ready (e.g. its views of the map finished
/// initializing).
/// </para>
/// </summary>
public sealed class GameEventQueue
{
    /// <summary>The saved events finished executing.</summary>
    public event Action SaveLoadingFinished = delegate { };

    /// <summary>An event was just executed (applied by the game).</summary>
    public event Action<IGameEvent> Executed = delegate { };

    /// <summary>Every event of the game so far, in order (what a save records).</summary>
    public IReadOnlyList<IGameEvent> Events => _events;

    public int PendingCount => _pending.Count;

    public bool LoadingSavedGame { get; private set; }

    private List<IGameEvent> _events = [];
    private readonly List<IGameEvent> _pending = [];
    private int _savedEventsRemaining;

    /// <summary>Loads a save: its events become the game's events and run first, while the game is loading.</summary>
    public void Load(IEnumerable<IGameEvent> savedEvents)
    {
        var saved = savedEvents.ToList();
        _events = saved.ToList();
        _pending.InsertRange(0, saved);
        _savedEventsRemaining = saved.Count;
        LoadingSavedGame = true;
    }

    /// <summary>
    /// A save's events will arrive as live events (<see cref="Receive"/>), e.g. when a save is replayed through the
    /// live receive path: the game is loading, as with <see cref="Load"/>, until that many events were executed. So
    /// the local player doesn't act on its own (its commands are among the events).
    /// </summary>
    public void ExpectSavedEvents(int count)
    {
        _savedEventsRemaining = count;
        LoadingSavedGame = true;
    }

    /// <summary>Records an event (unless it was already received) without queueing it.</summary>
    /// <returns>False for a duplicate.</returns>
    public bool Record(IGameEvent gameEvent)
    {
        if (_events.Any(x => x.Id.Equals(gameEvent.Id)))
            return false;

        _events.Add(gameEvent);
        return true;
    }

    /// <summary>A live event: recorded and queued for execution (unless it was already received).</summary>
    /// <returns>False for a duplicate.</returns>
    public bool Receive(IGameEvent gameEvent)
    {
        if (Record(gameEvent) is false)
            return false;

        _pending.Add(gameEvent);
        return true;
    }

    /// <summary>
    /// Executes pending events in order while <paramref name="mayContinue"/> allows it (e.g. a time budget per frame).
    /// Waits while the host isn't ready once the map was created, and stops right after the last saved event.
    /// </summary>
    /// <param name="execute">Applies one event.</param>
    /// <param name="isReady">Whether the host is ready for the events after <see cref="MapCreatedEvent"/>.</param>
    /// <param name="mayContinue">Whether another event may run now.</param>
    public void ExecutePending(Action<IGameEvent> execute, Func<bool> isReady, Func<bool> mayContinue)
    {
        if (LoadingSavedGame && _savedEventsRemaining == 0)
        {
            LoadingSavedGame = false; // A save without events
            SaveLoadingFinished();
        }

        if (_pending.Count == 0)
            return;

        if (isReady() is false && _pending.Any(e => e is MapCreatedEvent) is false)
            return;

        while (mayContinue() && _pending.Count != 0)
        {
            var gameEvent = _pending[0];
            _pending.RemoveAt(0);
            execute(gameEvent);
            Executed(gameEvent);

            if (LoadingSavedGame && --_savedEventsRemaining == 0)
            {
                LoadingSavedGame = false;
                SaveLoadingFinished();
                break; // Live events (if any) only after loading has fully finished
            }
        }
    }
}
