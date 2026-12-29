namespace LowAgeCore;

/// <summary>
/// Focus of an activated <see cref="Data.Research"/> ability: the research being done.
/// </summary>
public class ResearchFocus : IActiveAbilityFocus
{
    public bool Requeued { get; set; }
    public required AbilityReservationResult Reservation { get; set; }
    public IList<Payment> NonConsumableResourcesPaidSoFar { get; set; } = [];
    public required ResearchId ResearchId { get; init; }

    public IActiveAbilityFocus Copy() => (ResearchFocus)MemberwiseClone();

    private bool Equals(ResearchFocus other) => Equals(ResearchId, other.ResearchId);

    public bool Equals(IActiveAbilityFocus? other) => Equals((object?)other);

    public override bool Equals(object? obj)
    {
        if (obj is null) return false;
        if (ReferenceEquals(this, obj)) return true;
        if (obj.GetType() != GetType()) return false;
        return Equals((ResearchFocus)obj);
    }

    public override int GetHashCode() => ResearchId.GetHashCode();
}
