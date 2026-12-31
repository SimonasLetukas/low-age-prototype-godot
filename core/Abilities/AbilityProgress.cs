namespace LowAgeCore;

/// <summary>How far an activated ability got with its non-consumable cost (<see cref="Ability.Progress"/>).</summary>
/// <param name="TurnsLeft">
/// The turns it still needs with its player's current income (<see cref="int.MaxValue"/> when it would never finish).
/// </param>
/// <param name="Cost">Its whole non-consumable cost (empty when it executes without any).</param>
/// <param name="PaidSoFar">What was paid of that.</param>
public sealed record AbilityProgress(int TurnsLeft, IList<Payment> Cost, IList<Payment> PaidSoFar);
