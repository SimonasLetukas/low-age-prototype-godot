using LowAgeCommon;

namespace MultipurposePathfinding;

/// <summary>
/// An entity its source drags along when the source moves. For each step of the source, the follower stays while it
/// is within its leash of the source's new point; otherwise it moves onto the point the source left, or onto the
/// source's new point when even the point it left is out of the leash (e.g. a leash of 0). It follows whatever
/// connects the points (up or down high ground, past what blocks it), and the source ends a move only where the
/// follower can then stand.
/// </summary>
/// <param name="Id">The follower, if it is a <see cref="PathfindingEntity"/>: it doesn't keep itself from standing.
/// </param>
/// <param name="SourceId">The entity it follows: it doesn't keep the follower from standing (they may share a point).
/// </param>
/// <param name="Point">The point the follower stands on.</param>
/// <param name="Size">What is the MxM size of the follower.</param>
/// <param name="Leash">How far its footprint may be from the source's, counting a diagonal step as one (1: on the 8
/// positions around a 1x1 source or its own, 0: only on its own).</param>
public sealed record Follower(Guid Id, Guid SourceId, Point Point, PathfindingSize Size, int Leash)
{
    /// <summary>
    /// Where the follower is after its source stepped from one point to the next, by the follow (see
    /// <see cref="Follower"/>): one of the three points given.
    /// </summary>
    internal Point Follow(Point followerPoint, Point sourceFrom, Point sourceTo, PathfindingSize sourceSize)
    {
        if (IsWithinLeash(followerPoint.Position, sourceTo.Position, sourceSize))
            return followerPoint;

        return IsWithinLeash(sourceFrom.Position, sourceTo.Position, sourceSize)
            ? sourceFrom
            : sourceTo;
    }

    private bool IsWithinLeash(Vector2Int followerPosition, Vector2Int sourcePosition, PathfindingSize sourceSize)
    {
        var gapX = Gap(followerPosition.X, Size.Value, sourcePosition.X, sourceSize.Value);
        var gapY = Gap(followerPosition.Y, Size.Value, sourcePosition.Y, sourceSize.Value);
        return Math.Max(gapX, gapY) <= Leash;
    }

    private static int Gap(int start, int length, int otherStart, int otherLength)
        => Math.Max(0, Math.Max(start - (otherStart + otherLength - 1), otherStart - (start + length - 1)));
}
