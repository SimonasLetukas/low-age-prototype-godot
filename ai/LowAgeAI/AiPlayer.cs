namespace LowAgeAI;

/// <summary>
/// A seat played by the computer: its own core game for the seat's perspective (it sees what a human in the seat
/// would), applying every event of the session in order like a client does, without views, and a controller deciding
/// for it. Whoever hosts it feeds it the session's events (<see cref="Receive"/>), sends its requests to the server
/// (<see cref="EventRequested"/>) and ticks it (<see cref="Tick"/>), e.g. every frame.
/// </summary>
public sealed class AiPlayer : IDisposable
{
    public Player Player { get; }
    public Game Game { get; }
    public AiController Controller { get; }

    /// <summary>A game event the seat sends to the server (its commands, requests and acknowledgements).</summary>
    public event Action<IGameEvent> EventRequested = delegate { };

    private readonly NullGameHost _host = new();

    /// <param name="random">The seat's own random source (its decisions are its input, not game rules).</param>
    public AiPlayer(Data.Blueprint content, IReadOnlyList<Player> players, Player seat, Random random,
        BotWeights? weights = null, IGameOptions? options = null)
    {
        Player = seat;
        Game = new Game(content, players, seat, options);
        Controller = new AiController(Game, new RandomBot(Game, random, weights));
        Game.EventRequested += OnEventRequested;
    }

    /// <summary>An event of the session (in the session's order), applied on the next <see cref="Tick"/>.</summary>
    public void Receive(IGameEvent gameEvent) => Game.Events.Receive(gameEvent);

    /// <summary>
    /// A saved game's events, to continue it: applied on the next <see cref="Tick"/> (while they load, the controller
    /// does nothing), before the events received after them.
    /// </summary>
    public void Load(IEnumerable<IGameEvent> savedEvents) => Game.Events.Load(savedEvents);

    /// <summary>Applies the events received so far, then lets the controller take its next step.</summary>
    /// <returns>What the controller did (see <see cref="AiController.Tick"/>).</returns>
    public AiTick Tick()
    {
        Game.Events.ExecutePending(Apply, () => true, () => true);
        return Controller.Tick();
    }

    public void Dispose()
    {
        Game.EventRequested -= OnEventRequested;
        Controller.Dispose();
    }

    private void Apply(IGameEvent gameEvent)
    {
        Game.Apply(gameEvent, _host);
        if (gameEvent is MapCreatedEvent)
            Game.ConfirmMapReady(); // no views to wait for
    }

    private void OnEventRequested(IGameEvent gameEvent) => EventRequested(gameEvent);
}
