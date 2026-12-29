namespace LowAgeCore;

/// <summary>
/// The focus queue lifecycle of an active ability: requesting execution at the end of its phase or of its owner's
/// action, paying for an execution (the action and consumable resources once, non-consumable resources over time),
/// requeueing focuses whose payment is not complete (or that loop) and cleaning up the rest, and cancelling.
/// <para>
/// Only the player who activated a focus requests its execution and requeues it; every other peer executes what it
/// receives. While a saved game loads, the replayed execution requests recreate the focuses; they are requeued as in the
/// game that was saved, so that what is still being paid when the loading finishes goes on alike.
/// </para>
/// </summary>
public class ActiveAbilityLifecycle<TRequest, TFocus> where TFocus : IActiveAbilityFocus
{
    public event Action ActivationsCancelled = delegate { };
    public event Action<TFocus> FocusRemoved = delegate { };

    public IList<TFocus> FocusQueue { get; }
    public bool IsActivated => FocusQueue.Any();

    private readonly HashSet<object> _paidByEveryPeer = new(ReferenceEqualityComparer.Instance);
    private readonly IActiveAbilityHost<TRequest, TFocus> _host;
    private readonly Ability _ability;
    private readonly Func<int> _localPlayerStableId;
    private readonly Func<bool> _loadingSavedGame;

    private bool Loops => _ability.Blueprint.Loops;
    private TurnPhase TurnPhase => _ability.Blueprint.TurnPhase;

    /// <param name="focusQueue">The ability's queue of focuses (shared with the caller).</param>
    /// <param name="localPlayerStableId">The player of this peer.</param>
    /// <param name="loadingSavedGame">Whether a saved game is being replayed.</param>
    public ActiveAbilityLifecycle(IActiveAbilityHost<TRequest, TFocus> host, Ability ability,
        IList<TFocus> focusQueue, Func<int> localPlayerStableId,
        Func<bool> loadingSavedGame)
    {
        _host = host;
        _ability = ability;
        FocusQueue = focusQueue;
        _localPlayerStableId = localPlayerStableId;
        _loadingSavedGame = loadingSavedGame;
    }

    public void CancelActivations()
    {
        foreach (var focus in FocusQueue.ToList())
            _host.CancelActivation(_host.ToActivationRequest(focus, false));

        ActivationsCancelled();
    }

    /// <summary>
    /// Cancels the focuses still to execute (and a looping ability's, ending its loop); an executed one stays queued,
    /// spent, until its phase's clean-up (its owner keeps working on it, so its action isn't given back).
    /// </summary>
    public void CancelPendingActivations()
    {
        foreach (var focus in FocusQueue.Where(focus => Loops || HasExecuted(focus) is false).ToList())
            _host.CancelActivation(_host.ToActivationRequest(focus, false));

        ActivationsCancelled();
    }

    /// <summary>
    /// The other's focuses are this one's from now on, as they are: paid, executed or waiting to be queued again.
    /// </summary>
    public void TakeOver(ActiveAbilityLifecycle<TRequest, TFocus> other)
    {
        foreach (var focus in other.FocusQueue)
        {
            FocusQueue.Add(focus);
            if (other.IsPaidByEveryPeer(focus))
                _paidByEveryPeer.Add(focus);
            if (other.HasExecuted(focus))
                _executed.Add(focus);
        }

        other.FocusQueue.Clear();
        other._paidByEveryPeer.Clear();
        other._executed.Clear();
    }

    /// <summary>Whether the queued focus has executed in its phase (it stays queued until the phase's clean-up).</summary>
    public bool HasExecuted(TFocus focus) => _executed.Any(executed => ReferenceEquals(executed, focus));

    /// <summary>The queued focuses that executed (until requeued or removed).</summary>
    private readonly List<TFocus> _executed = [];

    /// <summary>
    /// The local player's focuses are sent for execution; focuses of other players are dropped (their owners send
    /// them).
    /// </summary>
    public void RequestExecution()
    {
        foreach (var focus in FocusQueue
                     .Where(focus => focus.Reservation.PlayerStableId.Equals(_localPlayerStableId()) is false)
                     .ToList())
        {
            RemoveFocus(focus);
        }

        foreach (var focus in FocusQueue)
            _host.RequestExecution(focus);
    }

    /// <param name="wasCancelledHere">Whether this peer no longer had the focus queued: if it activated it, it cancelled
    /// (and refunded) it while the execution was on its way, so it pays it again, as every other peer does.</param>
    public void OnExecutionRequested(TFocus focus, bool wasCancelledHere = false)
    {
        SpendActionAndConsumableResources(focus, wasCancelledHere);
        _paidByEveryPeer.Add(focus);

        ExecuteNonConsumablePayment(focus, null);

        var paymentCompleted = _host.ExecutePostPaymentAndDetermineIfPaymentCompleted(focus);

        if (paymentCompleted is false)
        {
            Requeue(focus);
            return;
        }

        _host.ExecuteFocus(focus);
        _executed.Add(focus);

        if (Loops)
            Requeue(focus);
    }

    /// <summary>
    /// Pays one step of the non-consumable cost (the ability's, unless given) from the owner's stockpile.
    /// </summary>
    public void ExecuteNonConsumablePayment(TFocus focus, IList<Payment>? nonConsumableCost)
        => _ability.PayNonConsumableStep(focus, nonConsumableCost);

    /// <summary>
    /// Whether every peer has paid the focus's current reservation: each peer pays it when the execution arrives, so
    /// until then only the peer of the player who activated it has (when it activated it).
    /// </summary>
    public bool IsPaidByEveryPeer(TFocus focus) => _paidByEveryPeer.Contains(focus);

    public void RemoveFocus(TFocus focus)
    {
        FocusQueue.Remove(focus);
        _paidByEveryPeer.Remove(focus);
        _executed.RemoveAll(executed => ReferenceEquals(executed, focus));

        if (FocusQueue.Any() is false)
            _host.StopWorkingOn();

        FocusRemoved(focus);
    }

    public void OnPhaseEnded(TurnPhase endedPhase)
    {
        if (endedPhase.Equals(TurnPhase.Planning))
            HandleEndOfPlanningPhase();

        if (endedPhase.Equals(TurnPhase.Action))
            HandleEndOfActionPhase();
    }

    /// <summary>
    /// The owner's action ended (abilities used as an action in the action phase are executed then).
    /// </summary>
    public void OnOwnerActionEnded()
    {
        if (TurnPhase.Equals(TurnPhase.Action) is false)
            return;

        if (_loadingSavedGame())
            CleanUpAllFocuses();

        RequestExecution();
    }

    private void SpendActionAndConsumableResources(TFocus focus, bool wasCancelledHere)
    {
        if (focus.Reservation.PlayerStableId == _localPlayerStableId() && _loadingSavedGame() is false
                                                                       && wasCancelledHere is false)
            return; // Already spent when the reservation was made (in a game that is not loading)

        _host.HandleReservation(_host.ToActivationRequest(focus, false));
    }

    private void Requeue(TFocus focus)
    {
        // Only the owner player requeues (and may still cancel); every other player receives (or not) a new
        // execution request from the owner player.
        if (focus.Reservation.PlayerStableId != _localPlayerStableId())
            return;

        focus.Requeued = true;
    }

    private void HandleRequeuedFocus(TFocus focus)
    {
        if (_host.WasAlreadyCompleted(focus))
        {
            _host.ExecuteFocus(focus);
            RemoveFocus(focus);
            _host.RefundAction();
            return;
        }

        var request = _host.ToActivationRequest(focus, true);

        var validationResult = _host.ValidateActivation(request);
        if (Loops is false && validationResult.IsValid is false)
        {
            _host.CancelActivation(request);
            return;
        }

        focus.Reservation = _host.HandleReservation(request);
        _paidByEveryPeer.Remove(focus);
        _executed.RemoveAll(executed => ReferenceEquals(executed, focus));
        focus.Requeued = false;
    }

    private void CleanUpAllFocuses()
    {
        foreach (var focus in FocusQueue.ToList())
            _host.CancelActivation(_host.ToActivationRequest(focus, false));
    }

    private void CleanUpNonRequeuedFocuses()
    {
        foreach (var nonRequeuedFocus in FocusQueue.Where(f => f.Requeued is false).ToList())
            _host.CancelActivation(_host.ToActivationRequest(nonRequeuedFocus, false));
    }

    private void HandleRequeuedAbilityFocuses()
    {
        foreach (var focus in FocusQueue.Where(f => f.Requeued).ToList())
            HandleRequeuedFocus(focus);
    }

    private void HandleEndOfPlanningPhase()
    {
        if (TurnPhase.Equals(TurnPhase.Planning) is false)
            return;

        if (_loadingSavedGame())
            CleanUpAllFocuses();

        RequestExecution();
    }

    private void HandleEndOfActionPhase()
    {
        CleanUpNonRequeuedFocuses();

        if (TurnPhase.Equals(TurnPhase.Planning))
            HandleRequeuedAbilityFocuses();
    }
}
