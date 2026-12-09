using System.Collections.Generic;

namespace LowAgeCore;

/// <summary>
/// What an ability activation reserved for its player: the ability action and the consumable resources.
/// </summary>
public record AbilityReservationResult
{
    public required int PlayerStableId { get; init; }
    public required bool ActionWasReserved { get; init; }
    public required IList<Payment> ReservedConsumableResources { get; init; }

    public bool IsReservedFor(Player player) => player.StableId == PlayerStableId;
}
