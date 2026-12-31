using LowAgeCommon;

namespace LowAgeCore;

/// <summary>
/// Units moving: a unit starts with its movement restored, the reachable points and move requests of this peer's
/// units, and applying confirmed moves (<see cref="GameMap.MoveUnit"/>). A unit moves with the body it stands in
/// (<see cref="EntityBody"/>: the entities tethered to it on a leash of 0, standing on its tiles), which drags what is
/// tethered to one of its members (<see cref="Tether"/>): it is offered only the moves the whole body can make that leave
/// its follower where it can be. Whichever member moves or is pushed, the body goes.
/// </summary>
public sealed class Movement
{
    private readonly GameWorld _world;
    private readonly Func<Collisions> _collisions;

    /// <param name="collisions">The game's collisions (created after the movement, see <see cref="Game"/>).</param>
    public Movement(GameWorld world, Func<Collisions> collisions)
    {
        _world = world;
        _collisions = collisions;
        world.Entities.Added += OnEntityAdded;
    }

    /// <summary>
    /// The points the unit can move to with the movement it has left (this also prepares the path search from the
    /// unit, see <see cref="RequestMove"/>).
    /// </summary>
    public IList<MultipurposePathfinding.Point> GetAvailableMoves(Unit unit) => Search(unit, 
        unit.Movement.CurrentAmount, false);

    /// <summary>
    /// The path the unit would take to one of its move targets (as <see cref="RequestMove"/> sends it), from where it
    /// stands; empty when there is none. A unit in a body: its own points along the body's path.
    /// </summary>
    public IList<MultipurposePathfinding.Point> FindPath(Unit unit, MultipurposePathfinding.Point to)
    {
        GetAvailableMoves(unit);
        var body = BodyOf(unit);
        return _world.RequiredMap.Pathfinding
            .FindPath(to, unit.Climbing, unit.Player.Team, unit.Size.X, body.Follower(_world.RequiredMap.Grid),
                unit.Passage, body.For(unit))
            .ToList();
    }

    private IList<MultipurposePathfinding.Point> Search(Unit unit, float range, bool temporary)
    {
        var body = BodyOf(unit);
        return _world.RequiredMap.Pathfinding
            .GetAvailablePoints(unit.PrimaryPosition, range, unit.IsPointOnHighGround, unit.Climbing, unit.Player.Team,
                unit.Size.X, temporary, body.Follower(_world.RequiredMap.Grid), unit.Passage, body.For(unit))
            .ToList();
    }

    /// <summary>The body the entity stands in (see <see cref="EntityBody"/>), alone if it is in none.</summary>
    public EntityBody BodyOf(Entity entity) => EntityBody.Of(entity, _world.Entities.All);

    /// <summary>
    /// What the unit's body drags along when it moves, where it stands now (see <see cref="EntityBody.Follower"/>);
    /// none if nothing is tethered to a member.
    /// </summary>
    public MultipurposePathfinding.Follower? FollowerOf(Unit unit) => BodyOf(unit).Follower(_world.RequiredMap.Grid);

    /// <summary>
    /// Where the unit can move to: the reachable points (<see cref="GetAvailableMoves"/>) where it can stand
    /// (<see cref="CanStandOn"/>).
    /// </summary>
    public IList<MultipurposePathfinding.Point> GetMoveTargets(Unit unit) => WhereItCanStand(unit, 
        GetAvailableMoves(unit));

    /// <summary>
    /// Which of its move targets (<see cref="GetMoveTargets"/>) the unit goes to when told to go to the point: the point
    /// itself if it is one, otherwise the closest to where it stands from which it would cover the point (a large unit
    /// covers more tiles than the one it is moved by); none when it can't cover it, or covers it already.
    /// </summary>
    public MultipurposePathfinding.Point? TargetCovering(Unit unit, MultipurposePathfinding.Point point,
        IEnumerable<MultipurposePathfinding.Point> targets)
    {
        var others = targets.Where(target => target.Position.Equals(unit.PrimaryPosition) is false).ToList();
        if (others.FirstOrDefault(target => target.Id == point.Id) is { } itself)
            return itself;

        if (Holds(unit.PrimaryPosition, unit.Size.X, point.Position, 1))
            return null;

        return others
            .Where(target => Holds(target.Position, unit.Size.X, point.Position, 1))
            .Where(target => _world.RequiredMap.Grid.GetDilated([target], unit.Size.X)
                .Any(tile => tile.Point.Id == point.Id))
            .OrderBy(target => SquaredDistance(target.Position, unit.PrimaryPosition))
            .ThenBy(target => target.Position.X)
            .ThenBy(target => target.Position.Y)
            .FirstOrDefault();
    }

    /// <summary>
    /// How far the unit can get with the movement it has left (all of it while planning: movement is restored at the
    /// start of each phase), whether or not it may move now: the points it could stand on, e.g. for the preview shown
    /// when hovering it (decided). Unlike <see cref="GetAvailableMoves"/>, it leaves the prepared path search alone.
    /// </summary>
    public IList<MultipurposePathfinding.Point> GetReach(Unit unit) => WhereItCanStand(unit, 
        Search(unit, unit.Movement.CurrentAmount, true));

    /// <summary>The points (e.g. reachable ones) where the unit can stand.</summary>
    public IList<MultipurposePathfinding.Point> WhereItCanStand(Unit unit, 
        IEnumerable<MultipurposePathfinding.Point> points)
    {
        var body = BodyOf(unit).For(unit);
        return points.Where(point => CanStandOn(unit, point, body)).ToList();
    }

    /// <summary>
    /// Whether the unit, with the body it stands in, can stand on the point (see
    /// <see cref="MultipurposePathfinding.IPathfinding.CanStandOn"/>): e.g. it can pass through its allies, but not
    /// stop on them.
    /// </summary>
    public bool CanStandOn(Unit unit, MultipurposePathfinding.Point point) 
        => CanStandOn(unit, point, BodyOf(unit).For(unit));

    private bool CanStandOn(Unit unit, MultipurposePathfinding.Point point, MultipurposePathfinding.Body? body)
        => body is null
            ? _world.RequiredMap.Pathfinding.CanStandOn(point, unit.Climbing, unit.Player.Team, unit.Size.X,
                unit.InstanceId)
            : _world.RequiredMap.Pathfinding.CanStandOn(point, unit.Climbing, unit.Player.Team, unit.Size.X, body);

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
    /// A confirmed move: the host stops showing the unit as selected, then the map moves it with its body, dragging what
    /// is tethered to a member (by the same follow on every peer). It moves in parts (<see cref="Parts"/>), each ending
    /// where it or what it carries enters a doodad acting on whoever enters it, whose collisions run before the next
    /// part: a unit destroyed there goes no further. The tiles they left are reported once the move is over
    /// (<see cref="UnitMove"/>), so what the move leaves behind never acts on the move itself.
    /// </summary>
    public void Apply(UnitMovedAlongPathEvent @event, IGameHost host)
    {
        if (_world.Entities.GetById(@event.EntityInstanceId) is not Unit unit)
            return;

        host.OnUnitMoving(unit);
        MoveInParts(unit, @event.Path.ToList(), pushed: false);
    }

    /// <summary>
    /// The unit moves along the path in parts (<see cref="Parts"/>), carrying its body and dragging what is tethered to
    /// a member; the tiles they left are reported once the move is over.
    /// </summary>
    private void MoveInParts(Unit unit, IReadOnlyList<int> path, bool pushed)
    {
        var collisions = _collisions();
        var moves = new List<UnitMove>();
        collisions.BeginMove();
        try
        {
            foreach (var part in Parts(unit, path, collisions))
            {
                moves.Add(_world.RequiredMap.MoveUnit(unit, part, _world.RequiredMapView, BodyOf(unit), pushed));
                if (unit.Lifecycle.IsBeingDestroyed)
                    break;
            }
        }
        finally
        {
            collisions.EndMove();
        }

        UnitMove.ReportLeftTiles(moves, _world.RequiredMap.Grid);
    }

    /// <summary>
    /// Where a push would take the entity (see <see cref="MultipurposePathfinding.IPathfinding.GetPushPath"/>): with the
    /// body it stands in and what that drags as its follower, an entity tethered to a source outside its body within
    /// its leash of it, and the entities given as moved standing where they were moved to (also its follower or
    /// source); none when it stands on no tile.
    /// </summary>
    public MultipurposePathfinding.PushPath? PlanPush(Entity entity, Vector2Int direction, int length,
        IReadOnlyCollection<MultipurposePathfinding.MovedEntity>? moved = null)
    {
        moved ??= [];
        var map = _world.RequiredMap;
        var grid = map.Grid;
        if (PointOf(entity) is not { } from)
            return null;

        var body = BodyOf(entity);
        var follower = body.Follower(grid) is { } found
            ? MovedPoint(found.Id) is { } followerPoint ? found with { Point = followerPoint } : found
            : null;
        var leash = LeashOf(entity) is var (source, leashLength) && PointOf(source) is { } sourcePoint
            ? new MultipurposePathfinding.Leash(source.InstanceId, sourcePoint, source.Size.X, leashLength)
            : null;
        return map.Pathfinding.GetPushPath(from, direction, length, ConnectorOf(entity), entity.Player.Team,
            entity.Size.X, entity.InstanceId, follower, leash, moved, body.For(entity));

        MultipurposePathfinding.Point? MovedPoint(Guid id)
            => moved.FirstOrDefault(movedEntity => movedEntity.Id == id) is { } movedEntity
                ? grid.GetTile(movedEntity.Position, movedEntity.IsOnHighGround)?.Point
                : null;

        MultipurposePathfinding.Point? PointOf(Entity of) => MovedPoint(of.InstanceId) ?? grid.GetTileOf(of)?.Point;
    }

    /// <summary>
    /// What a push of the entity along the path (<see cref="PlanPush"/>) would carry along: the other members of its
    /// body and what the body drags, each with its tiles at every step (the first where it stands).
    /// </summary>
    public IReadOnlyList<(Entity Entity, IReadOnlyList<Tile> Tiles)> Carried(Entity entity,
        MultipurposePathfinding.PushPath push)
    {
        var grid = _world.RequiredMap.Grid;
        var pathfinding = _world.RequiredMap.Pathfinding;
        var body = BodyOf(entity);
        var carried = new List<(Entity, IReadOnlyList<Tile>)>();
        foreach (var other in body.OthersThan(entity))
            carried.Add((other, pathfinding.GetBodyMemberPoints(push.Points.ToList(), 
                EntityBody.MemberOf(other, entity)).Select(grid.GetTile).OfType<Tile>().ToList()));
        if (body.Dragged?.Owner is { } dragged && push.FollowerPoints.Count == push.Points.Count)
            carried.Add((dragged, push.FollowerPoints.Select(grid.GetTile).OfType<Tile>().ToList()));
        return carried;
    }

    /// <summary>
    /// The entity is pushed (<see cref="PlanPush"/>), spending nothing, as a move: carried by a unit of its body (itself
    /// if it is one) in parts with the body, dragging its follower (<see cref="Apply"/>), otherwise at once; the doodads
    /// it enters act on it, and the tiles it left are reported once the push is over. Whether something stopped it (not
    /// when it was destroyed on its way).
    /// </summary>
    public bool Push(Entity entity, Vector2Int direction, int length)
    {
        if (PlanPush(entity, direction, length) is not { } push)
            return false;

        if (push.Moved)
        {
            var points = push.Points.ToList();
            if (entity is Unit unit)
                MoveInParts(unit, points.Select(point => point.Id).ToList(), pushed: true);
            else if (BodyOf(entity).OthersThan(entity).OfType<Unit>().FirstOrDefault() is { } carrier)
                MoveInParts(carrier, _world.RequiredMap.Pathfinding
                    .GetBodyMemberPoints(points, EntityBody.MemberOf(carrier, entity))
                    .Select(point => point.Id).ToList(), pushed: true);
            else
                PushAtOnce(entity, push);
        }

        return push.Stopped && entity.Lifecycle.IsBeingDestroyed is false;
    }

    private void PushAtOnce(Entity entity, MultipurposePathfinding.PushPath push)
    {
        var grid = _world.RequiredMap.Grid;
        var tiles = push.Points.Select(grid.GetTile).OfType<Tile>().ToList();
        var collisions = _collisions();
        _world.RequiredMap.PushEntity(entity, tiles, _world.RequiredMapView);
        collisions.BeginMove();
        try
        {
            collisions.Pushed(entity, tiles);
        }
        finally
        {
            collisions.EndMove();
        }

        entity.ReportLeftTiles(tiles.Select(tile => grid.GetFootprint(tile, entity.Size)).ToList());
    }

    /// <summary>
    /// The source the entity follows by its tether (calculated for the source's pathfinding, not holding them in one
    /// body) and the leash's length; none when it isn't tethered so.
    /// </summary>
    private static (Entity Source, int Length)? LeashOf(Entity entity) => entity.Behaviours.OfType<Tether>()
        .Where(tether => tether.Follows && tether.HoldsInBody is false)
        .Select(tether => ((Entity, int)?)(tether.Source!, tether.Blueprint.MaximumLeashRange))
        .FirstOrDefault();

    private static MultipurposePathfinding.LowHighGroundConnector ConnectorOf(Entity entity) 
        => entity is Unit unit ? unit.Climbing : MultipurposePathfinding.LowHighGroundConnector.Default;

    /// <summary>
    /// A tether's own rules (calculated for its source's pathfinding; one that isn't has none): it doesn't take hold of
    /// an owner that already follows another source (it would be pulled two ways), and, starting farther apart than its
    /// leash, the one coming within it (<see cref="Data.Tether.Joining"/>) mustn't be held in a body of its own (it can't
    /// leave it) and must have somewhere to stand there (<see cref="Joining"/>).
    /// </summary>
    public ValidationResult CanTether(Data.Tether tether, Entity owner, Entity source)
    {
        if (tether.CalculatedForSourcePathfinding is false || owner.Equals(source))
            return ValidationResult.Valid;

        if (owner.Behaviours.OfType<Tether>().Any(each => each.Follows && source.Equals(each.Source) is false))
            return ValidationResult.Invalid("It already follows another.");

        var (to, result) = Joining(tether, owner, source);
        if (result.IsValid is false || to is null)
            return result;

        return BodyOf(Tether.Joining(tether, owner, source)).IsBody
            ? ValidationResult.Invalid("It can't leave the entities it stands with.")
            : ValidationResult.Valid;
    }

    /// <summary>
    /// The one coming within the leash of a tether between the owner and the source comes, when they stand farther
    /// apart (<see cref="Joining"/>), at once, spending nothing, as when pushed.
    /// </summary>
    public void JoinTether(Data.Tether tether, Entity owner, Entity source)
    {
        if (tether.CalculatedForSourcePathfinding && owner.Equals(source) is false
                                                  && Joining(tether, owner, source).To is { } to)
            Join(Tether.Joining(tether, owner, source), to);
    }

    private void Join(Entity joining, Tile to)
    {
        if (_world.RequiredMap.Grid.GetTileOf(joining) is not { Point: { } from } || to.Point is not { } point
            || from.Equals(point))
            return;

        if (joining is Unit unit)
            MoveInParts(unit, [from.Id, point.Id], pushed: true);
        else
            PushAtOnce(joining, new MultipurposePathfinding.PushPath([from, point], false, []));
    }

    /// <summary>
    /// Where a tether of the blueprint between the owner and its source brings the one coming
    /// (<see cref="Tether.Joining"/>), if they stand farther apart than its leash: within it, onto the position closest to
    /// where it stands (by its corner; on a tie, the lowest x, then y) where it can stand; on a leash
    /// holding them in one body, a position where one's footprint holds the other's, on the level of the other's tile
    /// there, what that body drags aside (it moves off when the body moves, as a cargo born on its hauler's tile does).
    /// None when they stand within it already; a refusal when it can't come anywhere, as a structure can't.
    /// </summary>
    public (Tile? To, ValidationResult Result) Joining(Data.Tether blueprint, Entity owner, Entity source)
    {
        var grid = _world.RequiredMap.Grid;
        var joining = Tether.Joining(blueprint, owner, source);
        var other = joining.Equals(owner) ? source : owner;
        var leash = blueprint.MaximumLeashRange;
        if (MultipurposePathfinding.Follower.FootprintDistance(joining.PrimaryPosition, joining.Size.X,
                other.PrimaryPosition, other.Size.X) <= leash)
            return (null, ValidationResult.Valid);
        if (joining.CountsAsStructure)
            return (null, ValidationResult.Invalid("A structure can't be moved within the tether's leash."));

        var inBody = Tether.HoldsInBodyBetween(blueprint, owner, source);
        var reach = leash + Math.Max(joining.Size.X, other.Size.X);
        var candidates = IterateVector2Int
            .Positions(other.PrimaryPosition - Vector2Int.One * reach, 
                other.PrimaryPosition + Vector2Int.One * (reach + 1))
            .Where(position => MultipurposePathfinding.Follower.FootprintDistance(position, joining.Size.X,
                other.PrimaryPosition, other.Size.X) <= leash)
            .Where(position => inBody is false || Holds(position, joining.Size.X, other.PrimaryPosition, other.Size.X)
                                              || Holds(other.PrimaryPosition, other.Size.X, position, joining.Size.X))
            .OrderBy(position => SquaredDistance(position, joining.PrimaryPosition))
            .ThenBy(position => position.X)
            .ThenBy(position => position.Y);
        foreach (var position in candidates)
        {
            var tile = inBody && Holds(other.PrimaryPosition, other.Size.X, position, 1)
                ? grid.GetTile(position, other.IsPointOnHighGround) ?? grid.GetHighestTile(position)
                : grid.GetHighestTile(position);
            if (tile?.Point is { } point && CanJoinOn(joining, other, inBody, point))
                return (tile, ValidationResult.Valid);
        }

        return (null, ValidationResult.Invalid("There is no place to stand within the tether's leash."));
    }

    private bool CanJoinOn(Entity joining, Entity other, bool inBody, MultipurposePathfinding.Point point)
    {
        var pathfinding = _world.RequiredMap.Pathfinding;
        var connector = ConnectorOf(joining);
        var team = joining.Player.Team;
        var size = joining.Size.X;
        if (inBody is false)
            return pathfinding.GetPointById(point.Id, connector, team, size).IsImpassable is false
                   && pathfinding.CanStandOn(point, connector, team, size, joining.InstanceId);

        var body = BodyOf(other);
        var others = body.Members
            .Select(member => EntityBody.MemberOf(member, joining)
                with { Offset = member.PrimaryPosition - point.Position })
            .ToList();
        return pathfinding.CanStandOn(point, connector, team, size,
            new MultipurposePathfinding.Body(joining.InstanceId, others),
            body.Dragged is { } dragged ? [dragged.Owner.InstanceId] : null);
    }

    private static int SquaredDistance(Vector2Int a, Vector2Int b)
        => (a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y);

    private static bool Holds(Vector2Int position, int size, Vector2Int heldPosition, int heldSize)
        => heldPosition.X >= position.X && heldPosition.Y >= position.Y
                                        && heldPosition.X + heldSize <= position.X + size
                                        && heldPosition.Y + heldSize <= position.Y + size;

    /// <summary>
    /// The path in parts (each starting where the one before ended): a part ends at each step where the unit or what it
    /// carries (its body's other members, what the body drags) enters a doodad acting on whoever enters it
    /// (<see cref="Collisions.ActingOnEntering"/>), and at the path's end.
    /// </summary>
    private List<List<int>> Parts(Unit unit, IReadOnlyList<int> path, Collisions collisions)
    {
        var map = _world.RequiredMap;
        var points = path
            .Select(id => map.Pathfinding.GetPointById(id, unit.Climbing, unit.Player.Team, unit.Size.X))
            .ToList();
        var body = BodyOf(unit);
        var pathfindingBody = body.For(unit);
        var carried = body.OthersThan(unit)
            .Select(other => (Entity: other, Points: map.Pathfinding.GetBodyMemberPoints(points, 
                EntityBody.MemberOf(other, unit))))
            .ToList();
        if (body.Dragged?.Owner is { } dragged && body.Follower(map.Grid) is { } follower)
            carried.Add((dragged, map.Pathfinding.GetFollowerPoints(points, unit.Size.X, follower, unit.Climbing,
                pathfindingBody)));

        IReadOnlySet<Doodad> ActingAt(int step)
        {
            var acting = collisions.ActingOnEntering(unit, map.Grid.GetDilated([points[step]], unit.Size.X).ToList())
                .ToHashSet();
            foreach (var (entity, entityPoints) in carried)
                if (entityPoints.Count == points.Count && map.Grid.GetTile(entityPoints[step]) is { } tile)
                    acting.UnionWith(collisions.ActingOnEntering(entity, map.Grid.GetFootprint(tile, entity.Size)));
            return acting;
        }

        var parts = new List<List<int>>();
        var start = 0;
        var before = ActingAt(0);
        for (var step = 1; step < path.Count; step++)
        {
            var now = ActingAt(step);
            if (step == path.Count - 1 || now.Except(before).Any())
            {
                parts.Add(path.Skip(start).Take(step - start + 1).ToList());
                start = step;
            }

            before = now;
        }

        return parts.Count > 0 ? parts : [path.ToList()];
    }

    private static void OnEntityAdded(Entity entity)
    {
        if (entity is Unit unit)
            unit.RestoreMovement();
    }
}
