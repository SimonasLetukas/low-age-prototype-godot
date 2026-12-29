namespace LowAgeCore;

/// <summary>
/// Focus of an activated <see cref="Data.Build"/> ability: the entity being built and the builder's efficiency.
/// </summary>
public class BuildFocus : IActiveAbilityFocus
{
    public bool Requeued { get; set; }
    public required AbilityReservationResult Reservation { get; set; }
    public IList<Payment> NonConsumableResourcesPaidSoFar { get; set; } = [];
    public float? EfficiencyFactor { get; set; }
    public required Guid EntityToBuildId { get; init; }

    public IActiveAbilityFocus Copy() => (BuildFocus)MemberwiseClone();

    private bool Equals(BuildFocus other) => EntityToBuildId.Equals(other.EntityToBuildId);

    public bool Equals(IActiveAbilityFocus? other) => Equals((object?)other);

    public override bool Equals(object? obj)
    {
        if (obj is null) return false;
        if (ReferenceEquals(this, obj)) return true;
        if (obj.GetType() != GetType()) return false;
        return Equals((BuildFocus)obj);
    }

    public override int GetHashCode() => EntityToBuildId.GetHashCode();
}
