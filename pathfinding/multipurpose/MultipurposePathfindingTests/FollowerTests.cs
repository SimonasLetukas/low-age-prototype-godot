using FluentAssertions;
using DijkstraMap;
using LowAgeCommon;
using MultipurposePathfinding;

namespace MultipurposePathfindingTests;

/// <summary>
/// A mover dragging its <see cref="Follower"/> (leash 1 unless a test says otherwise). Each test draws its scenario:
/// <code>
///   _ empty tile       M the mover          F its follower       a an ally of theirs
///   o high ground      / a one-step ascendable (connects the high ground next to it to the low ground)
///   1, 2, … the mover's path, step by step   * where the mover goes (along the path the search picks)
/// </code>
/// </summary>
public class FollowerTests
{
    private readonly Pathfinding _pathfinding = new();
    private const float AnyRange = 1000f;

    public FollowerTests()
    {
        var config = new Configuration
        {
            MapSize = new Vector2Int(10, 10),
            MaxNumberOfTeams = 2
        };
        var initialized = false;
        _pathfinding.FinishedInitializing += () => initialized = true;
        _pathfinding.Initialize(IterateVector2Int.Positions(config.MapSize)
            .Select(position => (position, new Terrain(0))), config);
        while (initialized is false)
        {
            _pathfinding.IterateInitialization(0.01f);
        }
    }

    //   0123456
    // 4 __4FM__
    // 5 __321__
    [Fact]
    public void Follower_ShouldStay_WhileTheMoverCirclesIt()
    {
        var follower = MoverAndFollower(new Vector2Int(4, 4), new Vector2Int(3, 4));
        var path = Path((4, 4), (4, 5), (3, 5), (2, 5), (2, 4));

        var followerPoints = _pathfinding.GetFollowerPoints(path, 1, follower, LowHighGroundConnector.Default,
            Team.Default);

        Positions(followerPoints).Should().Equal(Enumerable.Repeat(new Vector2Int(3, 4), 5));
    }

    //   0123456
    // 2 _FM__*_
    [Fact]
    public void Follower_ShouldMoveOntoThePointTheMoverLeft_WhenOutOfItsLeash()
    {
        var follower = MoverAndFollower(new Vector2Int(2, 2), new Vector2Int(1, 2));

        var (path, followerPoints) = Move(follower, new Vector2Int(2, 2), new Vector2Int(5, 2));

        Positions(path).Should().Equal(At(2, 2), At(3, 2), At(4, 2), At(5, 2));
        Positions(followerPoints).Should().Equal(At(1, 2), At(2, 2), At(3, 2), At(4, 2));
    }

    //   0123456
    // 2 _FM___*    leash 2
    [Fact]
    public void Follower_ShouldMoveEverySecondStep_WithALeashOf2()
    {
        var follower = MoverAndFollower(new Vector2Int(2, 2), new Vector2Int(1, 2), leash: 2);

        var (_, followerPoints) = Move(follower, new Vector2Int(2, 2), new Vector2Int(6, 2));

        Positions(followerPoints).Should().Equal(At(1, 2), At(1, 2), At(3, 2), At(3, 2), At(5, 2));
    }

    //   0123456
    // 2 __M___*    leash 0, F on M
    [Fact]
    public void Follower_ShouldMoveOntoTheMover_WithALeashOf0()
    {
        var follower = MoverAndFollower(new Vector2Int(2, 2), new Vector2Int(2, 2), leash: 0);

        var (path, followerPoints) = Move(follower, new Vector2Int(2, 2), new Vector2Int(6, 2));

        Positions(followerPoints).Should().Equal(Positions(path), "it ends on the mover too");
    }

    //   0123456
    // 5 _FM_a*_
    [Fact]
    public void Pathfinding_ShouldTakeAPathLeavingTheFollowerWhereItCanStand_WhereTheShortestDoesNot()
    {
        var follower = MoverAndFollower(new Vector2Int(2, 5), new Vector2Int(1, 5));
        Unit(new Vector2Int(4, 5));
        var target = LowGroundPoint(new Vector2Int(5, 5));

        Available(null, new Vector2Int(2, 5));
        var shortest = _pathfinding.FindPath(target, LowHighGroundConnector.Default, Team.Default, 1).ToList();
        var (path, followerPoints) = Move(follower, new Vector2Int(2, 5), new Vector2Int(5, 5));

        Positions(shortest)[^2].Should().Be(At(4, 5), "the shortest path passes the ally");
        path.Last().Should().Be(target);
        followerPoints.Last().Position.Should().NotBe(At(4, 5), "the follower can't stand on the ally");
        CanStandOnIgnoring(followerPoints.Last(), follower.Id, follower.SourceId).Should().BeTrue();
    }

    //   0123456789
    // 0 M_________
    // 1 F_________
    // 8 ________aa
    // 9 ________a*
    [Fact]
    public void Pathfinding_ShouldNotOfferAPoint_WhereEveryPathLeavesTheFollowerWhereItCantStand()
    {
        var follower = MoverAndFollower(new Vector2Int(0, 0), new Vector2Int(0, 1));
        Unit(new Vector2Int(8, 8));
        Unit(new Vector2Int(9, 8));
        Unit(new Vector2Int(8, 9));
        var corner = new Vector2Int(9, 9);

        Contains(Available(null, new Vector2Int(0, 0)), corner).Should().BeTrue("the mover passes its allies");
        Contains(Available(follower, new Vector2Int(0, 0)), corner).Should()
            .BeFalse("the follower would end on one of the allies");
        _pathfinding.FindPath(LowGroundPoint(corner), LowHighGroundConnector.Default, Team.Default, 1, follower)
            .Should().BeEmpty();
    }

    //   0123456
    // 4 __*FM__
    [Fact]
    public void Pathfinding_ShouldLetTheMoverPassItsFollower()
    {
        var follower = MoverAndFollower(new Vector2Int(4, 4), new Vector2Int(3, 4));

        var (path, _) = Move(follower, new Vector2Int(4, 4), new Vector2Int(2, 4));

        Positions(path).Should().Equal(At(4, 4), At(3, 4), At(2, 4));
    }

    //   0123456
    // 4 ___*M__    * on F
    [Fact]
    public void Pathfinding_ShouldNotLetTheMoverStopOnItsFollower()
    {
        var follower = MoverAndFollower(new Vector2Int(4, 4), new Vector2Int(3, 4));

        var withinAStep = Available(follower, new Vector2Int(4, 4), range: 1.5f);

        Contains(withinAStep, At(3, 4)).Should().BeFalse("the follower would stay there");
        Contains(withinAStep, At(5, 4)).Should().BeTrue();
    }

    //   0123456
    // 4 ___*M__    * on F, dragged off it first, e.g. M to (5, 4) (F to (4, 4)), (4, 3), (3, 4)
    [Fact]
    public void Pathfinding_ShouldLetTheMoverStopWhereItsFollowerStood_OnceItDraggedItOff()
    {
        var follower = MoverAndFollower(new Vector2Int(4, 4), new Vector2Int(3, 4));

        var (path, followerPoints) = Move(follower, new Vector2Int(4, 4), new Vector2Int(3, 4));

        path.Last().Position.Should().Be(At(3, 4));
        followerPoints.Last().Position.Should().NotBe(At(3, 4));
        CanStandOnIgnoring(LowGroundPoint(At(3, 4)), follower.SourceId).Should()
            .BeFalse("the follower stands there before the move");
        CanStandOnIgnoring(LowGroundPoint(At(3, 4)), follower.SourceId, follower.Id).Should()
            .BeTrue("not once it is dragged off");
    }

    //   0123456
    // 3 _o*/_MF    * on the high ground
    [Fact]
    public void Follower_ShouldFollowUpAStep()
    {
        Structure(new Vector2Int(1, 3), new Vector2Int(2, 1), [new Vector2Int(1, 3), new Vector2Int(2, 3)]);
        Structure(new Vector2Int(3, 3), Vector2Int.One, [new Vector2Int(3, 3)], ascendable: true);
        var follower = MoverAndFollower(new Vector2Int(5, 3), new Vector2Int(6, 3));

        var (path, followerPoints) = Move(follower, new Vector2Int(5, 3), new Vector2Int(2, 3), toHighGround: true);

        Positions(path).Should().Equal(At(5, 3), At(4, 3), At(3, 3), At(2, 3));
        followerPoints.Last().Position.Should().Be(At(3, 3));
        followerPoints.Last().IsHighGround.Should().BeTrue("it ends on the step");
    }

    //   0123456
    // 4 ___FM*_    M and * on the high ground o at (4, 4) and (5, 4), without a way up; F cut off below
    [Fact]
    public void Follower_ShouldJumpUp_WhenCutOffOnTheLowGround()
    {
        Structure(new Vector2Int(4, 4), new Vector2Int(2, 1), [new Vector2Int(4, 4), new Vector2Int(5, 4)]);
        var follower = MoverAndFollower(new Vector2Int(4, 4), new Vector2Int(3, 4), moverOnHighGround: true);

        var (path, followerPoints) = Move(follower, new Vector2Int(4, 4), new Vector2Int(5, 4),
            fromHighGround: true, toHighGround: true);

        Levels(path).Should().Equal((At(4, 4), true), (At(5, 4), true));
        Levels(followerPoints).Should().Equal((At(3, 4), false), (At(4, 4), true));
    }

    //   0123456
    // 4 ____FM*    F on a lone high ground o at (4, 4), without a way down
    [Fact]
    public void Follower_ShouldJumpDown_WhenCutOffOnTheHighGround()
    {
        Structure(new Vector2Int(4, 4), Vector2Int.One, [new Vector2Int(4, 4)]);
        var follower = MoverAndFollower(new Vector2Int(5, 4), new Vector2Int(4, 4), followerOnHighGround: true);

        var (path, followerPoints) = Move(follower, new Vector2Int(5, 4), new Vector2Int(6, 4));

        Levels(path).Should().Equal((At(5, 4), false), (At(6, 4), false));
        Levels(followerPoints).Should().Equal((At(4, 4), true), (At(5, 4), false));
    }

    //   0123456
    // 4 ___FM__    within ranges of 1, 2.5 and 4
    [Theory]
    [InlineData(1f)]
    [InlineData(2.5f)]
    [InlineData(4f)]
    public void Pathfinding_ShouldOfferTheSamePointsWithAFollower_WhereItCanAlwaysStand(float range)
    {
        var follower = MoverAndFollower(new Vector2Int(4, 4), new Vector2Int(3, 4));

        var withoutFollower = Available(null, new Vector2Int(4, 4), range);
        var withFollower = Available(follower, new Vector2Int(4, 4), range);

        withFollower.Where(point => point.Position != At(3, 4)).Select(point => point.Id).Should()
            .BeEquivalentTo(withoutFollower.Where(point => point.Position != At(3, 4)).Select(point => point.Id),
                "only the follower's own point depends on where it ends");
    }

    //   0123456
    // 2 _FM__*_    searched with leash 1, a temporary search with leash 2
    [Fact]
    public void FindPath_ShouldFindNothing_ForAFollowerTheLastSearchWasNotFor()
    {
        var follower = MoverAndFollower(new Vector2Int(2, 2), new Vector2Int(1, 2));
        var target = LowGroundPoint(new Vector2Int(5, 2));
        Available(follower, new Vector2Int(2, 2));

        _pathfinding.GetAvailablePoints(new Vector2Int(2, 2), AnyRange, false, LowHighGroundConnector.Default,
            Team.Default, 1, true, follower with { Leash = 2 });

        _pathfinding.FindPath(target, LowHighGroundConnector.Default, Team.Default, 1, follower).Should()
            .NotBeEmpty("a temporary search doesn't replace the last one");
        _pathfinding.FindPath(target, LowHighGroundConnector.Default, Team.Default, 1, follower with { Leash = 2 })
            .Should().BeEmpty();
    }

    #region Helpers

    private static Vector2Int At(int x, int y) => new(x, y);

    private Follower MoverAndFollower(Vector2Int moverAt, Vector2Int followerAt, int leash = 1,
        bool moverOnHighGround = false, bool followerOnHighGround = false)
    {
        var mover = Unit(moverAt, moverOnHighGround);
        var follower = Unit(followerAt, followerOnHighGround);
        return new Follower(follower, mover, _pathfinding.GetPointAt(followerAt, followerOnHighGround, 1)!, 1, leash);
    }

    /// <summary>A 1x1 unit of the first team: its allies pass it, nobody stops on it.</summary>
    private Guid Unit(Vector2Int at, bool isOnHighGround = false)
    {
        var id = Guid.NewGuid();
        _pathfinding.AddOrUpdateEntity(new PathfindingEntity(id, at, Vector2Int.One, Team.Default, isOnHighGround,
            (_, team) => Team.Default.IsAllyTo(team), (_, _, _) => false, (_, _) => false));
        _pathfinding.UpdateAround(id);
        return id;
    }

    /// <summary>
    /// A structure of the first team: nothing passes its low ground, everybody walks its high ground; an ascendable one
    /// connects its high ground to the low ground next to it for its allies.
    /// </summary>
    private void Structure(Vector2Int at, Vector2Int size, Vector2Int[] highGround, bool ascendable = false)
    {
        var id = Guid.NewGuid();
        var upperBounds = at + size;
        _pathfinding.AddOrUpdateEntity(new PathfindingEntity(id, at, size, Team.Default, false,
            (point, _) => OnHighGround(point) || point.Position.IsInBoundsOf(at, upperBounds) is false,
            (from, to, team) => ascendable && highGround.Contains(to.Position)
                                           && (from.IsHighGround || Team.Default.IsAllyTo(team)),
            (point, _) => OnHighGround(point) || point.Position.IsInBoundsOf(at, upperBounds) is false));
        if (ascendable)
            _pathfinding.AddAscendableHighGround(id, [highGround]);
        _pathfinding.AddHighGround(id, highGround);
        _pathfinding.UpdateAround(id);
        return;

        bool OnHighGround(Point point) => point.IsHighGround && highGround.Contains(point.Position);
    }

    private List<Point> Available(Follower? follower, Vector2Int from, float range = AnyRange)
        => Available(follower, from, false, range);

    private List<Point> Available(Follower? follower, Vector2Int from, bool fromHighGround, float range = AnyRange)
    {
        _pathfinding.ClearCache();
        return _pathfinding.GetAvailablePoints(from, range, fromHighGround, LowHighGroundConnector.Default,
            Team.Default, 1, follower: follower).ToList();
    }

    private (List<Point> Path, IList<Point> FollowerPoints) Move(Follower follower, Vector2Int from, Vector2Int to,
        bool fromHighGround = false, bool toHighGround = false)
    {
        Available(follower, from, fromHighGround);
        var path = _pathfinding.FindPath(_pathfinding.GetPointAt(to, toHighGround, 1)!,
            LowHighGroundConnector.Default, Team.Default, 1, follower).ToList();
        return (path, _pathfinding.GetFollowerPoints(path, 1, follower, LowHighGroundConnector.Default,
            Team.Default));
    }

    private List<Point> Path(params (int X, int Y)[] positions)
        => positions.Select(position => LowGroundPoint(At(position.X, position.Y))).ToList();

    private Point LowGroundPoint(Vector2Int at) => _pathfinding.GetPointAt(at, false, 1)!;

    private bool CanStandOnIgnoring(Point point, params Guid[] ignored)
        => _pathfinding.CanStandOn(point, LowHighGroundConnector.Default, Team.Default, 1, ignored);

    private static Vector2Int[] Positions(IEnumerable<Point> points) => points.Select(x => x.Position).ToArray();

    private static (Vector2Int, bool)[] Levels(IEnumerable<Point> points)
        => points.Select(x => (x.Position, x.IsHighGround)).ToArray();

    private static bool Contains(IEnumerable<Point> points, Vector2Int at)
        => points.Any(point => point.Position.Equals(at) && point.IsLowGround);

    #endregion Helpers
}
