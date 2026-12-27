using DijkstraMap;
using FluentAssertions;
using LowAgeCommon;
using MultipurposePathfinding;

namespace MultipurposePathfindingTests;

/// <summary>
/// Where a larger unit standing on both levels keeps others from stopping: it occupies its point and the highest point
/// at each of its other positions (<see cref="PathfindingEntity.OccupiesFootprint"/>), as a mover's footprint covers
/// them. Each test draws its scenario:
/// <code>
///   _ empty tile        / a step of a lone ascendable (high ground connecting to the low ground next to it)
///   U … the standing 2x2 unit, drawn on each tile it covers (u where its point is, on the step's high ground)
///   * where a mover is asked to stop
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

    #region Helpers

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
