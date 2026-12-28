using DijkstraMap;
using FluentAssertions;
using LowAgeCommon;
using MultipurposePathfinding;

namespace MultipurposePathfindingTests;

/// <summary>
/// A larger unit standing on both levels: where it keeps others from stopping (it occupies its point and the highest
/// point at each of its other positions, <see cref="PathfindingEntity.OccupiesFootprint"/>, as a mover's footprint
/// covers them), and that it moves on from there, also when a high ground went from under part of it. Each test draws
/// its scenario:
/// <code>
///   _ empty tile        / a step of a lone ascendable (high ground connecting to the low ground next to it)
///   o a wall's high ground (no path up of its own)          h the hole where a wall was
///   U … the standing 2x2 unit, drawn on each tile it covers (u where its point is)
///   * where a mover is asked to stop, or where the unit should be able to go
/// </code>
/// </summary>
public class FootprintTests
{
    private readonly Pathfinding _pathfinding = NewPathfinding(new Vector2Int(8, 8));
    private static readonly Team Mover = Team.Default;

    //   01234567
    // 2 ________
    // 3 _/u*____    the unit's point on the second step, its other tiles on the low ground
    // 4 __UU____
    // 5 ________
    [Theory]
    [InlineData(1, 3, 3, false)]
    [InlineData(1, 2, 4, false)]
    [InlineData(1, 3, 4, false)]
    [InlineData(2, 3, 3, false)]
    [InlineData(2, 3, 2, false)]
    [InlineData(1, 4, 3, true)]
    [InlineData(2, 4, 3, true)]
    public void ALargerUnitWithItsPointOnAStep_ShouldKeepOthersOffTheLowGroundOfItsOtherTiles(int moverSize, int x,
        int y, bool canStand)
    {
        Stairs(At(1, 3), At(2, 3));
        Unit(At(2, 3), size: 2, isOnHighGround: true);

        var point = _pathfinding.GetPointAt(At(x, y), false, moverSize)!;
        _pathfinding.CanStandOn(point, LowHighGroundConnector.Default, Mover, moverSize).Should().Be(canStand);
    }

    //   01234567
    // 2 ________
    // 3 _/u_____    nobody else stops on the step's high ground it stands on, its point
    // 4 __UU____
    [Fact]
    public void ALargerUnitWithItsPointOnAStep_ShouldKeepOthersOffItsPoint()
    {
        Stairs(At(1, 3), At(2, 3));
        Unit(At(2, 3), size: 2, isOnHighGround: true);

        var step = _pathfinding.GetPointAt(At(2, 3), true, 1)!;
        _pathfinding.CanStandOn(step, LowHighGroundConnector.Default, Mover, 1).Should().BeFalse();
        var otherStep = _pathfinding.GetPointAt(At(1, 3), true, 1)!;
        _pathfinding.CanStandOn(otherStep, LowHighGroundConnector.Default, Mover, 1).Should().BeTrue();
    }

    //   0123456789
    // 2 __________
    // 3 _hUoo*____    a 2x2 on four walls, the wall at its point (or the one below its point) gone; on along the walls
    // 4 _UUoo_____    (its point on either level), and down the stairs to the low ground
    // 5 ___//_____
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ALargerUnitLeftPartlyOverAHole_ShouldMoveOnAlongTheHighGround_AndDown(bool holeAtItsPoint)
    {
        var walls = new[] { At(1, 3), At(2, 3), At(3, 3), At(4, 3), At(1, 4), At(2, 4), At(3, 4), At(4, 4) }
            .ToDictionary(position => position, position => Wall(position));
        Stairs(At(3, 5));
        Stairs(At(4, 5));
        var hole = holeAtItsPoint ? At(1, 3) : At(1, 4);
        RemoveStructure(walls[hole]);
        Unit(At(1, 3), size: 2, isOnHighGround: holeAtItsPoint is false);

        var from = _pathfinding.GetPointAt(At(1, 3), holeAtItsPoint is false, 2)!;
        var reached = Available(from, 2);

        Contains(reached, At(3, 3), highGround: true).Should().BeTrue("on along the walls");
        Contains(reached, At(2, 3), highGround: true).Should().BeTrue("a step to the side, off the hole");
        reached.Should().Contain(point => point.IsLowGround && point.Position.Y >= 5, "down the stairs");
    }

    //   0123456789
    // 2 __________
    // 3 _u/______    a 2x2 left half on a lone step (its point on the step, or on the low ground below it), the other
    // 4 _UU______    half on the low ground: on to the low ground
    // 5 ____*____
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ALargerUnitHalfOnAStep_ShouldMoveOnToTheLowGround(bool pointOnTheStep)
    {
        Stairs(At(2, 3));
        var point = pointOnTheStep ? At(2, 3) : At(1, 3);
        Unit(point, size: 2, isOnHighGround: pointOnTheStep);

        var from = _pathfinding.GetPointAt(point, pointOnTheStep, 2)!;
        var reached = Available(from, 2);

        Contains(reached, At(4, 5)).Should().BeTrue("off the step, onto the low ground");
    }

    #region Helpers

    private List<Point> Available(Point from, int size)
    {
        _pathfinding.ClearCache();
        return _pathfinding.GetAvailablePoints(from.Position, 100f, from.IsHighGround, LowHighGroundConnector.Default,
            Mover, size).ToList();
    }

    private static bool Contains(IEnumerable<Point> points, Vector2Int at, bool highGround = false)
        => points.Any(point => point.Position.Equals(at) && point.IsHighGround == highGround);

    /// <summary>A 1x1 wall: high ground everybody walks, without a path up of its own.</summary>
    private Guid Wall(Vector2Int at)
    {
        var id = Guid.NewGuid();
        _pathfinding.AddOrUpdateEntity(new PathfindingEntity(id, at, Vector2Int.One, Mover, false,
            (point, _) => point.IsHighGround, (_, _, _) => false, (point, _) => point.IsHighGround));
        _pathfinding.AddHighGround(id, [at]);
        _pathfinding.UpdateAround(id);
        return id;
    }

    private void RemoveStructure(Guid id)
    {
        _pathfinding.RemoveEntity(id);
        _pathfinding.ClearCache();
    }

    private static Vector2Int At(int x, int y) => new(x, y);

    private static Pathfinding NewPathfinding(Vector2Int mapSize)
    {
        var pathfinding = new Pathfinding();
        var initialized = false;
        pathfinding.FinishedInitializing += () => initialized = true;
        pathfinding.Initialize(IterateVector2Int.Positions(mapSize).Select(position => (position, new Terrain(0))),
            new Configuration { MapSize = mapSize });
        while (initialized is false)
            pathfinding.IterateInitialization(0.01f);

        return pathfinding;
    }

    /// <summary>A unit of the mover's team: it passes it, nobody stops on it.</summary>
    private void Unit(Vector2Int at, int size, bool isOnHighGround)
    {
        var id = Guid.NewGuid();
        _pathfinding.AddOrUpdateEntity(new PathfindingEntity(id, at, Vector2Int.One * size, Mover, isOnHighGround,
            (_, _) => true, (_, _, _) => false, (_, _) => false) { OccupiesFootprint = true });
        _pathfinding.UpdateAround(id);
    }

    /// <summary>A lone ascendable structure whose every tile is a step (high ground connecting to the low ground next
    /// to it), with nothing to lead up to.</summary>
    private void Stairs(params Vector2Int[] steps)
    {
        var id = Guid.NewGuid();
        var lower = new Vector2Int(steps.Min(step => step.X), steps.Min(step => step.Y));
        var size = new Vector2Int(steps.Max(step => step.X), steps.Max(step => step.Y)) - lower + Vector2Int.One;
        _pathfinding.AddOrUpdateEntity(new PathfindingEntity(id, lower, size, Mover, false,
            (point, _) => OnStep(point), (_, to, _) => steps.Contains(to.Position), (point, _) => OnStep(point)));
        _pathfinding.AddAscendableHighGround(id, steps.Select(step => (IEnumerable<Vector2Int>)[step]).ToList());
        _pathfinding.AddHighGround(id, steps);
        _pathfinding.UpdateAround(id);
        return;

        bool OnStep(Point point) => point.IsHighGround && steps.Contains(point.Position);
    }

    #endregion
}
