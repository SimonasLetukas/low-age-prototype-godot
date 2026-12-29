namespace LowAgeCore;

/// <summary>
/// Focus of an activated <see cref="Data.Instant"/> ability (it has no target: all instant focuses are equal).
/// </summary>
public class InstantFocus : IActiveAbilityFocus
{
    public bool Requeued { get; set; }
    public required AbilityReservationResult Reservation { get; set; }
    public IList<Payment> NonConsumableResourcesPaidSoFar { get; set; } = [];

    public IActiveAbilityFocus Copy() => (InstantFocus)MemberwiseClone();

    private bool Equals(InstantFocus other) => true;

    public bool Equals(IActiveAbilityFocus? other) => Equals((object?)other);

    public override bool Equals(object? obj)
    {
        if (obj is null) return false;
        if (ReferenceEquals(this, obj)) return true;
        if (obj.GetType() != GetType()) return false;
        return Equals((InstantFocus)obj);
    }

    public override int GetHashCode() => 0.GetHashCode();
}
