using FluentAssertions;
using DijkstraMap;
using LowAgeCommon;
using MultipurposePathfinding;

namespace MultipurposePathfindingTests;

/// <summary>
/// A <see cref="Body"/>, searched and pushed: P (1x1, the first team), whose queries are made, and H (the second team, its
/// enemy), standing on the same tiles; neither lets the other pass on its own. Each test draws its scenario:
/// <code>
///   _ empty tile        ~ marsh (costs 2)     x a structure           r a reservation (everyone passes, nobody stops)
///   P the queried member   H the other member, drawn on each tile it covers (P drawn where it stands on H)
///   a an ally of P (an enemy of H)            e an enemy of P (an ally of H)
///   h a hauler P stands on (P's enemy)        F the hauler's follower (its cart: its ally, occupying space, leash 1)
///   * where P goes      1, 2, … P's path, step by step       &gt; (in the text) a push to the right
/// </code>
/// </summary>
public class BodyTests
{
    private static readonly Vector2Int MapSize = new(10, 10);
    private static readonly Team Queried = Team.Default;
    private static readonly Team Other = new(2);
    private static readonly Vector2Int[] Marsh = [At(4, 5), At(5, 5), At(5, 6)];
    private readonly Pathfinding _pathfinding = NewPathfinding();
    private const float AnyRange = 1000f;

    //   01234567
    // 2 _HH___HH    P stands on H's lower right tile; * where it goes, H around it, P keeping its spot
    // 3 _HP___H*
    [Fact]
    public void Body_ShouldMoveAsOne_EachMemberKeepingItsSpot()
    {
        var (body, member) = PAndH(At(2, 3), At(1, 2), 2);

        var path = Move(body, At(2, 3), At(7, 3));

        Positions(path).Should().Equal(At(2, 3), At(3, 3), At(4, 3), At(5, 3), At(6, 3), At(7, 3));
        Positions(_pathfinding.GetBodyMemberPoints(path, member)).Should()
            .Equal(At(1, 2), At(2, 2), At(3, 2), At(4, 2), At(5, 2), At(6, 2));
    }

    //   0123456
    // 3 xxxxxxx
    // 4 _P_b_*_    P and H on (1, 4); b blocks one of them: P's ally (H's enemy) or H's ally (P's enemy)
    // 5 xxxxxxx
    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void Body_ShouldPassOnlyWhereEveryMemberMayPass(int blockerTeam, bool queriedAlonePasses)
    {
        Corridor();
        var (body, _) = PAndH(At(1, 4), At(1, 4), 1);
        Unit(At(3, 4), blockerTeam);

        Contains(Available(At(1, 4), null), At(5, 4)).Should().Be(queriedAlonePasses, "alone, by its team");
        Contains(Available(At(1, 4), body), At(5, 4)).Should().BeFalse("the other member can't pass there");
    }

    //   0123456
    // 2 _HH_r__    r where H's tile would be with P on * (4, 3), not P's
    // 3 _HP_*__
    [Fact]
    public void Body_ShouldEndOnlyWhereEveryMemberCanStand()
    {
        var (body, _) = PAndH(At(2, 3), At(1, 2), 2);
        Reservation(At(4, 2));
        var target = LowGroundPoint(At(4, 3));

        Contains(Available(At(2, 3), body), At(4, 3)).Should().BeTrue("both may pass the reservation");
        _pathfinding.CanStandOn(target, LowHighGroundConnector.Default, Queried, 1).Should().BeTrue("P alone could");
        _pathfinding.CanStandOn(target, LowHighGroundConnector.Default, Queried, 1, body).Should()
            .BeFalse("H would stand on the reservation");
    }

    //   0123
    // 2 _HH_
    // 3 _HP_    where they stand
    [Fact]
    public void Body_ShouldNotBeKeptFromStanding_ByItsOwnMembers()
    {
        var (body, _) = PAndH(At(2, 3), At(1, 2), 2, out var queried);
        var point = LowGroundPoint(At(2, 3));

        _pathfinding.CanStandOn(point, LowHighGroundConnector.Default, Queried, 1, queried).Should()
            .BeFalse("alone, it can't stand on H");
        _pathfinding.CanStandOn(point, LowHighGroundConnector.Default, Queried, 1, body).Should().BeTrue();
    }

    //   0123456789
    // 2 _HH_______
    // 3 _HP_______    with ranges of 2, 3.5 and 6, the body reaches where a lone 2x2 entity of P's team reaches
    // 5 ____~~____
    // 6 _____~____
    [Theory]
    [InlineData(2f)]
    [InlineData(3.5f)]
    [InlineData(6f)]
    public void Body_ShouldCostWhatAnEntityOfItsSizeCosts(float range)
    {
        var (body, _) = PAndH(At(2, 3), At(1, 2), 2);
        var lone = NewPathfinding();

        var reached = Available(At(2, 3), body, range);
        var loneReached = lone.GetAvailablePoints(At(1, 2), range, false, LowHighGroundConnector.Default, Queried, 2)
            .Select(point => point.Position + Vector2Int.One).ToHashSet();

        Positions(reached).ToHashSet().Should().BeEquivalentTo(loneReached, "P stands a tile right and down of the corner");
    }

    //   0123456
    // 4 _Fh__*_    P on the hauler h; its cart F follows h, a tile behind
    [Fact]
    public void Body_ShouldDragTheFollowerOfAMember_ByItsFollow()
    {
        var (body, follower, _) = PonHaulerWithCart(At(2, 4), At(1, 4));

        var path = Move(body, At(2, 4), At(5, 4), follower);
        var followerPoints = _pathfinding.GetFollowerPoints(path, 1, follower, LowHighGroundConnector.Default, body);

        Positions(path).Should().Equal(At(2, 4), At(3, 4), At(4, 4), At(5, 4));
        Positions(followerPoints).Should().Equal(At(1, 4), At(2, 4), At(3, 4), At(4, 4));
    }

    //   01234
    // 3 _12__
    // 4 *Fh__    the hauler alone would pass its cart; P, its enemy, can't
    // 5 _____
    [Fact]
    public void Body_ShouldPassTheFollower_OnlyWhereEveryMemberMayPassIt()
    {
        var (body, follower, _) = PonHaulerWithCart(At(2, 4), At(1, 4));

        var path = Move(body, At(2, 4), At(0, 4), follower);

        path.Should().NotBeEmpty();
        Positions(path).Should().NotContain(At(1, 4));
    }

    //   0123456
    // 4 _Fh_*__    * on (4, 4): the cart dragged to (3, 4); never on the cart
    [Fact]
    public void Body_ShouldNotEndOnTheFollower_NorLeaveItWhereItCanNotStand()
    {
        var (body, follower, _) = PonHaulerWithCart(At(2, 4), At(1, 4));

        var available = Available(At(2, 4), body, follower: follower);

        Contains(available, At(1, 4)).Should().BeFalse("the cart stands there");
        Contains(available, At(4, 4)).Should().BeTrue();
    }

    //   0123456
    // 4 _Fh____    the cart F still on the hauler's tile (it moves off when the body does): with it ignored, P can stand
    //              there with the hauler
    [Fact]
    public void Body_ShouldStandWhereAMembersFollowerStands_WhenTheFollowerIsIgnored()
    {
        var (body, follower, _) = PonHaulerWithCart(At(2, 4), At(2, 4));
        var point = LowGroundPoint(At(2, 4));

        _pathfinding.CanStandOn(point, LowHighGroundConnector.Default, Queried, 1, body).Should()
            .BeFalse("nobody stops on the cart");
        _pathfinding.CanStandOn(point, LowHighGroundConnector.Default, Queried, 1, body, [follower.Id]).Should()
            .BeTrue();
    }

    //   012345
    // 4 __HH__
    // 5 __HP__    > whichever member is pushed, both go a tile right
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Push_ShouldMoveTheWholeBody_WhicheverMemberIsPushed(bool pushingP)
    {
        var p = Unit(At(3, 5), Queried);
        var h = Unit(At(2, 4), Other, 2);
        var asP = new BodyMember(p, At(1, 1), 1, Queried, LowHighGroundConnector.Default, Passage.None);
        var asH = new BodyMember(h, At(-1, -1), 2, Other, LowHighGroundConnector.Default, Passage.None);

        var push = pushingP
            ? Push(p, At(3, 5), Queried, 1, new Body(p, [asH]))
            : Push(h, At(2, 4), Other, 2, new Body(h, [asP]));
        var other = _pathfinding.GetBodyMemberPoints(push.Points.ToList(), pushingP ? asH : asP);

        push.Stopped.Should().BeFalse();
        Positions(pushingP ? push.Points : other).Should().Equal(At(3, 5), At(4, 5));
        Positions(pushingP ? other : push.Points).Should().Equal(At(2, 4), At(3, 4));
    }

    //   012345
    // 4 __HHa_
    // 5 __HP__    > P alone could take the step; H's tile would be on the ally
    [Fact]
    public void Push_ShouldStopTheBody_WhereAMemberCanNotStand()
    {
        var (body, _) = PAndH(At(3, 5), At(2, 4), 2, out var p);
        Unit(At(4, 4), Queried);

        Push(p, At(3, 5), Queried, 1).Stopped.Should().BeFalse();
        Push(p, At(3, 5), Queried, 1, body).Stopped.Should().BeTrue();
    }

    //   012345
    // 4 _FP*__    > P (the hauler's enemy) stands on the hauler its cart F follows: the cart follows the hauler
    [Fact]
    public void Push_ShouldDragTheFollowerOfAMemberOfTheBody()
    {
        var (body, follower, p) = PonHaulerWithCart(At(2, 4), At(1, 4));

        var push = Push(p, At(2, 4), Queried, 1, body, follower);

        Positions(push.Points).Should().Equal(At(2, 4), At(3, 4));
        Positions(push.FollowerPoints).Should().Equal(At(1, 4), At(2, 4));
    }

    #region Helpers

    private static Vector2Int At(int x, int y) => new(x, y);

    private static Pathfinding NewPathfinding()
    {
        var pathfinding = new Pathfinding();
        var config = new Configuration { MapSize = MapSize, MaxNumberOfTeams = 2 };
        var initialized = false;
        pathfinding.FinishedInitializing += () => initialized = true;
        pathfinding.Initialize(IterateVector2Int.Positions(MapSize)
            .Select(position => (position, new Terrain(Marsh.Contains(position) ? 2 : 0))), config);
        while (initialized is false)
            pathfinding.IterateInitialization(0.01f);

        return pathfinding;
    }

    private (Body Body, BodyMember Member) PAndH(Vector2Int pAt, Vector2Int hAt, int hSize)
        => PAndH(pAt, hAt, hSize, out _);

    private (Body Body, BodyMember Member) PAndH(Vector2Int pAt, Vector2Int hAt, int hSize, out Guid queried)
    {
        queried = Unit(pAt, Queried);
        var other = Unit(hAt, Other, hSize);
        var member = new BodyMember(other, hAt - pAt, hSize, Other, LowHighGroundConnector.Default, Passage.None);
        return (new Body(queried, [member]), member);
    }

    private (Body Body, Follower Follower, Guid Queried) PonHaulerWithCart(Vector2Int at, Vector2Int cartAt)
    {
        var queried = Unit(at, Queried);
        var hauler = Unit(at, Other);
        var cart = Unit(cartAt, Other);
        var body = new Body(queried, [new BodyMember(hauler, Vector2Int.Zero, 1, Other, LowHighGroundConnector.Default,
            Passage.None)]);
        var follower = new Follower(cart, hauler, LowGroundPoint(cartAt), 1, Other, 1, true);
        return (body, follower, queried);
    }

    /// <summary>A unit: its allies pass it, nobody stops on it.</summary>
    private Guid Unit(Vector2Int at, Team team, int size = 1)
    {
        var id = Guid.NewGuid();
        _pathfinding.AddOrUpdateEntity(new PathfindingEntity(id, at, Vector2Int.One * size, team, false,
            (_, forTeam) => team.IsAllyTo(forTeam), (_, _, _) => false, (_, _) => false));
        _pathfinding.UpdateAround(id);
        return id;
    }

    private void Reservation(Vector2Int at)
    {
        var id = Guid.NewGuid();
        _pathfinding.AddOrUpdateEntity(new PathfindingEntity(id, at, Vector2Int.One, Queried, false,
            (_, _) => true, (_, _, _) => false, (_, _) => false));
        _pathfinding.UpdateAround(id);
    }

    /// <summary>Structures along rows 3 and 5: nothing passes them.</summary>
    private void Corridor()
    {
        foreach (var y in new[] { 3, 5 })
        {
            var id = Guid.NewGuid();
            _pathfinding.AddOrUpdateEntity(new PathfindingEntity(id, At(0, y), new Vector2Int(7, 1), Queried, false,
                (_, _) => false, (_, _, _) => false, (_, _) => false));
            _pathfinding.UpdateAround(id);
        }
    }

    private List<Point> Available(Vector2Int from, Body? body, float range = AnyRange, Follower? follower = null)
    {
        _pathfinding.ClearCache();
        return _pathfinding.GetAvailablePoints(from, range, false, LowHighGroundConnector.Default, Queried, 1,
            follower: follower, body: body).ToList();
    }

    private List<Point> Move(Body body, Vector2Int from, Vector2Int to, Follower? follower = null)
    {
        Available(from, body, follower: follower);
        return _pathfinding.FindPath(LowGroundPoint(to), LowHighGroundConnector.Default, Queried, 1, follower,
            body: body).ToList();
    }

    private PushPath Push(Guid pushed, Vector2Int from, Team team, int size, Body? body = null,
        Follower? follower = null)
    {
        var point = _pathfinding.GetPointAt(from, false, size, LowHighGroundConnector.Default, team)!;
        return _pathfinding.GetPushPath(point, Vector2Int.Right, 1, LowHighGroundConnector.Default, team, size, pushed,
            follower, body: body);
    }

    private Point LowGroundPoint(Vector2Int at) => _pathfinding.GetPointAt(at, false, 1)!;

    private static Vector2Int[] Positions(IEnumerable<Point> points) => points.Select(x => x.Position).ToArray();

    private static bool Contains(IEnumerable<Point> points, Vector2Int at)
        => points.Any(point => point.Position.Equals(at) && point.IsLowGround);

    #endregion Helpers
}
