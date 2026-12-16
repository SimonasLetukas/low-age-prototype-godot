using LowAgeCommon;

namespace LowAgeCore;

/// <summary>
/// Units moving: a unit starts with its movement restored, the reachable points and move requests of this peer's
/// units, and applying confirmed moves (<see cref="GameMap.MoveUnit"/>).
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
        .GetAvailablePoints(unit.PrimaryPosition, unit.Movement.CurrentAmount, unit.IsOnHighGround, unit.Player.Team,
            unit.Size.X)
        .ToList();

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
        .Pathfinding.GetAvailablePoints(unit.PrimaryPosition, unit.Reach, unit.IsOnHighGround, unit.Player.Team,
            unit.Size.X, true));

    /// <summary>The points (e.g. reachable ones) where the unit can stand.</summary>
    public IList<MultipurposePathfinding.Point> WhereItCanStand(Unit unit, 
        IEnumerable<MultipurposePathfinding.Point> points) 
        => points.Where(point => CanStandOn(unit, point)).ToList();

    /// <summary>
    /// Whether the unit can stand on the point: on each tile it would cover, nothing else standing there blocks it.
    /// The pathfinding already leaves out where the unit can't move (terrain, structures, enemies, also under a larger
    /// footprint); this adds what it may pass but not stop on: allies, and a structure's tiles that a unit on the low
    /// ground would cover with high ground above them (the pathfinding lets a larger unit stand partly on an
    /// ascendable high ground, but on the low ground the unit occupies the low tiles, see
    /// <see cref="TileGrid.GetOccupiedTiles"/>). The tiles are those it would occupy: on high ground the highest at
    /// each position (the low ground where there is none); the unit itself, wherever it stands now, doesn't block it.
    /// </summary>
    public bool CanStandOn(Unit unit, MultipurposePathfinding.Point point)
    {
        var grid = _world.RequiredMap.Grid;
        foreach (var offset in IterateVector2Int.Positions(unit.Size.X, unit.Size.X))
        {
            var position = point.Position + offset;
            var tile = point.IsHighGround ? grid.GetHighestTile(position) : grid.GetTile(position, false);
            if (tile?.Point is null)
                continue;

            if (tile.GetOccupants().Any(occupant => occupant.Equals(unit) is false
                                                    && occupant.CanBeMovedOnAt(tile.Point, unit.Player.Team) is false))
                return false;
        }

        return true;
    }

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

        GetAvailableMoves(unit);
        var path = _world.RequiredMap.Pathfinding.FindPath(to, unit.Player.Team, unit.Size.X).ToList();
        _world.Request(new UnitMovedAlongPathEvent(unit.InstanceId, path.Select(point => point.Id)));
        return ValidationResult.Valid;
    }

    /// <summary>A confirmed move: the host stops showing the unit as selected, then the map moves it.</summary>
    public void Apply(UnitMovedAlongPathEvent @event, IGameHost host)
    {
        if (_world.Entities.GetById(@event.EntityInstanceId) is not Unit unit)
            return;

        host.OnUnitMoving(unit);
        _world.RequiredMap.MoveUnit(unit, @event.Path, _world.RequiredMapView);
    }

    private static void OnEntityAdded(Entity entity)
    {
        if (entity is Unit unit)
            unit.RestoreMovement();
    }
}
