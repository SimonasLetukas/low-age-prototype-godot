using System;
using System.Collections.Generic;
using System.Linq;
using LowAgeCommon;
using MultipurposePathfinding;

namespace LowAgeCore;

/// <summary>
/// State of an entity on the map: identity, owner, position and size, lifecycle and modification flags.
/// </summary>
public class Entity : IClassFromBlueprint<Data.Entity>, ITarget, IEquatable<Entity>
{
    /// <summary>
    /// The entity was destroyed (by the source entity, if any); <c>triggersOnDeathBehaviours</c> is false when
    /// on-death behaviours are blocked.
    /// </summary>
    public event Action<Entity, Entity?, bool> Destroyed = delegate { };

    /// <summary>The entity is about to be placed on the map.</summary>
    public event Action<Entity> Placing = delegate { };

    /// <summary>The entity was placed on the map.</summary>
    public event Action<Entity> Placed = delegate { };

    /// <summary>The entity is complete (built, or placed without a cost).</summary>
    public event Action<Entity> Completed = delegate { };

    /// <summary>A behaviour was taken off the entity without ending (e.g. its buildable on completion).</summary>
    public event Action<Behaviour> BehaviourDetached = delegate { };

    /// <summary>A behaviour of the entity ended or was taken off, once it has left the entity.</summary>
    public event Action<Behaviour> BehaviourEnded = delegate { };

    /// <summary>A behaviour was put on the entity (before it is stacked and started).</summary>
    public event Action<Behaviour> BehaviourAttached = delegate { };

    /// <summary>A behaviour put on the entity started working.</summary>
    public event Action<Behaviour> BehaviourStarted = delegate { };

    /// <summary>A modification flag was added or removed.</summary>
    public event Action ModificationFlagsChanged = delegate { };

    /// <summary>
    /// Who may pass through the entity (see <see cref="CanBeMovedThroughAt(Point, Team)"/>), or come onto its paths
    /// (<see cref="AllowsConnectionBetweenPoints"/>, e.g. a lock: <see cref="Ascendable.Opened"/>), changed: its
    /// occupation and connections are decided again.
    /// </summary>
    public event Action<Entity> PassRuleChanged = delegate { };

    public Data.Entity Blueprint { get; }
    public Guid InstanceId { get; set; }
    public int CreationToken { get; set; }

    /// <summary>
    /// The effect chain that created it, when an effect did (<see cref="CreateEntity"/>): its initial behaviours
    /// continue it, and so do a doodad's own effects. A built or starting entity has none.
    /// </summary>
    public EffectChain? CreatedBy { get; protected set; }
    public Player Player { get; }
    public Vector2Int PrimaryPosition { get; set; }
    public Vector2Int Size { get; protected set; } = Vector2Int.One;
    public IList<Vector2Int> OccupyingPositions => new Area(PrimaryPosition, Size).ToList();

    /// <summary>
    /// Whether the entity's point is on high ground: the level of the tile of its primary position, where it stands in
    /// the pathfinding (a unit's other tiles are the highest at their positions, see
    /// <see cref="TileGrid.GetOccupiedTiles"/>); a doodad's one level. Structures are always on the ground. Whether the
    /// rules take it as on high ground is <see cref="IsOnHighGround"/>.
    /// </summary>
    public bool IsPointOnHighGround { get; set; }

    /// <summary>
    /// The high ground below its point is gone: its point is on the low ground (whether it fell, with its fall damage, or
    /// stays on high ground by its other tiles: see <see cref="Destruction"/>).
    /// </summary>
    public void DropToLowGround() => IsPointOnHighGround = false;

    /// <summary>
    /// Whether the entity is on high ground (decided): when at least one tile it occupies is high ground, e.g. a larger
    /// unit standing partly on a step, or on what is left of the high grounds under it; its height is the highest of
    /// its tiles'. What the rules go by (vision, "high ground only" and "low ground only" validators, the tiles right
    /// below a ranged attacker, the fall: <see cref="Destruction"/>), taken from its tiles whenever it takes them
    /// (<see cref="TileGrid.AddOccupation"/>, <see cref="TileGrid.AddDoodad"/>). Structures are always on the ground.
    /// </summary>
    public bool IsOnHighGround { get; internal set; }

    /// <summary>Its stats; none for most doodads (see <see cref="Doodad.Stats"/>).</summary>
    public virtual ActorStats? Stats => null;

    /// <summary>How it is hurt and healed; none for an entity that can't be hurt.</summary>
    public virtual Vitals? Vitals => null;

    /// <summary>
    /// Whether the rules take it as a unit wherever they look for one: a unit, or a doodad standing in as one
    /// (<see cref="Doodad.StandsIn"/>). What stands for an actor when aimed at is judged as that actor instead
    /// (<see cref="AimedAt"/>).
    /// </summary>
    public virtual bool CountsAsUnit => this is Unit;

    /// <summary>Whether the rules take it as a structure (see <see cref="CountsAsUnit"/>).</summary>
    public virtual bool CountsAsStructure => this is Structure;

    /// <summary>The faction it is a unit or structure of, whoever's it is; none for scenery.</summary>
    public virtual FactionId? OriginalFaction => (this as Actor)?.Blueprint.OriginalFaction;

    /// <summary>The actor it is, or whose doing it is (for a doodad: the closest in the chain that created it).</summary>
    public virtual Actor? ActorBehind => this as Actor;

    /// <summary>
    /// Where the entity sees from and how far: its occupied positions, from high ground while it is on high ground
    /// (<see cref="IsOnHighGround"/>), plus the sources along a path it moves along; null when it has no vision.
    /// </summary>
    public (ISet<VisionSource> From, int Range)? GetVision(IEnumerable<VisionSource>? alongPath = null)
    {
        if (Stats?.Vision is not { } vision)
            return null;

        var from = OccupyingPositions.Select(position => new VisionSource(position, IsOnHighGround)).ToHashSet();
        foreach (var source in alongPath ?? [])
            from.Add(source);

        return (from, (int)vision.CurrentAmount);
    }

    /// <summary>
    /// Whether the player sees what the entity sees: when one of its buffs gives it to the player who started the chain
    /// that applied the buff (<see cref="Data.EntityModificationFlag.ProvidesVisionToOriginPlayer"/>), or to that
    /// player's allies too (<see cref="Data.EntityModificationFlag.ProvidesVisionToOriginAllies"/>).
    /// </summary>
    public virtual bool GivesVisionTo(Player player) => Behaviours.OfType<Buff>()
        .Any(buff => buff.IsBeingDestroyed is false
                     && buff.History?.First.InitiatorPlayer is { } origin
                     && ((origin.Equals(player) && buff.Blueprint.ModificationFlags
                             .Contains(Data.EntityModificationFlag.ProvidesVisionToOriginPlayer))
                         || (origin.Team.IsAllyTo(player.Team)
                             && buff.Blueprint.ModificationFlags
                                 .Contains(Data.EntityModificationFlag.ProvidesVisionToOriginAllies))));

    /// <summary>The entities on the ground tiles right below its high-ground tiles (each once).</summary>
    public List<Entity> GetEntitiesBelow(TileGrid grid)
    {
        var entities = new List<Entity>();
        foreach (var position in grid.GetOccupiedTiles(this).Where(tile => tile.IsHighGroundTile)
                     .Select(tile => tile.Position))
        {
            var entity = grid.GetTile(position, false)?.GetFirstOccupantOrNull();
            if (entity is not null && entities.Any(x => x.InstanceId.Equals(entity.InstanceId)) is false)
                entities.Add(entity);
        }

        return entities;
    }

    /// <summary>
    /// Whether the entity occupies its tiles: units and structures do, a doodad only if its blueprint says so
    /// (otherwise it covers them without occupying them, see <see cref="Tile.GetDoodads"/>).
    /// </summary>
    public virtual bool OccupiesSpace => true;

    public EntityLifecycle Lifecycle { get; } = new();
    public IReadOnlyList<EntityModificationFlag> ModificationFlags => _modificationFlags;
    public ISet<Ability> TargetedBy { get; } = new HashSet<Ability>();

    /// <summary>
    /// Behaviours currently on the entity, in the order they were added (ended ones are removed right away).
    /// </summary>
    public IReadOnlyList<Behaviour> Behaviours => _behaviours;

    private readonly List<Behaviour> _behaviours = [];

    private readonly List<EntityModificationFlag> _modificationFlags = [];

    public Entity(Data.Entity blueprint, Player player, Guid instanceId)
    {
        Blueprint = blueprint;
        Player = player;
        InstanceId = instanceId;
    }

    /// <summary>
    /// The core entity for a blueprint: a unit, a structure or a doodad.
    /// </summary>
    public static Entity Create(Data.Entity blueprint, Player player, Guid instanceId) => blueprint switch
    {
        Data.Unit unit => new Unit(unit, player, instanceId),
        Data.Structure structure => new Structure(structure, player, instanceId),
        Data.Doodad doodad => new Doodad(doodad, player, instanceId),
        _ => throw new ArgumentOutOfRangeException(nameof(blueprint), blueprint.Id.ToString(),
            "Only units, structures and doodads can be created.")
    };

    public void AddBehaviour(Behaviour behaviour) => _behaviours.Add(behaviour);

    private GameNotifications? _notifications;

    /// <summary>Starts listening to the game (its phases).</summary>
    public void Attach(GameNotifications notifications)
    {
        _notifications = notifications;
        notifications.Turns.WhenPhaseStarted += OnTurnWhenPhaseStarted;
    }

    /// <summary>Stops listening to the game.</summary>
    public void Detach()
    {
        if (_notifications is null)
            return;

        _notifications.Turns.WhenPhaseStarted -= OnTurnWhenPhaseStarted;
        _notifications = null;
    }

    private void OnTurnWhenPhaseStarted(int turn, TurnPhase phase) => OnPhaseStarted(phase);

    /// <summary>A phase started (once attached to the game).</summary>
    protected virtual void OnPhaseStarted(TurnPhase phase)
    {
    }

    /// <summary>
    /// Puts the behaviours (each once, in the content's order) on the entity, as applied by an effect chain; types
    /// that are not implemented yet are skipped.
    /// </summary>
    /// <param name="belongsTo">Whose they are (see <see cref="Behaviour.BelongsTo"/>).</param>
    public void AddBehaviours(IEnumerable<BehaviourId> behaviourIds, EffectChain history, Blueprint content,
        Entity? belongsTo = null)
    {
        foreach (var blueprint in content.Behaviours.Join(behaviourIds.Distinct(), behaviour => behaviour.Id,
                     id => id, (behaviour, _) => behaviour))
        {
            var behaviour = Behaviour.Create(blueprint);
            if (behaviour is null)
                continue;

            ApplyBehaviour(behaviour, history, true, belongsTo);
        }
    }

    /// <summary>
    /// Puts a buildable on the entity when it is built (other on-build behaviour types are not implemented).
    /// </summary>
    public void AddOnBuildBehaviour(BehaviourId behaviourId, Blueprint content, IResourceService resources)
    {
        var blueprint = content.Behaviours.FirstOrDefault(x => x.Id.Equals(behaviourId));
        if (blueprint is not Data.Buildable buildable)
            return;

        ApplyBehaviour(new Buildable<Ability>(buildable, resources), null, false);
    }

    /// <summary>
    /// The entity's cost: being built pays it over time; without a cost (or a build progress) the entity is placed
    /// complete.
    /// </summary>
    public virtual void SetCost(IList<Payment> cost)
    {
        if (cost.Count == 0 || CreationProgress is null)
        {
            Lifecycle.RemoveCost();
            CreationProgress = null;
            return;
        }

        CreationProgress.SetTotalCost(cost);
    }

    /// <summary>
    /// The entity's build progress while it is being built (none once completed, or for an entity without cost).
    /// </summary>
    public Buildable<Ability>? CreationProgress
    {
        get => _creationProgress;
        set
        {
            var previous = _creationProgress;
            _creationProgress = value;
            OnCreationProgressChanged(previous, value);
        }
    }

    private Buildable<Ability>? _creationProgress;

    /// <summary>Whether a behaviour of the entity provides high ground on it.</summary>
    public bool ProvidesHighGround => _behaviours.OfType<HighGroundProvider>().Any();

    /// <summary>
    /// Whether a unit of the team can end its movement on the point: on the entity's high ground, or anywhere
    /// outside the entity.
    /// </summary>
    public virtual bool CanBeMovedOnAt(Point point, Team forTeam)
    {
        if (HasHighGroundAt(point, forTeam))
            return true;

        if (point.Position.IsInBoundsOf(PrimaryPosition, PrimaryPosition + Size))
            return false;

        return true;
    }

    /// <summary>
    /// What an attack or ability aimed at the entity is aimed at: the actor a tether of the entity extends selection to
    /// (<see cref="Tether.ExtendsSelectionTo"/>), otherwise the entity itself.
    /// </summary>
    public Entity AimedAt => Behaviours.OfType<Tether>().Select(tether => tether.ExtendsSelectionTo)
        .OfType<Actor>().FirstOrDefault() ?? (Entity)this;

    /// <summary>
    /// Whom damage done to the entity is done to: itself if it can be hurt, otherwise the actor a tether of the entity
    /// shares damage with (<see cref="Tether.SharesDamageWith"/>); none if nothing takes it.
    /// </summary>
    public Entity? TakesDamageAs => Vitals is not null
        ? this
        : Behaviours.OfType<Tether>().Select(tether => tether.SharesDamageWith).OfType<Actor>().FirstOrDefault();

    /// <summary>
    /// Whom a hit on the entity hurts, in the order they are hurt: itself if it can be hurt, then those the tethers
    /// sharing damage reach from it (<see cref="DamageSharing"/>).
    /// </summary>
    /// <param name="areaReached">For a hit of an area, whom it has reached so far, which this adds to; none for a
    /// single hit.</param>
    public IReadOnlyList<Entity> HitReaches(ISet<Entity>? areaReached = null)
        => DamageSharing.Reached(this, _notifications?.Entities.All ?? [], areaReached);

    /// <summary>
    /// Whose actions a duration counted in actions counts on this entity: its own (see <see cref="Doodad"/> for an entity
    /// that doesn't act).
    /// </summary>
    public virtual Entity ActionsCountedFor => this;

    /// <summary>
    /// The entity is dragged along the tiles (one for each step, the first where it stands) to the last one, its primary
    /// position there, on that tile's level, spending nothing. The caller takes it off its tiles before and puts it on
    /// them after (see <see cref="GameMap.MoveUnit"/>).
    /// </summary>
    public virtual void MoveAlong(IReadOnlyList<Tile> tiles)
    {
        if (tiles.Count == 0)
            return;

        PrimaryPosition = tiles[^1].Position;
        IsPointOnHighGround = tiles[^1].IsHighGroundTile;
    }

    /// <summary>The entity left these tiles on a move (its own or being dragged), one by one, in order.</summary>
    public event Action<Entity, Tile> LeftTile = delegate { };

    /// <summary>
    /// Reports the tiles the entity left on a move, given the tiles it covered at each step (the first where it
    /// started): at each step, those of its footprint the next step no longer covers.
    /// </summary>
    internal void ReportLeftTiles(IReadOnlyList<IReadOnlyList<Tile>> footprints)
    {
        for (var step = 0; step < footprints.Count - 1; step++)
        {
            foreach (var tile in footprints[step].Except(footprints[step + 1]))
                LeftTile(this, tile);
        }
    }

    /// <summary>
    /// An attack aimed at the entity was applied, from the attacker with the attack type: its hit landed (on it and on
    /// those sharing its damage). Not raised for a hit it shared with another, an area's or an ability's damage.
    /// </summary>
    public event Action<Entity, Actor, AttackType> Attacked = delegate { };

    /// <summary>Reports an attack aimed at the entity, once its hit landed (see <see cref="Attacked"/>).</summary>
    internal void ReportAttacked(Actor attacker, AttackType attackType) => Attacked(this, attacker, attackType);

    /// <summary>
    /// Extra damage its behaviours' reactions to an attack on it by the attacker would deal to the actor hurt (it, or
    /// an actor sharing its damage), for attack previews (see <see cref="Behaviour.SimulateAttackedDamage"/>).
    /// </summary>
    public int SimulateAttackedDamage(Actor attacker, Entity hurt, DryRun preview)
        => Behaviours.ToList().Sum(behaviour => behaviour.SimulateAttackedDamage(attacker, hurt, preview));

    /// <summary>Whether a unit of the team can pass through the point (on its way elsewhere).</summary>
    public virtual bool CanBeMovedThroughAt(Point point, Team forTeam) => true;

    /// <summary>
    /// Whether a unit of the team moving with the passage (see <see cref="Unit.Passage"/>) can pass through the point:
    /// as one of its team, unless the entity lets such a unit through (e.g. a unit lets through a unit passing units).
    /// </summary>
    public virtual bool CanBeMovedThroughAt(Point point, Team forTeam, Passage passage) 
        => CanBeMovedThroughAt(point, forTeam);

    public bool HasHighGroundAt(Point point, Team forTeam)
    {
        if (point.IsHighGround is false)
            return false;

        if (ProvidesHighGround is false)
            return false;

        var position = point.Position;

        if (position.IsInBoundsOf(PrimaryPosition, PrimaryPosition + Size) is false)
            return false;

        return _behaviours.OfType<HighGroundProvider>().Any(x => x.CanBeMovedOnAt(position, forTeam));
    }

    /// <summary>Whether the entity's high ground behaviours allow moving between the points.</summary>
    public bool AllowsConnectionBetweenPoints(Point fromPoint, Point toPoint, Team forTeam) => _behaviours
        .OfType<HighGroundProvider>()
        .All(x => x.AllowsConnectionBetweenPoints(fromPoint, toPoint, forTeam));

    /// <summary>Whether the entity, while being placed, may go anywhere on the map (not only on target tiles).</summary>
    public bool CanBePlacedOnTheWholeMap { get; private set; }

    /// <summary>
    /// The entity starts being placed by its player.
    /// </summary>
    public void StartPlacement(bool canBePlacedOnTheWholeMap)
    {
        Lifecycle.StartPlacement();
        CanBePlacedOnTheWholeMap = canBePlacedOnTheWholeMap;
    }

    /// <summary>
    /// Decides whether the entity can be placed where it is, on the given (highest) tiles it would occupy (see
    /// <see cref="PlacementRules.IsValid"/>; there is no placement area to stay in when it can go anywhere), and, for a
    /// unit, whether it can stand there.
    /// </summary>
    /// <param name="entitiesOn">The entities on a tile (see <see cref="TileGrid.EntitiesOn"/>).</param>
    /// <param name="unitCanStand">Whether a unit can stand where it is (none: not checked).</param>
    public bool DeterminePlacementValidity(IList<Tile?> tiles, Func<Tile, bool>? isInPlacementArea, 
        bool requiresVision, IResourceService resources, IResearchService research, Blueprint content,
        Func<Tile, IEnumerable<Entity>> entitiesOn, Func<Unit, bool>? unitCanStand = null)
    {
        isInPlacementArea = CanBePlacedOnTheWholeMap ? null : isInPlacementArea;
        Lifecycle.SetPlacementValidity(PlacementRules.IsValid(this, tiles, isInPlacementArea, requiresVision,
                                           resources, research, content, entitiesOn)
                                       && (this is not Unit unit || unitCanStand?.Invoke(unit) is not false));
        return Lifecycle.CanBePlaced;
    }

    /// <summary>
    /// Whether the source can target this entity: only enemies, unless same team combat is allowed.
    /// </summary>
    public virtual ValidationResult CanBeTargetedBy(Entity source, bool allowSameTeamCombat)
        => Player.Team.IsEnemyTo(source.Player.Team) || allowSameTeamCombat
            ? ValidationResult.Valid
            : ValidationResult.Invalid("Target cannot be on the same team!");

    /// <summary>The request to place this entity (a candidate) where it stands, as it is.</summary>
    public EntityPlacedRequestEvent ToPlacementRequest() => new()
    {
        BlueprintId = Blueprint.Id,
        MapPosition = PrimaryPosition,
        Cost = Lifecycle.HasCost ? CreationProgress?.TotalCost ?? [] : [],
        InstanceId = InstanceId,
        ActorRotation = this is Actor actor ? actor.Rotation : IsometricRotation.BottomRight,
        PlayerStableId = Player.StableId
    };

    /// <summary>
    /// The entity is placed as a candidate (waiting for the server to confirm its placement); one that is not
    /// validly placed is destroyed.
    /// </summary>
    public bool TryBecomeCandidate()
    {
        switch (Lifecycle.TryBecomeCandidate())
        {
            case EntityLifecycle.CandidateResult.NotInPlacement:
                return false;
            case EntityLifecycle.CandidateResult.InvalidPlacement:
                Destroy(null);
                return false;
            default:
                return true;
        }
    }

    /// <summary>
    /// The server confirmed the entity's placement (at the position and with the creation token it decided).
    /// </summary>
    public void ForceCandidate(Vector2Int position, int creationToken)
    {
        CreationToken = creationToken;
        PrimaryPosition = position;
        Lifecycle.ForceCandidate();
    }

    /// <summary>
    /// Places the entity when it is ready to be placed (a candidate); otherwise it is destroyed.
    /// </summary>
    public bool TryPlace()
    {
        if (Lifecycle.IsReadyToBePlaced is false)
        {
            Destroy(null);
            return false;
        }

        Placing(this);
        Lifecycle.MarkPlaced();
        Placed(this);

        if (Lifecycle.HasCost is false)
            Complete();

        return true;
    }

    /// <summary>
    /// The entity is complete: marked so, then its type's completion (e.g. an actor's birth), then notified.
    /// </summary>
    public void Complete()
    {
        Lifecycle.MarkCompleted();
        OnCompleted();
        Completed(this);
    }

    protected virtual void OnCompleted()
    {
    }

    protected virtual void OnCreationProgressChanged(Buildable<Ability>? previous, Buildable<Ability>? current)
    {
    }

    /// <summary>Takes a behaviour off the entity without ending it.</summary>
    protected void DetachBehaviour(Behaviour behaviour)
    {
        _behaviours.Remove(behaviour);
        BehaviourDetached(behaviour);
        behaviour.LeaveGame();
    }

    /// <summary>
    /// Puts a behaviour on the entity: attaches it, stacks it with the entity's behaviours, resets its duration and
    /// starts it; then (unless it is added on build) tells the other behaviours, which may stack it, end it when it
    /// does not stack, and reset durations. A behaviour whose start destroys the entity (e.g. its initial damage) ended
    /// with it, and one ending with what already happened (<see cref="Behaviour.CatchUp"/>) ends at once: nothing more of
    /// it happens.
    /// </summary>
    public void ApplyBehaviour(Behaviour behaviour, EffectChain? history, bool notifyOtherBehaviours,
        Entity? belongsTo = null)
    {
        behaviour.Attach(this, history, belongsTo);
        _behaviours.Add(behaviour);
        BehaviourAttached(behaviour);
        if (_notifications is not null)
            behaviour.Listen(_notifications);

        behaviour.InitializeStack(_behaviours);
        behaviour.Duration.ResetDuration();
        behaviour.Start();
        if (Lifecycle.IsBeingDestroyed)
            return;

        if (_notifications is not null)
            behaviour.StartInGame(_notifications);
        BehaviourStarted(behaviour);

        if (_notifications is not null)
        {
            behaviour.CatchUp();
            if (behaviour.IsBeingDestroyed)
                return;
        }

        if (notifyOtherBehaviours is false)
            return;

        foreach (var otherBehaviour in _behaviours.ToList())
        {
            var outcome = otherBehaviour.OnBehaviourAdded(behaviour);
            if (outcome is Behaviour.AddedOutcome.Ignored)
                continue;

            if (outcome is Behaviour.AddedOutcome.Replaced)
            {
                if (otherBehaviour.Blueprint.CanResetDuration is false)
                    behaviour.Duration.CarryOver(otherBehaviour.Duration);
                otherBehaviour.TakeOff();
                continue;
            }

            if (outcome is Behaviour.AddedOutcome.AddedMustEnd)
                behaviour.End(false);

            otherBehaviour.ResetDurationsAfterAdded();
        }
    }

    /// <summary>The behaviour leaves the entity as it stops (see <see cref="BehaviourEnded"/>).</summary>
    public void RemoveBehaviour(Behaviour behaviour)
    {
        if (_behaviours.Remove(behaviour))
            BehaviourEnded(behaviour);
    }

    /// <summary>How the entity left the game without dying (see <see cref="Depart"/>); none while it is in it, or died.</summary>
    public Departure? Departure { get; private set; }

    /// <summary>
    /// The entity leaves the game without dying, once, through the ability given: it is destroyed as far as everything
    /// that needs it there goes (e.g. behaviours lasting as long as it does), but nothing that happens on a death does:
    /// its on-death behaviours don't run and nobody killed it. Those told of the destruction find its
    /// <see cref="Departure"/>.
    /// </summary>
    public void Depart(Entity? source, Ability? through)
    {
        if (Lifecycle.IsBeingDestroyed)
            return;

        Departure = new Departure(through);
        Destroy(source, triggersOnDeathBehaviours: false);
    }

    /// <summary>
    /// Destroys the entity once; later calls are ignored.
    /// </summary>
    public void Destroy(Entity? source, bool triggersOnDeathBehaviours = true)
    {
        if (Lifecycle.TryBeginDestroy() is false)
            return;

        Destroyed(this, source, triggersOnDeathBehaviours);
        LeaveGame();
    }

    /// <summary>
    /// Once destroyed (and everyone was told): its remaining behaviours leave the game, then it stops listening.
    /// </summary>
    protected virtual void LeaveGame()
    {
        foreach (var behaviour in _behaviours.ToList())
            behaviour.LeaveGame();

        Detach();
    }

    public bool HasModificationFlag(EntityModificationFlag flag) => _modificationFlags.Contains(flag);

    /// <summary>
    /// Whether a flag changes who sees it (<see cref="EntityModificationFlag.OnlyVisibleToAllies"/>,
    /// <see cref="EntityModificationFlag.OnlyVisibleInFogOfWar"/>; see <see cref="Vision.IsVisibleTo"/>).
    /// </summary>
    public bool IsVisibilityRestricted => HasModificationFlag(EntityModificationFlag.OnlyVisibleToAllies)
                                          || HasModificationFlag(EntityModificationFlag.OnlyVisibleInFogOfWar);

    public void AddModificationFlag(EntityModificationFlag flag)
    {
        _modificationFlags.Add(flag);
        OnModificationFlagsChanged();
        ModificationFlagsChanged();
    }

    /// <summary>
    /// Removes one occurrence of the flag (flags added by several behaviours stay until all of them removed it).
    /// </summary>
    public void RemoveModificationFlag(EntityModificationFlag flag)
    {
        var foundFlag = _modificationFlags.FirstOrDefault(f => f.Equals(flag));
        if (foundFlag is not null)
            _modificationFlags.Remove(foundFlag);

        // Also raised when the flag was not there: observers re-evaluate the flags either way.
        OnModificationFlagsChanged();
        ModificationFlagsChanged();
    }

    protected internal void RaisePassRuleChanged() => PassRuleChanged(this);

    /// <summary>The entity's own rules for its flags (re-evaluated on every change, before observers hear of it).</summary>
    protected virtual void OnModificationFlagsChanged()
    {
    }

    /// <summary>
    /// Entities are equal when their instance ids are, like their views; hashing by the id also makes sets and
    /// dictionaries of entities iterate in the same order on every peer.
    /// </summary>
    public bool Equals(Entity? other) => other is not null && InstanceId.Equals(other.InstanceId);

    public override bool Equals(object? obj) => obj is Entity other && Equals(other);

    public override int GetHashCode() => InstanceId.GetHashCode();

    public override string ToString() => $"{Blueprint.DisplayName} '{InstanceId}' entity at {PrimaryPosition}";
}
