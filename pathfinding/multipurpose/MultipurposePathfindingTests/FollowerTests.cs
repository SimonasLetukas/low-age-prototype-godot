using FluentAssertions;
using DijkstraMap;
using LowAgeCommon;
using MultipurposePathfinding;

namespace MultipurposePathfindingTests;

/// <summary>
/// A mover dragging its <see cref="Follower"/>: an ally of the mover that occupies space, on a leash of 1, unless a
/// test says otherwise. Each test draws its scenario:
/// <code>
///   _ empty tile       M the mover          F its follower       a an ally of theirs     e an enemy of theirs
///   x a structure      o high ground        / a one-step ascendable (connects the high ground next to it)
///   1, 2, … the mover's path, step by step   * where the mover goes (along the path the search picks)
///   MM, FF … a larger mover or follower, drawn on each tile it covers
/// </code>
/// </summary>
public class FollowerTests
{
    private readonly Pathfinding _pathfinding = new();
    private const float AnyRange = 1000f;
    private static readonly Team Enemies = new(2);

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
        var follower = MoverAndFollower(At(4, 4), At(3, 4));
        var path = Path((4, 4), (4, 5), (3, 5), (2, 5), (2, 4));

        var followerPoints = _pathfinding.GetFollowerPoints(path, 1, follower, LowHighGroundConnector.Default);

        Positions(followerPoints).Should().Equal(Enumerable.Repeat(At(3, 4), 5));
    }

    //   0123456
    // 2 _FM__*_
    [Fact]
    public void Follower_ShouldMoveOntoThePointTheMoverLeft_WhenOutOfItsLeash()
    {
        var follower = MoverAndFollower(At(2, 2), At(1, 2));

        var (path, followerPoints) = Move(follower, At(2, 2), At(5, 2));

        Positions(path).Should().Equal(At(2, 2), At(3, 2), At(4, 2), At(5, 2));
        Positions(followerPoints).Should().Equal(At(1, 2), At(2, 2), At(3, 2), At(4, 2));
    }

    //   0123456
    // 2 _FM___*    leash 2: F stays two points behind M
    [Fact]
    public void Follower_ShouldTrailAtTheLengthOfItsLeash()
    {
        var follower = MoverAndFollower(At(2, 2), At(1, 2), leash: 2);

        var (_, followerPoints) = Move(follower, At(2, 2), At(6, 2));

        Positions(followerPoints).Should().Equal(At(1, 2), At(1, 2), At(2, 2), At(3, 2), At(4, 2));
    }

    //   0123456
    // 2 __M___*    leash 0, F on M (it doesn't occupy space)
    [Fact]
    public void Follower_ShouldMoveOntoTheMover_WithALeashOf0()
    {
        var follower = MoverAndFollower(At(2, 2), At(2, 2), leash: 0, occupiesSpace: false);

        var (path, followerPoints) = Move(follower, At(2, 2), At(6, 2));

        path.Should().HaveCount(5);
        Positions(followerPoints).Should().Equal(Positions(path), "it ends on the mover too");
    }

    //   0123456
    // 5 _FM_a*_
    // 6 ____a__
    [Fact]
    public void Pathfinding_ShouldTakeAPathLeavingTheFollowerWhereItCanStand_WhereTheShortestDoesNot()
    {
        var follower = MoverAndFollower(At(2, 5), At(1, 5));
        Unit(At(4, 5));
        Unit(At(4, 6));
        var target = LowGroundPoint(At(5, 5));

        Available(null, At(2, 5));
        var shortest = _pathfinding.FindPath(target, LowHighGroundConnector.Default, Team.Default, 1).ToList();
        var (path, followerPoints) = Move(follower, At(2, 5), At(5, 5));

        Positions(shortest)[^2].Should().Be(At(4, 5), "the shortest path passes the ally, where the follower would end");
        Positions(path)[^2].Should().Be(At(4, 4), "the only neighbour of (5, 5) it reaches as cheaply and can stand on");
        followerPoints.Last().Position.Should().Be(At(4, 4));
    }

    //   0123456789
    // 0 M_________
    // 1 F_________
    // 8 ________aa
    // 9 ________a*
    [Fact]
    public void Pathfinding_ShouldNotOfferAPoint_WhereEveryPathLeavesAnOccupyingFollowerWhereItCantStand()
    {
        var follower = MoverAndFollower(At(0, 0), At(0, 1));
        Unit(At(8, 8));
        Unit(At(9, 8));
        Unit(At(8, 9));
        var corner = At(9, 9);

        Contains(Available(null, At(0, 0)), corner).Should().BeTrue("the mover passes its allies");
        Contains(Available(follower, At(0, 0)), corner).Should()
            .BeFalse("the follower would end on one of the allies");
        _pathfinding.FindPath(LowGroundPoint(corner), LowHighGroundConnector.Default, Team.Default, 1, follower)
            .Should().BeEmpty();
    }

    //   0123456789
    // 0 M_________
    // 1 F_________    F doesn't occupy space
    // 8 ________aa
    // 9 ________a*
    [Fact]
    public void Pathfinding_ShouldLetAFollowerWhichDoesNotOccupySpaceEndWhereOthersStand()
    {
        var follower = MoverAndFollower(At(0, 0), At(0, 1), occupiesSpace: false);
        Unit(At(8, 8));
        Unit(At(9, 8));
        Unit(At(8, 9));

        var (path, followerPoints) = Move(follower, At(0, 0), At(9, 9));

        path.Last().Position.Should().Be(At(9, 9));
        Positions(followerPoints).Last().Should().BeOneOf(At(8, 8), At(9, 8), At(8, 9));
    }

    //   0123456
    // 4 __*FM__
    [Fact]
    public void Pathfinding_ShouldLetTheMoverPassItsFollower_OfItsTeam()
    {
        var follower = MoverAndFollower(At(4, 4), At(3, 4));

        var (path, _) = Move(follower, At(4, 4), At(2, 4));

        Positions(path).Should().Equal(At(4, 4), At(3, 4), At(2, 4));
    }

    //   0123456
    // 4 __*FM__    F of another team
    [Fact]
    public void Pathfinding_ShouldNotLetTheMoverPassItsFollower_OfAnotherTeam()
    {
        var follower = MoverAndFollower(At(4, 4), At(3, 4), followerTeam: Enemies);

        var (path, _) = Move(follower, At(4, 4), At(2, 4));

        path.Should().NotBeEmpty();
        Positions(path).Should().NotContain(At(3, 4));
    }

    //   0123456
    // 4 ___*M__    * on F, which occupies space
    [Fact]
    public void Pathfinding_ShouldNotOfferTheFollowersPoint_WhenItOccupiesSpace()
    {
        var follower = MoverAndFollower(At(4, 4), At(3, 4));

        var available = Available(follower, At(4, 4));

        Contains(available, At(3, 4)).Should().BeFalse("not even by dragging the follower off it first");
        Contains(available, At(2, 4)).Should().BeTrue();
    }

    //   0123456
    // 4 ___*M__    * on F, which doesn't occupy space
    [Fact]
    public void Pathfinding_ShouldLetTheMoverStopOnItsFollower_WhenItDoesNotOccupySpace()
    {
        var follower = MoverAndFollower(At(4, 4), At(3, 4), occupiesSpace: false);

        var (path, followerPoints) = Move(follower, At(4, 4), At(3, 4));

        Positions(path).Should().Equal(At(4, 4), At(3, 4));
        Positions(followerPoints).Should().Equal(new[] { At(3, 4), At(3, 4) }, "within its leash, it stays");
    }

    //   0123456
    // 3 _o*/_MF    * on the high ground
    [Fact]
    public void Follower_ShouldFollowUpAStep()
    {
        Structure(At(1, 3), new Vector2Int(2, 1), [At(1, 3), At(2, 3)]);
        Structure(At(3, 3), Vector2Int.One, [At(3, 3)], ascendable: true);
        var follower = MoverAndFollower(At(5, 3), At(6, 3));

        var (path, followerPoints) = Move(follower, At(5, 3), At(2, 3), toHighGround: true);

        Positions(path).Should().Equal(At(5, 3), At(4, 3), At(3, 3), At(2, 3));
        Levels(followerPoints).Last().Should().Be((At(3, 3), true), "it ends on the step");
    }

    //   0123456
    // 4 ___FM*_    M and * on the high ground o at (4, 4) and (5, 4), without a way up; F cut off below
    [Fact]
    public void Follower_ShouldJumpUp_WhenCutOffOnTheLowGround()
    {
        Structure(At(4, 4), new Vector2Int(2, 1), [At(4, 4), At(5, 4)]);
        var follower = MoverAndFollower(At(4, 4), At(3, 4), moverOnHighGround: true);

        var (path, followerPoints) = Move(follower, At(4, 4), At(5, 4), fromHighGround: true, toHighGround: true);

        Levels(path).Should().Equal((At(4, 4), true), (At(5, 4), true));
        Levels(followerPoints).Should().Equal((At(3, 4), false), (At(4, 4), true));
    }

    //   0123456
    // 4 ____FM*    F on a lone high ground o at (4, 4), without a way down
    [Fact]
    public void Follower_ShouldJumpDown_WhenCutOffOnTheHighGround()
    {
        Structure(At(4, 4), Vector2Int.One, [At(4, 4)]);
        var follower = MoverAndFollower(At(5, 4), At(4, 4), followerOnHighGround: true);

        var (path, followerPoints) = Move(follower, At(5, 4), At(6, 4));

        Levels(path).Should().Equal((At(5, 4), false), (At(6, 4), false));
        Levels(followerPoints).Should().Equal((At(4, 4), true), (At(5, 4), false));
    }

    //   0123456
    // 2 _FFM__*
    // 3 _FF____    a 2x2 follower
    [Fact]
    public void Follower_ShouldTrail_WhenLargerThanTheMover()
    {
        var follower = MoverAndFollower(At(3, 2), At(1, 2), followerSize: 2);

        var (path, followerPoints) = Move(follower, At(3, 2), At(6, 2));

        Positions(path).Should().Equal(At(3, 2), At(4, 2), At(5, 2), At(6, 2));
        Positions(followerPoints).Should().Equal(new[] { At(1, 2), At(2, 2), At(3, 2), At(4, 2) },
            "its footprint ends next to the mover, never on it");
    }

    //   0123456
    // 2 _FMM__*
    // 3 __MM___    a 2x2 mover
    [Fact]
    public void Follower_ShouldTrail_WhenSmallerThanTheMover()
    {
        var follower = MoverAndFollower(At(2, 2), At(1, 2), moverSize: 2);

        var (path, followerPoints) = Move(follower, At(2, 2), At(5, 2), moverSize: 2);

        Positions(path).Should().Equal(At(2, 2), At(3, 2), At(4, 2), At(5, 2));
        Positions(followerPoints).Should().Equal(At(1, 2), At(2, 2), At(3, 2), At(4, 2));
    }

    //   0123456789
    // 4 ___xxxxxx_
    // 5 FFM___*___    a corridor a 1x1 follower fits in, a 2x2 one doesn't, whether it occupies space or not
    // 6 FF_xxxxxx_
    [Theory]
    [InlineData(1, true, true)]
    [InlineData(1, false, true)]
    [InlineData(2, true, false)]
    [InlineData(2, false, false)]
    public void Pathfinding_ShouldOfferAPoint_OnlyWhereTheFollowerFits(int followerSize, bool occupiesSpace,
        bool expectedOffered)
    {
        Structure(At(3, 4), new Vector2Int(6, 1), []);
        Structure(At(3, 6), new Vector2Int(6, 1), []);
        var follower = MoverAndFollower(At(2, 5), followerSize == 1 ? At(1, 5) : At(0, 5),
            followerSize: followerSize, occupiesSpace: occupiesSpace);

        Contains(Available(follower, At(2, 5)), At(6, 5)).Should().Be(expectedOffered);
    }

    //   0123456
    // 4 ___FM__    within ranges of 1, 2.5 and 4
    [Theory]
    [InlineData(1f)]
    [InlineData(2.5f)]
    [InlineData(4f)]
    public void Pathfinding_ShouldOfferTheSamePointsWithAFollower_WhereItCanAlwaysStand(float range)
    {
        var follower = MoverAndFollower(At(4, 4), At(3, 4));

        var withoutFollower = Available(null, At(4, 4), range: range);
        var withFollower = Available(follower, At(4, 4), range: range);

        withFollower.Select(point => point.Id).Should()
            .BeEquivalentTo(withoutFollower.Where(point => point.Position != At(3, 4)).Select(point => point.Id),
                "the follower occupies its own point");
    }

    //   0123456
    // 2 _FM__*_    searched with leash 1, a temporary search with leash 2
    [Fact]
    public void FindPath_ShouldFindNothing_ForAFollowerTheLastSearchWasNotFor()
    {
        var follower = MoverAndFollower(At(2, 2), At(1, 2));
        var target = LowGroundPoint(At(5, 2));
        Available(follower, At(2, 2));

        _pathfinding.GetAvailablePoints(At(2, 2), AnyRange, false, LowHighGroundConnector.Default,
            Team.Default, 1, true, follower with { Leash = 2 });

        _pathfinding.FindPath(target, LowHighGroundConnector.Default, Team.Default, 1, follower).Should()
            .NotBeEmpty("a temporary search doesn't replace the last one");
        _pathfinding.FindPath(target, LowHighGroundConnector.Default, Team.Default, 1, follower with { Leash = 2 })
            .Should().BeEmpty();
    }

    #region Helpers

    private static Vector2Int At(int x, int y) => new(x, y);

    private Follower MoverAndFollower(Vector2Int moverAt, Vector2Int followerAt, int leash = 1,
        bool occupiesSpace = true, Team? followerTeam = null, int moverSize = 1, int followerSize = 1,
        bool moverOnHighGround = false, bool followerOnHighGround = false)
    {
        var team = followerTeam ?? Team.Default;
        var mover = Unit(moverAt, Team.Default, moverSize, moverOnHighGround);
        var follower = Unit(followerAt, team, followerSize, followerOnHighGround);
        var point = _pathfinding.GetPointAt(followerAt, followerOnHighGround, followerSize, team: team)!;
        return new Follower(follower, mover, point, followerSize, team, leash, occupiesSpace);
    }

    /// <summary>A unit: its allies pass it, nobody stops on it.</summary>
    private Guid Unit(Vector2Int at, Team? team = null, int size = 1, bool isOnHighGround = false)
    {
        var id = Guid.NewGuid();
        var unitTeam = team ?? Team.Default;
        _pathfinding.AddOrUpdateEntity(new PathfindingEntity(id, at, Vector2Int.One * size, unitTeam, isOnHighGround,
            (_, forTeam) => unitTeam.IsAllyTo(forTeam), (_, _, _) => false, (_, _) => false));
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
        if (highGround.Length > 0)
            _pathfinding.AddHighGround(id, highGround);
        _pathfinding.UpdateAround(id);
        return;

        bool OnHighGround(Point point) => point.IsHighGround && highGround.Contains(point.Position);
    }

    private List<Point> Available(Follower? follower, Vector2Int from, bool fromHighGround = false,
        float range = AnyRange, int moverSize = 1)
    {
        _pathfinding.ClearCache();
        return _pathfinding.GetAvailablePoints(from, range, fromHighGround, LowHighGroundConnector.Default,
            Team.Default, moverSize, follower: follower).ToList();
    }

    private (List<Point> Path, IList<Point> FollowerPoints) Move(Follower follower, Vector2Int from, Vector2Int to,
        bool fromHighGround = false, bool toHighGround = false, int moverSize = 1)
    {
        Available(follower, from, fromHighGround, moverSize: moverSize);
        var path = _pathfinding.FindPath(_pathfinding.GetPointAt(to, toHighGround, moverSize)!,
            LowHighGroundConnector.Default, Team.Default, moverSize, follower).ToList();
        return (path, _pathfinding.GetFollowerPoints(path, moverSize, follower, LowHighGroundConnector.Default));
    }

    private List<Point> Path(params (int X, int Y)[] positions)
        => positions.Select(position => LowGroundPoint(At(position.X, position.Y))).ToList();

    private Point LowGroundPoint(Vector2Int at) => _pathfinding.GetPointAt(at, false, 1)!;

    private static Vector2Int[] Positions(IEnumerable<Point> points) => points.Select(x => x.Position).ToArray();

    private static (Vector2Int, bool)[] Levels(IEnumerable<Point> points)
        => points.Select(x => (x.Position, x.IsHighGround)).ToArray();

    private static bool Contains(IEnumerable<Point> points, Vector2Int at)
        => points.Any(point => point.Position.Equals(at) && point.IsLowGround);

    #endregion Helpers
}
