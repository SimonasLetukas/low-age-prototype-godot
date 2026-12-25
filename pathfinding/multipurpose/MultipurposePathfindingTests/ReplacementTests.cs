using FluentAssertions;
using DijkstraMap;
using LowAgeCommon;
using MultipurposePathfinding;

namespace MultipurposePathfindingTests;

/// <summary>
/// A unit taking another entity's place (a unit turning into another): whether R, of the queried team and its own size,
/// can stand where the replaced entity E stands, ignoring E only. Each test draws its scenario:
/// <code>
///   _ empty tile     E the replaced entity (the other team)     T a third entity     R where R would stand
/// </code>
/// </summary>
public class ReplacementTests
{
    private static readonly Vector2Int MapSize = new(8, 8);
    private static readonly Team Queried = Team.Default;
    private static readonly Team Other = new(2);
    private readonly Pathfinding _pathfinding = NewPathfinding();

    //   0123
    // 1 _E__    R (1x1, the queried team) on E's tile
    [Fact]
    public void AUnit_ShouldStandWhereTheEntityItReplacesStands_OnlyIgnoringIt()
    {
        var replaced = Unit(At(1, 1), Other);
        var point = _pathfinding.GetPointAt(At(1, 1), false, 1)!;

        _pathfinding.CanStandOn(point, LowHighGroundConnector.Default, Queried, 1, [replaced]).Should()
            .BeTrue("the replaced entity doesn't keep it from standing");
        _pathfinding.CanStandOn(point, LowHighGroundConnector.Default, Queried, 1).Should()
            .BeFalse("not ignoring it, an enemy stands there");
    }

    //   0123
    // 1 _RR_    R (2x2) with its primary tile on E's (1, 1)
    // 2 _RR_
    [Fact]
    public void ALargerUnit_ShouldStandWhereASmallerOneItReplacesStood_WhenTheRestIsFree()
    {
        var replaced = Unit(At(1, 1), Other);
        var point = _pathfinding.GetPointAt(At(1, 1), false, 2)!;

        _pathfinding.CanStandOn(point, LowHighGroundConnector.Default, Queried, 2, [replaced]).Should().BeTrue();
    }

    //   0123
    // 1 _E__    R (2x2) on E's (1, 1) would cover T on (2, 2)
    // 2 __T_
    [Fact]
    public void ALargerUnit_ShouldNotStandWhereItWouldCoverAThirdEntity()
    {
        var replaced = Unit(At(1, 1), Other);
        Unit(At(2, 2), Queried);
        var point = _pathfinding.GetPointAt(At(1, 1), false, 2)!;

        _pathfinding.CanStandOn(point, LowHighGroundConnector.Default, Queried, 2, [replaced]).Should()
            .BeFalse("only the replaced entity is ignored");
    }

    #region Helpers

    private static Vector2Int At(int x, int y) => new(x, y);

    private static Pathfinding NewPathfinding()
    {
        var pathfinding = new Pathfinding();
        var config = new Configuration { MapSize = MapSize, MaxNumberOfTeams = 2 };
        var initialized = false;
        pathfinding.FinishedInitializing += () => initialized = true;
        pathfinding.Initialize(IterateVector2Int.Positions(MapSize).Select(position => (position, new Terrain(0))),
            config);
        while (initialized is false)
            pathfinding.IterateInitialization(0.01f);

        return pathfinding;
    }

    private Guid Unit(Vector2Int at, Team team, int size = 1)
    {
        var id = Guid.NewGuid();
        _pathfinding.AddOrUpdateEntity(new PathfindingEntity(id, at, Vector2Int.One * size, team, false,
            (_, forTeam) => team.IsAllyTo(forTeam), (_, _, _) => false, (_, _) => false));
        _pathfinding.UpdateAround(id);
        return id;
    }

    #endregion Helpers
}
