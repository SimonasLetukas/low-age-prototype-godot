namespace LowAgeCore;

/// <summary>
/// What an activated ability with a cost is focused on, with its reservation (action and consumable resources) and
/// the non-consumable resources paid so far. Serialized in <see cref="AbilityExecutionRequestedEvent"/>.
/// </summary>
public interface IActiveAbilityFocus : IAbilityFocus, IEquatable<IActiveAbilityFocus>
{
    bool Requeued { get; set; }
    AbilityReservationResult Reservation { get; set; }
    IList<Payment> NonConsumableResourcesPaidSoFar { get; set; }

    /// <summary>
    /// The same focus on its own: what is paid for it afterwards doesn't change the event it arrived in, which a save
    /// records as it was relayed.
    /// </summary>
    IActiveAbilityFocus Copy();
}
