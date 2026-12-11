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
    /// The unit moves to a point the caller chose among the reachable ones (<see cref="GetAvailableMoves"/>, or the
    /// tiles they cover for a larger unit): if it can move, the path there is requested from all peers.
    /// </summary>
    public ValidationResult RequestMove(Unit unit, MultipurposePathfinding.Point to)
    {
        if (unit.ActionEconomy.CanMove is false)
            return ValidationResult.Invalid("Can't move!");

        if (unit.PrimaryPosition.Equals(to.Position))
            return ValidationResult.Invalid("The target tile is outside of the available movement range.");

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
