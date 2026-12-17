namespace MultipurposePathfinding;

/// <summary>
/// Describes cost of non-ascendable connections between low- and high-ground (i.e. moving directly up or down
/// from low- or high-ground). Default cost is infinite, but lower costs may be allowed for use cases like flying.
/// </summary>
/// <param name="upCost"></param>
/// <param name="downCost"></param>
public readonly struct LowHighGroundConnector(int upCost, int downCost) : IEquatable<LowHighGroundConnector>
{
    public static LowHighGroundConnector Default => new(int.MaxValue, int.MaxValue);
    
    public int UpCost { get; } = upCost;
    public int DownCost { get; } = downCost;

    public bool AllCostsLowerThanInfinite() => UpCost < int.MaxValue && DownCost < int.MaxValue;

    public override string ToString()
    {
        var upCost = UpCost == int.MaxValue ? "Inf" : UpCost.ToString();
        var downCost = DownCost == int.MaxValue ? "Inf" : DownCost.ToString();
        return $"{upCost}, {downCost}";
    }
    
    public bool Equals(LowHighGroundConnector other) => UpCost == other.UpCost && DownCost == other.DownCost;

    public override bool Equals(object? obj) => obj is LowHighGroundConnector other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(UpCost, DownCost);
    
    public static bool operator ==(LowHighGroundConnector left, LowHighGroundConnector right) 
        => left.Equals(right);

    public static bool operator !=(LowHighGroundConnector left, LowHighGroundConnector right) 
        => !left.Equals(right);
}