using MultipurposePathfinding;

namespace LowAgeCore;

/// <summary>
/// Ties its owner to a source entity, found from the chain that applied it when it starts (its source location: the
/// chain's origin, or the source, who applied it; see <see cref="AppliedEffectChain"/>). When the source moves, it
/// drags its owner along by the leash (<see cref="Follower"/>), and when the tether is calculated for the source's
/// pathfinding, the source only moves where its owner can then be. Extending selection, an attack or ability aimed at
/// its owner is aimed at its source (<see cref="Entity.AimedAt"/>); sharing damage, damage done to its owner is done to
/// its source (<see cref="Entity.TakesDamageAs"/>). It ends when its source is destroyed. A tether its source's
/// pathfinding ignores is not implemented.
/// </summary>
public class Tether : Behaviour, IClassFromBlueprint<Data.Tether>
{
    public new Data.Tether Blueprint { get; }

    /// <summary>The entity its owner is tied to (none if its source location found nobody).</summary>
    public Entity? Source { get; private set; }

    private GameNotifications? _notifications;

    public Tether(Data.Tether blueprint) : base(blueprint)
    {
        Blueprint = blueprint;
    }

    /// <summary>The actor its owner stands for when aimed at, if it extends selection to one still in the game.</summary>
    public Actor? ExtendsSelectionTo => Blueprint.ExtendsSelection ? LivingSourceActor : null;

    /// <summary>The actor damage done to its owner is done to, if it shares damage with one still in the game.</summary>
    public Actor? SharesDamageWith => Blueprint.SharedDamage ? LivingSourceActor : null;

    private Actor? LivingSourceActor => IsBeingDestroyed is false
                                        && Source is Actor { Lifecycle.IsBeingDestroyed: false } actor
        ? actor
        : null;

    /// <summary>Finds its source from the chain that applied it.</summary>
    public override void Start()
    {
        var applied = Applied;
        var source = Blueprint.Source;
        Source = source switch
        {
            _ when source.Equals(Location.Origin) => applied?.OriginEntityOrNull,
            _ when source.Equals(Location.Source) || source.Equals(Location.Inherited) => applied?.SourceEntityOrNull,
            _ when source.Equals(Location.Self) => Owner,
            _ => null
        };
    }

    /// <summary>Listens for its source's destruction.</summary>
    public override void StartInGame(GameNotifications notifications)
    {
        _notifications = notifications;
        notifications.Entities.EntityDestroyed += OnEntityDestroyed;
    }

    protected override void LeaveGame(GameNotifications notifications)
    {
        if (_notifications is not null)
            _notifications.Entities.EntityDestroyed -= OnEntityDestroyed;
        _notifications = null;
        base.LeaveGame(notifications);
    }

    /// <summary>
    /// Its owner as the follower of the source's moves (see <see cref="Follower"/>), where it stands now; none when it
    /// has no source, isn't calculated for the source's pathfinding, stands on no tile or is a structure (structures
    /// never move).
    /// </summary>
    public Follower? AsFollower(TileGrid grid)
    {
        if (Source is null || Blueprint.CalculatedForSourcePathfinding is false || IsBeingDestroyed
            || Owner is Structure || grid.GetTileOf(Owner)?.Point is not { } point)
            return null;

        return new Follower(Owner.InstanceId, Source.InstanceId, point, Owner.Size.X, Owner.Player.Team,
            Blueprint.MaximumLeashRange, Owner.OccupiesSpace);
    }

    private void OnEntityDestroyed(Entity entity, Entity? source, bool triggersOnDeathBehaviours)
    {
        if (Source is null || entity.Equals(Source) is false || IsBeingDestroyed)
            return;

        End(triggersOnDeathBehaviours);
    }
}
