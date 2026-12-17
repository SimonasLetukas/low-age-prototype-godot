namespace LowAgeData;

/// <summary>
/// Lets a unit climb straight up to or down from high ground where no ascendable connects the two, at an extra
/// movement cost per tile climbed (diagonally the cost scales with the step's length). With several, the cheapest
/// cost in each direction counts.
/// </summary>
public record ClimbingModification : Modification
{
    public ClimbingModification(
        int? upCost,
        int? downCost) : base(Change.SetMax, 0)
    {
        UpCost = upCost;
        DownCost = downCost;
    }

    /// <summary>
    /// Extra movement for climbing up to high ground; null if this modification doesn't let the unit climb up.
    /// </summary>
    public int? UpCost { get; }

    /// <summary>
    /// Extra movement for climbing down from high ground; null if this modification doesn't let the unit climb down.
    /// </summary>
    public int? DownCost { get; }

    public override void Accept(IModificationVisitor visitor) => visitor.Visit(this);
}
