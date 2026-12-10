namespace LowAgeCore;

/// <summary>
/// The focus queue lifecycle of an active ability: requesting execution at the end of its phase or of its owner's
/// action, paying for an execution (the action and consumable resources once, non-consumable resources over time),
/// requeueing focuses whose payment is not complete (or that loop) and cleaning up the rest, and cancelling.
/// <para>
/// Only the player who activated a focus requests its execution and requeues it; every other peer executes what it
/// receives. While a saved game loads, focuses are recreated by the replayed execution requests instead.
/// </para>
/// </summary>
public class ActiveAbilityLifecycle<TRequest, TFocus> where TFocus : IActiveAbilityFocus
{
    public event Action ActivationsCancelled = delegate { };
    public event Action<TFocus> FocusRemoved = delegate { };

    public IList<TFocus> FocusQueue { get; }
    public bool IsActivated => FocusQueue.Any();

    private readonly IActiveAbilityHost<TRequest, TFocus> _host;
    private readonly Ability _ability;
    private readonly Actor _owner;
    private readonly IResourceService _resources;
    private readonly Func<int> _localPlayerStableId;
    private readonly Func<bool> _loadingSavedGame;

    private bool Loops => _ability.Blueprint.Loops;
    private TurnPhase TurnPhase => _ability.Blueprint.TurnPhase;

    /// <param name="focusQueue">The ability's queue of focuses (shared with the caller).</param>
    /// <param name="localPlayerStableId">The player of this peer.</param>
    /// <param name="loadingSavedGame">Whether a saved game is being replayed.</param>
    public ActiveAbilityLifecycle(IActiveAbilityHost<TRequest, TFocus> host, Ability ability, Actor owner,
        IList<TFocus> focusQueue, IResourceService resources, Func<int> localPlayerStableId,
        Func<bool> loadingSavedGame)
    {
        _host = host;
        _ability = ability;
        _owner = owner;
        FocusQueue = focusQueue;
        _resources = resources;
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

    public void OnExecutionRequested(TFocus focus)
    {
        SpendActionAndConsumableResources(focus);

        ExecuteNonConsumablePayment(focus, null);

        var paymentCompleted = _host.ExecutePostPaymentAndDetermineIfPaymentCompleted(focus);

        if (paymentCompleted is false)
        {
            Requeue(focus);
            return;
        }

        _host.ExecuteFocus(focus);

        if (Loops)
            Requeue(focus);
    }

    /// <summary>
    /// Pays one step of the non-consumable cost (the ability's, unless given) from the owner's stockpile.
    /// </summary>
    public void ExecuteNonConsumablePayment(TFocus focus, IList<Payment>? nonConsumableCost)
    {
        nonConsumableCost ??= _ability.NonConsumableCost;
        if (nonConsumableCost.Any() is false)
            return;

        var currentPlayerStockpile = _resources.GetCurrentPlayerStockpile(_owner.Player);
        var nonConsumableStockpile = _resources.GetNonConsumableResources(currentPlayerStockpile);
        var (_, updatedPaidSoFar) = _resources.SimulatePayment(nonConsumableCost,
            nonConsumableStockpile, focus.NonConsumableResourcesPaidSoFar, 1f);

        focus.NonConsumableResourcesPaidSoFar = updatedPaidSoFar;
    }

    public void RemoveFocus(TFocus focus)
    {
        FocusQueue.Remove(focus);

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

    private void SpendActionAndConsumableResources(TFocus focus)
    {
        if (focus.Reservation.PlayerStableId == _localPlayerStableId() && _loadingSavedGame() is false)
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

        if (TurnPhase.Equals(TurnPhase.Planning) is false)
            return;

        if (_loadingSavedGame())
            return;

        HandleRequeuedAbilityFocuses();
    }
}
