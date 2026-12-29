using MultipurposePathfinding;

namespace LowAgeCore;

/// <summary>
/// Focus of an activated <see cref="Data.Target"/> ability: the targeted entity or tile.
/// </summary>
public class TargetFocus : IActiveAbilityFocus
{
    public bool Requeued { get; set; }
    public required AbilityReservationResult Reservation { get; set; }
    public IList<Payment> NonConsumableResourcesPaidSoFar { get; set; } = [];
    public required Guid? TargetEntity { get; init; }
    public required Point? TargetTile { get; init; }

    public IActiveAbilityFocus Copy() => (TargetFocus)MemberwiseClone();

    private bool Equals(TargetFocus other) => Equals(TargetEntity, other.TargetEntity) 
                                              && Equals(TargetTile, other.TargetTile);

    public bool Equals(IActiveAbilityFocus? other) => Equals((object?)other);

    public override bool Equals(object? obj)
    {
        if (obj is null) return false;
        if (ReferenceEquals(this, obj)) return true;
        if (obj.GetType() != GetType()) return false;
        return Equals((TargetFocus)obj);
    }

    public override int GetHashCode() 
        => TargetEntity?.GetHashCode() ?? 0.GetHashCode() 
            ^ TargetTile?.GetHashCode() ?? 0.GetHashCode();
}
