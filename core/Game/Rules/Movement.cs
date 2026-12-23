using LowAgeCommon;

namespace LowAgeCore;

/// <summary>
/// Units moving: a unit starts with its movement restored, the reachable points and move requests of this peer's
/// units, and applying confirmed moves (<see cref="GameMap.MoveUnit"/>). A unit something is tethered to drags it along
/// (<see cref="Tether"/>): it is offered only the moves that leave its follower where it can be.
/// </summary>
public sealed class Movement
{
    private readonly GameWorld _world;

    public Movement(GameWorld world)
    {
        _world = world;
        world.Entities.Added += OnEntityAdded;
    }

    /// <summary>
    /// The points the unit can move to with the movement it has left (this also prepares the path search from the
    /// unit, see <see cref="RequestMove"/>).
    /// </summary>
    public IList<MultipurposePathfinding.Point> GetAvailableMoves(Unit unit) => _world.RequiredMap.Pathfinding
        .GetAvailablePoints(unit.PrimaryPosition, unit.Movement.CurrentAmount, unit.IsOnHighGround, unit.Climbing,
            unit.Player.Team, unit.Size.X, follower: FollowerOf(unit))
        .ToList();

    /// <summary>
    /// The path the unit would take to one of its move targets (as <see cref="RequestMove"/> sends it), from where it
    /// stands; empty when there is none.
    /// </summary>
    public IList<MultipurposePathfinding.Point> FindPath(Unit unit, MultipurposePathfinding.Point to)
    {
        GetAvailableMoves(unit);
        return _world.RequiredMap.Pathfinding
            .FindPath(to, unit.Climbing, unit.Player.Team, unit.Size.X, FollowerOf(unit))
            .ToList();
    }

    /// <summary>
    /// What the unit drags along when it moves, where it stands now (see <see cref="Tether.AsFollower"/>): the first,
    /// by instance id, of the tethers to it that are calculated for its pathfinding; none if nothing is tethered to it.
    /// </summary>
    public MultipurposePathfinding.Follower? FollowerOf(Unit unit) => TetherTo(unit)?.AsFollower(_world.RequiredMap.Grid);

    private Tether? TetherTo(Unit unit) => _world.Entities.All
        .Where(entity => entity.Lifecycle.IsBeingDestroyed is false)
        .SelectMany(entity => entity.Behaviours.OfType<Tether>())
        .Where(tether => unit.Equals(tether.Source) && tether.Blueprint.CalculatedForSourcePathfinding)
        .OrderBy(tether => tether.Owner.InstanceId)
        .FirstOrDefault();

    /// <summary>
    /// Where the unit can move to: the reachable points (<see cref="GetAvailableMoves"/>) where it can stand
    /// (<see cref="CanStandOn"/>).
    /// </summary>
    public IList<MultipurposePathfinding.Point> GetMoveTargets(Unit unit) => WhereItCanStand(unit, 
        GetAvailableMoves(unit));

    /// <summary>
    /// How far the unit can get within its reach (its full movement, whatever is left of it): the points it could
    /// stand on, e.g. for the preview shown when hovering it.
    /// </summary>
    public IList<MultipurposePathfinding.Point> GetReach(Unit unit) => WhereItCanStand(unit, _world.RequiredMap
        .Pathfinding.GetAvailablePoints(unit.PrimaryPosition, unit.Reach, unit.IsOnHighGround, unit.Climbing,
            unit.Player.Team, unit.Size.X, true, FollowerOf(unit)));

    /// <summary>The points (e.g. reachable ones) where the unit can stand.</summary>
    public IList<MultipurposePathfinding.Point> WhereItCanStand(Unit unit, 
        IEnumerable<MultipurposePathfinding.Point> points) 
        => points.Where(point => CanStandOn(unit, point)).ToList();

    /// <summary>
    /// Whether the unit can stand on the point (see <see cref="MultipurposePathfinding.IPathfinding.CanStandOn"/>):
    /// e.g. it can pass through its allies, but not stop on them.
    /// </summary>
    public bool CanStandOn(Unit unit, MultipurposePathfinding.Point point) => _world.RequiredMap.Pathfinding
        .CanStandOn(point, unit.Climbing, unit.Player.Team, unit.Size.X, unit.InstanceId);

    /// <summary>
    /// The unit moves to one of its move targets (<see cref="GetMoveTargets"/>): if it can move, the path there is
    /// requested from all peers.
    /// </summary>
    public ValidationResult RequestMove(Unit unit, MultipurposePathfinding.Point to)
    {
        if (unit.PrimaryPosition.Equals(to.Position) 
            || GetMoveTargets(unit).Any(point => point.Id == to.Id) is false)
            return ValidationResult.Invalid("The target tile is outside of the available movement range.");

        if (unit.ActionEconomy.CanMove is false)
            return ValidationResult.Invalid("Can't move!");

        var path = FindPath(unit, to);
        _world.Request(new UnitMovedAlongPathEvent(unit.InstanceId, path.Select(point => point.Id)));
        return ValidationResult.Valid;
    }

    /// <summary>
    /// A confirmed move: the host stops showing the unit as selected, then the map moves it, dragging what is tethered
    /// to it (by the same follow on every peer).
    /// </summary>
    public void Apply(UnitMovedAlongPathEvent @event, IGameHost host)
    {
        if (_world.Entities.GetById(@event.EntityInstanceId) is not Unit unit)
            return;

        host.OnUnitMoving(unit);
        var dragged = TetherTo(unit) is { } tether && tether.AsFollower(_world.RequiredMap.Grid) is { } follower
            ? (tether.Owner, follower)
            : ((Entity, MultipurposePathfinding.Follower)?)null;
        _world.RequiredMap.MoveUnit(unit, @event.Path, _world.RequiredMapView, dragged);
    }

    private static void OnEntityAdded(Entity entity)
    {
        if (entity is Unit unit)
            unit.RestoreMovement();
    }
}
