using MultipurposePathfinding;

namespace LowAgeCore;

/// <summary>
/// Ties its owner to a source entity, found from the chain that applied it when it starts (its source location: the
/// chain's origin, or the source, who applied it; see <see cref="AppliedEffectChain"/>). When the source moves, it
/// drags its owner along by the leash (<see cref="Follower"/>), and when the tether is calculated for the source's
/// pathfinding, the source only moves where its owner can then be. On a leash of 0 between two entities that occupy
/// space, the two stand on the same tiles as one body (<see cref="EntityBody"/>, <see cref="HoldsInBody"/>): whichever
/// moves or is pushed, both go. Extending selection, an attack or ability aimed at its owner is aimed at its source
/// (<see cref="Entity.AimedAt"/>); sharing damage, a hit on either of the two hurts the other too, and a hit on an owner
/// that isn't an actor hurts its source (<see cref="DamageSharing"/>). It ends when its source is destroyed, at once
/// when it was before it started (<see cref="CatchUp"/>). A tether its source's pathfinding ignores is not implemented.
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

    /// <summary>
    /// Whether its owner follows its source's moves: it has a source still in the game and is calculated for the
    /// source's pathfinding.
    /// </summary>
    public bool Follows => IsBeingDestroyed is false && Blueprint.CalculatedForSourcePathfinding
                                                    && Source is { Lifecycle.IsBeingDestroyed: false };

    /// <summary>
    /// Whether it holds its owner and its source in one body (<see cref="EntityBody"/>): it follows, on a leash of 0,
    /// and both occupy space and can move (no structure).
    /// </summary>
    public bool HoldsInBody => Follows && Blueprint.MaximumLeashRange == 0 && HoldsInBodyBetween(Owner, Source!);

    /// <summary>Whether a tether of this blueprint between the two would hold them in one body.</summary>
    public static bool HoldsInBodyBetween(Data.Tether blueprint, Entity owner, Entity source)
        => blueprint.CalculatedForSourcePathfinding && blueprint.MaximumLeashRange == 0
                                                    && HoldsInBodyBetween(owner, source);

    private static bool HoldsInBodyBetween(Entity owner, Entity source)
        => owner.OccupiesSpace && source.OccupiesSpace && owner.CountsAsStructure is false
                                                       && source.CountsAsStructure is false;

    /// <summary>Finds its source from the chain that applied it.</summary>
    public override void Start() => Source = SourceFrom(Blueprint, Applied, Owner);

    /// <summary>
    /// The source a tether of the blueprint applied by the chain to the owner finds (see <see cref="Tether"/>).
    /// </summary>
    public static Entity? SourceFrom(Data.Tether blueprint, IEffectHistory? applied, Entity owner)
    {
        var source = blueprint.Source;
        return source switch
        {
            _ when source.Equals(Location.Origin) => applied?.OriginEntityOrNull,
            _ when source.Equals(Location.Source) || source.Equals(Location.Inherited) => applied?.SourceEntityOrNull,
            _ when source.Equals(Location.Self) => owner,
            _ => null
        };
    }

    /// <summary>
    /// Which of the two comes within the leash when the tether starts out of it (<see cref="Data.Tether.Joining"/>):
    /// the source, or by default the owner.
    /// </summary>
    public static Entity Joining(Data.Tether blueprint, Entity owner, Entity source)
        => blueprint.Joining.Equals(Location.Source) ? source : owner;

    /// <summary>
    /// The one of its two entities that comes within the leash when it starts out of it (<see cref="Joining"/>); none
    /// without a source.
    /// </summary>
    public Entity? Joiner => Source is null ? null : Joining(Blueprint, Owner, Source);

    /// <summary>Listens for its source's destruction.</summary>
    public override void StartInGame(GameNotifications notifications)
    {
        _notifications = notifications;
        notifications.Entities.EntityDestroyed += OnEntityDestroyed;
    }

    /// <summary>
    /// A source destroyed before it started (e.g. on its way to join its owner) ends it at once, as its destruction would
    /// have.
    /// </summary>
    public override void CatchUp()
    {
        if (Source is { Lifecycle.IsBeingDestroyed: true } && IsBeingDestroyed is false)
        {
            End(true);
            return;
        }

        base.CatchUp();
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
    /// has no source, isn't calculated for the source's pathfinding, stands on no tile, is a structure (structures
    /// never move) or is held in one body with its source (<see cref="HoldsInBody"/>: no follower).
    /// </summary>
    public Follower? AsFollower(TileGrid grid)
    {
        if (Source is null || Blueprint.CalculatedForSourcePathfinding is false || IsBeingDestroyed
            || Owner.CountsAsStructure || HoldsInBody || grid.GetTileOf(Owner)?.Point is not { } point)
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
