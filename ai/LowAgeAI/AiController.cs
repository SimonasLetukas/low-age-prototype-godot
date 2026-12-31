namespace LowAgeAI;

/// <summary>
/// <para>
/// Plays a player's seat in its own game, asynchronously: each <see cref="Tick"/> takes the next step of its current
/// decision (<see cref="IAiDecisions"/>, e.g. <see cref="RandomBot"/>), but only once its game applied every event it
/// requested so far. Requests travel to the server and come back as events: in the engine that takes frames, in the
/// headless runner a session run; the controller never waits for them itself.
/// </para>
/// <para>
/// It reacts to its game's turn flow, as its player sees it: it plans once in each planning phase and acts once in
/// each action of its player's actors. A decision ends with the phase or action it was made for: once that is over
/// (e.g. its actor was destroyed during its action, which ends the action), or once its player ended it, the rest of it
/// is dropped. It does nothing while its game loads a save or once the game is over.
/// </para>
/// </summary>
public sealed class AiController : IDisposable
{
    public Game Game { get; }
    public IAiDecisions Bot { get; }

    /// <summary>Whether it waits for its game to apply events it requested.</summary>
    public bool IsWaiting => _awaiting.Count > 0;

    /// <summary>Whether it is in the middle of a decision (planning a phase or acting).</summary>
    public bool IsDeciding => _decision is not null;

    private readonly HashSet<Guid> _awaiting = [];
    private IEnumerator<AiStep>? _decision;

    /// <summary>Whether the phase or action the current decision was made for is still going on.</summary>
    private Func<bool> _decisionIsCurrent = () => false;

    /// <summary>The last turn it planned (turn 0 only initializes: nobody plans it).</summary>
    private int _plannedTurn;

    /// <summary>
    /// Actions started and ended in its game so far (each action ends before the next starts, so the n-th action is
    /// over once n actions ended), and the last action it acted in.
    /// </summary>
    private int _actionsStarted;
    private int _actionsEnded;
    private int _actedIn;

    private LocalPlayer Player => Game.LocalPlayer
                                  ?? throw new InvalidOperationException("An AI needs a game with a perspective.");

    public AiController(Game game, IAiDecisions bot)
    {
        Game = game;
        Bot = bot;
        Game.EventRequested += OnEventRequested;
        Game.Events.Executed += OnEventExecuted;
        Game.Turns.WhenInitiativeActionStarted += OnWhenActionStarted;
        Game.Turns.WhenInitiativeActionEnded += OnWhenActionEnded;
    }

    /// <summary>
    /// Takes the next step of the current decision, or starts the next decision when the turn flow calls for one;
    /// nothing while its game hasn't applied everything it requested yet.
    /// </summary>
    public AiTick Tick()
    {
        if (IsWaiting || Game.LoadingSavedGame)
            return AiTick.Idle;

        if (_decision is not null && _decisionIsCurrent() is false)
            return EndDecision();

        _decision ??= NextDecision();
        if (_decision is null)
            return AiTick.Idle;

        return _decision.MoveNext() ? AiTick.Continues : EndDecision();
    }

    public void Dispose()
    {
        Game.EventRequested -= OnEventRequested;
        Game.Events.Executed -= OnEventExecuted;
        Game.Turns.WhenInitiativeActionStarted -= OnWhenActionStarted;
        Game.Turns.WhenInitiativeActionEnded -= OnWhenActionEnded;
        _decision?.Dispose();
    }

    private AiTick EndDecision()
    {
        _decision?.Dispose();
        _decision = null;
        return AiTick.Finished;
    }

    /// <summary>What the turn flow calls for now, if it is the player's to decide and not decided yet.</summary>
    private IEnumerator<AiStep>? NextDecision()
    {
        if (Game.Defeat.IsGameOver || Game.Map is null)
            return null;

        var turns = Game.Turns;
        if (turns.CurrentPhase.Equals(Data.TurnPhase.Planning))
        {
            if (turns.CurrentTurn < 1 || turns.CurrentTurn == _plannedTurn)
                return null;

            var turn = _plannedTurn = turns.CurrentTurn;
            _decisionIsCurrent = () => turns.CurrentPhase.Equals(Data.TurnPhase.Planning) && turns.CurrentTurn == turn
                                       && turns.IsEndRequested is false;
            return Bot.PlanPlanningPhase().GetEnumerator();
        }

        if (turns.ActorInAction is not { } actor || Player.Owns(actor) is false || _actedIn == _actionsStarted)
            return null;

        var action = _actedIn = _actionsStarted;
        if (Game.Entities.GetById(actor.InstanceId) is not Actor own)
        {
            Player.EndTurn();
            return null;
        }

        _decisionIsCurrent = () => _actionsEnded < action;
        return Bot.Act(own).GetEnumerator();
    }

    private void OnEventRequested(IGameEvent gameEvent) => _awaiting.Add(gameEvent.Id);

    private void OnEventExecuted(IGameEvent gameEvent) => _awaiting.Remove(gameEvent.Id);

    private void OnWhenActionStarted(Actor actor) => _actionsStarted++;

    private void OnWhenActionEnded(Actor actor) => _actionsEnded++;
}
