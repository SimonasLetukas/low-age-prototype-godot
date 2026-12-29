namespace LowAgeCore;

/// <summary>
/// Focus of an activated <see cref="Data.Toggle"/> ability: which way it switches (a toggle holds one switch at a time).
/// </summary>
public class ToggleFocus : IActiveAbilityFocus
{
    public bool Requeued { get; set; }
    public required AbilityReservationResult Reservation { get; set; }
    public IList<Payment> NonConsumableResourcesPaidSoFar { get; set; } = [];

    /// <summary>Whether it switches the toggle on (otherwise off).</summary>
    public required bool SwitchesOn { get; init; }

    public IActiveAbilityFocus Copy() => (ToggleFocus)MemberwiseClone();

    private bool Equals(ToggleFocus other) => SwitchesOn == other.SwitchesOn;

    public bool Equals(IActiveAbilityFocus? other) => Equals((object?)other);

    public override bool Equals(object? obj)
    {
        if (obj is null) return false;
        if (ReferenceEquals(this, obj)) return true;
        if (obj.GetType() != GetType()) return false;
        return Equals((ToggleFocus)obj);
    }

    public override int GetHashCode() => SwitchesOn.GetHashCode();
}
