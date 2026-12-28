using LowAgeCommon;
using NetTopologySuite.Geometries;

namespace MultipurposePathfinding;

public class PathfindingEntity
{
    public Guid Id { get; }
    public Vector2Int Position { get; private set; }
    public Vector2Int Size { get; private set; }
    public Team Team { get; private set; }
    internal Envelope Bounds { get; private set; }
    internal bool IsOnHighGround { get; private set; }
    /// <summary>Whether a mover of the team, with the passage, can pass through the point.</summary>
    internal Func<Point, Team, Passage, bool> CanBeMovedThroughAt { get; }
    internal Func<Point, Team, bool> CanBeMovedOnAt { get; }
    internal Func<Point, Point, Team, bool> AllowsConnectionBetweenPoints { get; }
    internal Vector2Int UpperBounds => Position + Size;

    /// <summary>
    /// Whether it occupies a mover's footprint where it stands, as a unit does: its point (at
    /// <see cref="Position"/>, on its level) and the highest point at each of its other positions, so one standing with
    /// its point on an ascendable step also occupies the low ground of its positions without high ground. Otherwise, on
    /// high ground it occupies the high points of its positions only, on the low ground the points of both levels.
    /// </summary>
    public bool OccupiesFootprint { get; init; }

    /// <summary>
    /// An entity whose pass rule doesn't look at a mover's <see cref="Passage"/>: it lets a mover with one through only
    /// as it would its team.
    /// </summary>
    public PathfindingEntity(Guid id, Vector2Int position, Vector2Int size, Team team, bool isOnHighGround,
        Func<Point, Team, bool> canBeMovedThroughAt, Func<Point, Point, Team, bool> allowsConnectionBetweenPoints,
        Func<Point, Team, bool> canBeMovedOnAt)
        : this(id, position, size, team, isOnHighGround, (point, forTeam, _) => canBeMovedThroughAt(point, forTeam),
            allowsConnectionBetweenPoints, canBeMovedOnAt)
    {
    }

    /// <param name="canBeMovedThroughAt">Whether a mover of the team, with the passage, can pass through the point. It
    /// must not block a mover for having a passage: what it lets through without one, it lets through with any.</param>
    public PathfindingEntity(Guid id, Vector2Int position, Vector2Int size, Team team, bool isOnHighGround,
        Func<Point, Team, Passage, bool> canBeMovedThroughAt, Func<Point, Point, Team, bool> allowsConnectionBetweenPoints,
        Func<Point, Team, bool> canBeMovedOnAt)
    {
        Id = id;
        Position = position;
        Size = size;
        Team = team;
        Bounds = new Envelope(position.X, position.X + size.X, position.Y, position.Y + size.Y);
        IsOnHighGround = isOnHighGround;
        CanBeMovedThroughAt = canBeMovedThroughAt;
        AllowsConnectionBetweenPoints = allowsConnectionBetweenPoints;
        CanBeMovedOnAt = canBeMovedOnAt;
    }

    public override string ToString() => $"Entity at {Position}, size {Size}, team {Team}";
}
