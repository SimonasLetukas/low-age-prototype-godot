using MultipurposePathfinding;

namespace LowAgeCore;

/// <summary>
/// The entities standing as one with an entity: it and those the tethers holding in a body tie it to, through one
/// another (<see cref="Tether.HoldsInBody"/>), as many as the data lets join; and the follower the body drags (the owner
/// of a tether following one of its members, the first by instance id, see <see cref="Tether.AsFollower"/>). A body
/// moves, is pushed and stands as one (<see cref="MultipurposePathfinding.Body"/>); an entity alone is a body of one.
/// </summary>
public sealed class EntityBody
{
    /// <summary>The members, by instance id.</summary>
    public IReadOnlyList<Entity> Members { get; }

    /// <summary>The tether whose owner the body drags, if any.</summary>
    public Tether? Dragged { get; }

    /// <summary>Whether it holds several entities.</summary>
    public bool IsBody => Members.Count > 1;

    private EntityBody(IReadOnlyList<Entity> members, Tether? dragged)
    {
        Members = members;
        Dragged = dragged;
    }

    /// <summary>The body the entity stands in, among the entities given (those in the game).</summary>
    public static EntityBody Of(Entity entity, IEnumerable<Entity> entities)
    {
        var tethers = entities
            .Where(each => each.Lifecycle.IsBeingDestroyed is false)
            .SelectMany(each => each.Behaviours.OfType<Tether>())
            .Where(tether => tether.Follows)
            .ToList();
        var members = new HashSet<Entity> { entity };
        var frontier = new Queue<Entity>([entity]);
        while (frontier.TryDequeue(out var member))
        {
            foreach (var tether in tethers.Where(tether => tether.HoldsInBody))
            {
                var other = tether.Owner.Equals(member) ? tether.Source
                    : member.Equals(tether.Source) ? tether.Owner
                    : null;
                if (other is not null && members.Add(other))
                    frontier.Enqueue(other);
            }
        }

        var dragged = tethers
            .Where(tether => tether.HoldsInBody is false && members.Contains(tether.Source!)
                                                         && members.Contains(tether.Owner) is false)
            .OrderBy(tether => tether.Owner.InstanceId)
            .FirstOrDefault();
        return new EntityBody(members.OrderBy(member => member.InstanceId).ToList(), dragged);
    }

    /// <summary>The members other than the given one.</summary>
    public IEnumerable<Entity> OthersThan(Entity member) => Members.Where(each => each.Equals(member) is false);

    /// <summary>
    /// The body as the pathfinding takes it for a query of the given member (its other members, each where it stands from
    /// it); none when the body holds that member alone.
    /// </summary>
    public Body? For(Entity member) => IsBody
        ? new Body(member.InstanceId, OthersThan(member).Select(other => MemberOf(other, member)).ToList())
        : null;

    /// <summary>The member as the pathfinding takes it, for a query of the given member.</summary>
    public static BodyMember MemberOf(Entity other, Entity seenFrom) => new(other.InstanceId,
        other.PrimaryPosition - seenFrom.PrimaryPosition, other.Size.X, other.Player.Team, ConnectorOf(other),
        other is Unit unit ? unit.Passage : Passage.None);

    /// <summary>What the body drags, as the follower of the member it follows, where it stands now.</summary>
    public Follower? Follower(TileGrid grid) => Dragged?.AsFollower(grid);

    private static LowHighGroundConnector ConnectorOf(Entity entity)
        => entity is Unit unit ? unit.Climbing : LowHighGroundConnector.Default;
}
