using LowAgeCommon;

namespace MultipurposePathfinding;

/// <summary>
/// Where a push takes an entity (see <see cref="IPathfinding.GetPushPath"/>).
/// </summary>
/// <param name="Points">The point it stood on, then one for each step it was pushed.</param>
/// <param name="Stopped">Whether something stopped it before all its steps were taken.</param>
/// <param name="FollowerPoints">Where its follower, if it was given one, is at each of the points (the first: where it
/// stood, by the follow after that); empty without a follower.</param>
public sealed record PushPath(IReadOnlyList<Point> Points, bool Stopped, IReadOnlyList<Point> FollowerPoints)
{
    /// <summary>Where the push leaves it.</summary>
    public Point End => Points[^1];

    /// <summary>Whether it moved at all.</summary>
    public bool Moved => Points.Count > 1;
}

/// <summary>
/// The source the pushed entity is tethered to: the push takes it only where it stays within its leash of the source.
/// </summary>
/// <param name="SourceId">The source: it doesn't keep the pushed entity from standing next to it.</param>
/// <param name="SourcePoint">The point the source stands on.</param>
/// <param name="SourceSize">What is the MxM size of the source.</param>
/// <param name="Length">How far the pushed entity's footprint may be from the source's, counting a diagonal step as
/// one (see <see cref="Follower.Leash"/>).</param>
public sealed record Leash(Guid SourceId, Point SourcePoint, PathfindingSize SourceSize, int Length);

/// <summary>
/// An entity standing elsewhere than the pathfinding has it (e.g. one an earlier push of a preview moved): where it
/// stood doesn't keep anything off, and if it occupies space nothing stands where it stands now.
/// </summary>
/// <param name="Id">The entity.</param>
/// <param name="Position">The corner of its footprint where it stands now.</param>
/// <param name="Size">What is the MxM size of the entity.</param>
/// <param name="IsOnHighGround">Whether it stands on high ground there.</param>
/// <param name="OccupiesSpace">Whether it occupies the points it stands on like a unit (one that doesn't keeps nothing
/// off).</param>
public sealed record MovedEntity(Guid Id, Vector2Int Position, PathfindingSize Size, bool IsOnHighGround,
    bool OccupiesSpace)
{
    internal bool Covers(Point point)
        => OccupiesSpace && point.IsHighGround == IsOnHighGround
                         && point.Position.IsInBoundsOf(Position, Position + Vector2Int.One * Size.Value);
}
