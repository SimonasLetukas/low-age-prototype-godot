namespace LowAgeCore;

/// <summary>
/// The type-specific steps of an active ability that <see cref="ActiveAbilityLifecycle{TRequest,TFocus}"/> runs:
/// validating, reserving, cancelling, executing and converting focuses back to requests.
/// </summary>
public interface IActiveAbilityHost<TRequest, in TFocus> where TFocus : IActiveAbilityFocus
{
    ValidationResult ValidateActivation(TRequest request);

    /// <summary>Reserves the action (marking the owner as working on the ability) and the consumable resources.</summary>
    AbilityReservationResult HandleReservation(TRequest request);

    void CancelActivation(TRequest request);

    TRequest ToActivationRequest(TFocus focus, bool forRequeue);

    /// <summary>Asks every peer to execute the focus (as a game event).</summary>
    void RequestExecution(TFocus focus);

    bool ExecutePostPaymentAndDetermineIfPaymentCompleted(TFocus focus);

    void ExecuteFocus(TFocus focus);

    /// <summary>Relevant for abilities that allow helpers.</summary>
    bool WasAlreadyCompleted(TFocus focus);

    /// <summary>The owner is no longer working on the ability (its last focus was removed).</summary>
    void StopWorkingOn();

    /// <summary>Gives the owner its ability action back.</summary>
    void RefundAction();
}
