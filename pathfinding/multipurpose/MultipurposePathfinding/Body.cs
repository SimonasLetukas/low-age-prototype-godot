using LowAgeCommon;

namespace MultipurposePathfinding;

/// <summary>
/// One of the other members of a <see cref="Body"/>, seen from the member the body is given with.
/// </summary>
/// <param name="Id">The member: it doesn't keep the body from standing or passing.</param>
/// <param name="Offset">Where the corner of its footprint is from the corner of the member the body is given with.
/// </param>
/// <param name="Size">What is the MxM size of the member.</param>
/// <param name="Team">Which team the member is in: where it passes and where it stands.</param>
/// <param name="Connector">How the member climbs: the steps it can take.</param>
/// <param name="Passage">What the member passes beyond what lets its team through (see <see cref="Passage"/>).
/// </param>
public sealed record BodyMember(Guid Id, Vector2Int Offset, PathfindingSize Size, Team Team,
    LowHighGroundConnector Connector, Passage Passage);

/// <summary>
/// <para>
/// Entities standing as one, each on the others' tiles (e.g. a follower on a leash of 0 that occupies space and its
/// source: a <see cref="Follower"/> can never end there). A query for one of them (its point, team, size, connector and
/// passage, as without a body) is given the others (<see cref="Others"/>), and gives and takes that one's points; the
/// others stand at their offsets from it (<see cref="IPathfinding.GetBodyMemberPoints"/>).
/// </para>
/// <para>
/// The body's footprint is the smallest square covering every member's. It moves as one: each step is a step of that
/// footprint on the queried member's team's graph at the body's size, at the costs of an entity of that size, which every
/// member can take where it stands in the body (its own connection, passable for its team, size, connector and passage),
/// the members themselves aside; it ends where every member can stand, the members aside; pushed, whichever member is
/// pushed, the body goes. What it drags (a <see cref="Follower"/> of one of its members) follows that member, may be
/// passed only where every member may pass it, and ends off every member.
/// </para>
/// </summary>
/// <param name="memberId">The member the body is given with: it doesn't keep the body from standing or passing.
/// </param>
/// <param name="others">The body's other members (none: no body).</param>
public sealed class Body(Guid memberId, IReadOnlyList<BodyMember> others) : IEquatable<Body>
{
    /// <summary>The member the body is given with (whose query it is given to).</summary>
    public Guid MemberId { get; } = memberId;

    public IReadOnlyList<BodyMember> Others { get; } = others;

    /// <summary>Whether the members (the given one and the others) are the same.</summary>
    public bool Equals(Body? other) => other is not null && MemberId.Equals(other.MemberId)
                                                         && Others.SequenceEqual(other.Others);

    public override bool Equals(object? obj) => obj is Body other && Equals(other);

    public override int GetHashCode() => Others.Aggregate(MemberId.GetHashCode(),
        (hash, member) => HashCode.Combine(hash, member));

    public override string ToString() => $"Body with {Others.Count} other member(s)";
}

/// <summary>
/// A searched or pushed entity seen as the members standing in its footprint: the queried entity alone, or the body it
/// is in (see <see cref="Body"/>), each member at its offset from the footprint's corner. The queried entity comes first.
/// </summary>
internal sealed class Shape
{
    /// <param name="Id">The member, if known (the queried entity's isn't, without a body).</param>
    /// <param name="Offset">Where its corner is from the footprint's corner.</param>
    public sealed record Part(Guid? Id, Vector2Int Offset, PathfindingSize Size, Team Team,
        LowHighGroundConnector Connector, Passage Passage);

    public IReadOnlyList<Part> Parts { get; }

    /// <summary>The MxM size of the footprint (the queried entity's, without a body).</summary>
    public PathfindingSize Size { get; }

    /// <summary>Whether it is a body of several members.</summary>
    public bool IsBody => Parts.Count > 1;

    /// <summary>The queried entity.</summary>
    public Part Own => Parts[0];

    /// <summary>The members' ids, which don't keep the body from standing or passing.</summary>
    public IReadOnlySet<Guid> Ids { get; }

    private Shape(IReadOnlyList<Part> parts, PathfindingSize size)
    {
        Parts = parts;
        Size = size;
        Ids = parts.Select(part => part.Id).OfType<Guid>().ToHashSet();
    }

    public static Shape Of(PathfindingSize size, Team team, LowHighGroundConnector connector,
        Passage passage, Body? body)
    {
        var others = body?.Others ?? [];
        var corner = new Vector2Int(Math.Min(0, others.Select(member => member.Offset.X).DefaultIfEmpty().Min()),
            Math.Min(0, others.Select(member => member.Offset.Y).DefaultIfEmpty().Min()));
        var parts = new List<Part> { new(body?.MemberId, -corner, size, team, connector, passage) };
        parts.AddRange(others.Select(member => new Part(member.Id, member.Offset - corner, member.Size, member.Team,
            member.Connector, member.Passage)));
        var extent = parts.Max(part => Math.Max(part.Offset.X, part.Offset.Y) + part.Size.Value);
        return new Shape(parts, extent);
    }

    /// <summary>The part the follower follows: the member it names as its source, otherwise the queried entity.</summary>
    public Part SourceOf(Follower follower)
        => Parts.Skip(1).FirstOrDefault(part => part.Id == follower.SourceId) ?? Own;
}
