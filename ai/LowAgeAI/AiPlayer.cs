namespace LowAgeAI;

/// <summary>
/// A seat played by the computer: its own core game for the seat's perspective (it sees what a human in the seat
/// would), applying every event of the session in order like a client does, without views, and a controller deciding
/// for it. Whoever hosts it feeds it the session's events (<see cref="Receive"/>), sends its requests to the server
/// (<see cref="EventRequested"/>) and ticks it (<see cref="Tick(TimeSpan)"/>), e.g. every frame. In the action phase
/// its steps are spaced out (<see cref="ActionStepDelay"/>) so the human players can follow them; it plans at once.
/// </summary>
public sealed class AiPlayer : IDisposable
{
    public Player Player { get; }
    public Game Game { get; }
    public AiController Controller { get; }

    /// <summary>A game event the seat sends to the server (its commands, requests and acknowledgements).</summary>
    public event Action<IGameEvent> EventRequested = delegate { };

    /// <summary>
    /// The least time between its steps in the action phase, and before it starts acting when one of its actors comes
    /// into action (none: as fast as its requests come back).
    /// </summary>
    public TimeSpan ActionStepDelay { get; set; } = TimeSpan.Zero;

    /// <summary>
    /// The most steps one tick takes in the planning phase, while they request nothing to wait for (e.g. commands the
    /// game refuses), so its planning doesn't take a frame per step.
    /// </summary>
    public const int PlanningStepsPerTick = 50;

    private readonly NullGameHost _host = new();
    private TimeSpan _untilNextActionStep = TimeSpan.Zero;
    private Actor? _actorInAction;

    /// <param name="random">The seat's own random source (its decisions are its input, not game rules).</param>
    public AiPlayer(Data.Blueprint content, IReadOnlyList<Player> players, Player seat, Random random,
        BotWeights? weights = null, IGameOptions? options = null)
        : this(content, players, seat, game => new RandomBot(game, random, weights), options)
    {
    }

    /// <param name="decide">What decides for the seat, given its game (e.g. <see cref="RandomBot"/>).</param>
    public AiPlayer(Data.Blueprint content, IReadOnlyList<Player> players, Player seat,
        Func<Game, IAiDecisions> decide, IGameOptions? options = null)
    {
        Player = seat;
        Game = new Game(content, players, seat, options);
        Controller = new AiController(Game, decide(Game));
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
    public AiTick Tick() => Tick(TimeSpan.Zero);

    /// <summary>
    /// Applies the events received so far, then lets the controller take its next step, unless the action phase calls
    /// for waiting longer (see <see cref="ActionStepDelay"/>).
    /// </summary>
    /// <param name="elapsed">The time since the last tick.</param>
    /// <returns>What the controller did (see <see cref="AiController.Tick"/>; idle while it waits).</returns>
    public AiTick Tick(TimeSpan elapsed)
    {
        Game.Events.ExecutePending(Apply, () => true, () => true);

        if (Game.Turns.CurrentPhase.Equals(Data.TurnPhase.Action) is false)
            _untilNextActionStep = TimeSpan.Zero;
        else if (WaitsBeforeActing(elapsed))
            return AiTick.Idle;

        var tick = Controller.Tick();
        if (Game.Turns.CurrentPhase.Equals(Data.TurnPhase.Action))
        {
            if (tick is not AiTick.Idle)
                _untilNextActionStep = ActionStepDelay;
            return tick;
        }

        for (var steps = 1; steps < PlanningStepsPerTick && tick is AiTick.Continues && Controller.IsWaiting is false
                            && Game.Turns.CurrentPhase.Equals(Data.TurnPhase.Planning); steps++)
            tick = Controller.Tick();
        return tick;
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

    private bool WaitsBeforeActing(TimeSpan elapsed)
    {
        var actor = Game.Turns.ActorInAction;
        if (actor is not null && actor.Equals(_actorInAction) is false)
        {
            _actorInAction = actor;
            if (actor.Player.Equals(Player))
                _untilNextActionStep = ActionStepDelay;
            return _untilNextActionStep > TimeSpan.Zero;
        }

        _untilNextActionStep -= elapsed;
        return _untilNextActionStep > TimeSpan.Zero;
    }

    private void OnEventRequested(IGameEvent gameEvent) => EventRequested(gameEvent);
}
