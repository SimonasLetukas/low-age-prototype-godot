using MultipurposePathfinding;

namespace LowAgeCore;

/// <summary>
/// Focus of a triggered <see cref="Data.Passive"/> ability: the effect to execute and its target entities and tiles.
/// </summary>
public class PassiveFocus : IAbilityFocus, IEquatable<PassiveFocus>
{
    public required IList<Guid> TargetEntities { get; init; }
    public required IList<Point> TargetTiles { get; init; }
    public required EffectId EffectToExecute { get; init; }

    public bool Equals(PassiveFocus? other)
    {
        if (other is null) return false;
        if (ReferenceEquals(this, other)) return true;
        return EffectToExecute.Equals(other.EffectToExecute);
    }

    public override bool Equals(object? obj)
    {
        if (obj is null) return false;
        if (ReferenceEquals(this, obj)) return true;
        if (obj.GetType() != GetType()) return false;
        return Equals((PassiveFocus)obj);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(TargetEntities, TargetTiles, EffectToExecute);
    }
}
