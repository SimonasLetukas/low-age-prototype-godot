using LowAgeCommon;

namespace MultipurposePathfinding;

/// <summary>
/// An entity its source drags along when the source moves. For each step of the source, the follower stays while it
/// is within its leash of the source's new footprint; otherwise it takes one step towards the point the source left:
/// onto the neighbouring position within its leash closest to that point (preferring one off the source, then the
/// smallest step). So a 1×1 follower on a leash of 1 moves onto the point the source left, on a leash of 2 it trails two
/// points behind, and on a leash of 0 it moves onto the source. It follows whatever connects the points (up or down
/// high ground, past what blocks it): only where it ends matters, and the source ends a move only where the follower
/// can end (see <paramref name="OccupiesSpace"/>). So a follower that occupies space on a leash of 0 never lets its
/// source end a move: the two stand as one <see cref="Body"/> instead. A body drags the follower of one of its members,
/// which follows that member and ends off every member.
/// </summary>
/// <param name="Id">The follower, if it is a <see cref="PathfindingEntity"/>: it doesn't keep itself from standing.
/// </param>
/// <param name="SourceId">The entity it follows: where it stood doesn't keep the follower from standing (the follower
/// moves onto the points it left).</param>
/// <param name="Point">The point the follower stands on (the corner of its footprint, like an entity's position).
/// </param>
/// <param name="Size">What is the MxM size of the follower.</param>
/// <param name="Team">Which team the follower is in: where it can stand if it occupies space, and whether its source
/// passes it (an ally's follower it does, another team's it doesn't).</param>
/// <param name="Leash">How far its footprint may be from the source's, counting a diagonal step as one (1: on the 8
/// positions around a 1x1 source or its own, 0: only on its own).</param>
/// <param name="OccupiesSpace">Whether it occupies the points it stands on like a unit: then it ends only where a unit
/// of its team and size could stand (<see cref="IPathfinding.CanStandOn(Point, LowHighGroundConnector, Team,
/// PathfindingSize, Guid?)"/>, it and its source aside), and its source never ends a move on it, neither where it ends
/// nor where it stood before the move. Otherwise it ends anywhere but on impassable terrain or where nobody passes (a
/// structure's footprint): others standing there (e.g. its source) don't keep it off.</param>
public sealed record Follower(Guid Id, Guid SourceId, Point Point, PathfindingSize Size, Team Team, int Leash,
    bool OccupiesSpace)
{
    private static readonly Vector2Int[] Steps = IterateVector2Int
        .Positions(new Vector2Int(-1, -1), new Vector2Int(2, 2))
        .Where(step => step.Equals(Vector2Int.Zero) is false)
        .OrderBy(step => Math.Abs(step.X) + Math.Abs(step.Y))
        .ToArray();

    /// <summary>
    /// Where the follower goes when its source steps from one point to the next (see <see cref="Follower"/>): its
    /// position, and the level it takes there (the level of the source's point at that position, otherwise its own),
    /// if the level exists there. Positions <paramref name="isOnMap"/> rejects are never taken. When no step brings it
    /// within its leash (it started too far), it moves by the source's step.
    /// </summary>
    internal (Vector2Int Position, bool IsHighGround) Follow(Point followerPoint, Point sourceFrom, Point sourceTo,
        PathfindingSize sourceSize, Func<Vector2Int, bool> isOnMap)
    {
        var position = followerPoint.Position;
        if (Distance(position, sourceTo.Position, sourceSize) <= Leash)
            return (position, followerPoint.IsHighGround);

        var next = Steps
            .Select(step => position + step)
            .Where(candidate => isOnMap(candidate)
                                && Distance(candidate, sourceTo.Position, sourceSize) <= Leash)
            .OrderBy(candidate => Overlaps(candidate, sourceTo.Position, sourceSize))
            .ThenBy(candidate => Distance(candidate, sourceFrom.Position, sourceSize))
            .Select(candidate => (Vector2Int?)candidate)
            .FirstOrDefault() ?? position + (sourceTo.Position - sourceFrom.Position);

        var isHighGround = next.Equals(sourceFrom.Position) ? sourceFrom.IsHighGround
            : next.Equals(sourceTo.Position) ? sourceTo.IsHighGround
            : followerPoint.IsHighGround;
        return (next, isHighGround);
    }

    /// <summary>
    /// Whether a move may end with the source and its follower on these points, as far as the follower is concerned:
    /// an occupying follower keeps the source off where it ends and where it stood before the move.
    /// </summary>
    internal bool MayEndAt(Point followerPoint, Point sourcePoint, PathfindingSize sourceSize)
        => MayEndAt(followerPoint, [(sourcePoint, sourceSize)]);

    /// <summary>
    /// <see cref="MayEndAt(Point, Point, PathfindingSize)"/> for a source standing in a body: none of its members (their
    /// points and sizes) may end on an occupying follower or where it stood before the move.
    /// </summary>
    internal bool MayEndAt(Point followerPoint, IEnumerable<(Point Point, PathfindingSize Size)> members)
        => OccupiesSpace is false
           || members.All(member => Overlaps(followerPoint.Position, member.Point.Position, member.Size) is false
                                    && Overlaps(Point.Position, member.Point.Position, member.Size) is false);

    /// <summary>
    /// Whether the source, of the given team, may step onto the point while the follower stands on the other: it
    /// passes an allied follower, not another team's.
    /// </summary>
    internal bool LetsPass(Point followerPoint, Point sourcePoint, PathfindingSize sourceSize, Team sourceTeam)
        => Team.IsAllyTo(sourceTeam) || Overlaps(followerPoint.Position, sourcePoint.Position, sourceSize) is false;

    private bool Overlaps(Vector2Int followerPosition, Vector2Int sourcePosition, PathfindingSize sourceSize)
        => Distance(followerPosition, sourcePosition, sourceSize) == 0;

    private int Distance(Vector2Int followerPosition, Vector2Int sourcePosition, PathfindingSize sourceSize)
        => FootprintDistance(followerPosition, Size, sourcePosition, sourceSize);

    /// <summary>
    /// How far apart two footprints are (their corners and sizes), counting a diagonal step as one: 0 when they
    /// overlap, 1 when they touch.
    /// </summary>
    internal static int FootprintDistance(Vector2Int position, PathfindingSize size, Vector2Int otherPosition,
        PathfindingSize otherSize)
    {
        var gapX = Gap(position.X, size.Value, otherPosition.X, otherSize.Value);
        var gapY = Gap(position.Y, size.Value, otherPosition.Y, otherSize.Value);
        return Math.Max(gapX, gapY);
    }

    private static int Gap(int start, int length, int otherStart, int otherLength)
        => Math.Max(0, Math.Max(start - (otherStart + otherLength - 1), otherStart - (start + length - 1)));
}
