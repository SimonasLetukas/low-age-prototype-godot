namespace LowAgeCore;

/// <summary>
/// Focus of an activated <see cref="Data.Toggle"/> ability (not implemented yet).
/// </summary>
public class ToggleFocus : IActiveAbilityFocus
{
    public bool Requeued { get; set; }
    public required AbilityReservationResult Reservation { get; set; }
    public IList<Payment> NonConsumableResourcesPaidSoFar { get; set; } = [];

    private bool Equals(ToggleFocus other) => throw new NotImplementedException();

    public bool Equals(IActiveAbilityFocus? other) => Equals((object?)other);

    public override bool Equals(object? obj)
    {
        if (obj is null) return false;
        if (ReferenceEquals(this, obj)) return true;
        if (obj.GetType() != GetType()) return false;
        return Equals((ToggleFocus)obj);
    }

    public override int GetHashCode() => throw new NotImplementedException();
}
