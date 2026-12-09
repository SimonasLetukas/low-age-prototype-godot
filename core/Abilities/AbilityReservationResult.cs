using System.Collections.Generic;
using LowAgeCore.Players;
using LowAgeData.Domain.Common;

namespace LowAgeCore.Abilities;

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
