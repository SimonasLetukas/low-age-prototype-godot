using FluentAssertions;
using DijkstraMap;
using LowAgeCommon;
using MultipurposePathfinding;

namespace MultipurposePathfindingTests;

/// <summary>
/// An entity pushed (<see cref="IPathfinding.GetPushPath"/>): a unit of the first team, pushed one step unless a test
/// says otherwise. Each test draws its scenario:
/// <code>
///   _ empty tile        P the pushed entity      * where the push leaves it      a an ally of it     e an enemy of it
///   x a structure       w its walkable area      o high ground                   / a one-step ascendable
///   ^ a mountain        r a reservation          F the pushed entity's follower  S the source it is tethered to
///   PP, FF … a larger entity, drawn on each tile it covers; &gt; &lt; v ^ (in the text) the push's direction
/// </code>
/// </summary>
public class PushTests
{
    private readonly Pathfinding _pathfinding = new();
    private static readonly Team Enemies = new(2);
    private static readonly LowHighGroundConnector Climber = new(int.MaxValue, 1);
    private static readonly Vector2Int Right = new(1, 0);
    private static readonly Vector2Int Left = new(-1, 0);
    private static readonly Vector2Int[] Mountains = [new(5, 8)];

    public PushTests()
    {
        var config = new Configuration
        {
            MapSize = new Vector2Int(10, 10),
            MaxNumberOfTeams = 2,
            SupportedConnectors = [LowHighGroundConnector.Default, Climber]
        };
        var initialized = false;
        _pathfinding.FinishedInitializing += () => initialized = true;
        _pathfinding.Initialize(IterateVector2Int.Positions(config.MapSize)
            .Select(position => (position, new Terrain(Mountains.Contains(position) ? 1 : 0))), config);
        while (initialized is false)
        {
            _pathfinding.IterateInitialization(0.01f);
        }
    }

    //   0123456
    // 3 ___***_
    // 4 ___*P*_    pushed towards each of its eight neighbours
    // 5 ___***_
    [Theory]
    [InlineData(1, 0)]
    [InlineData(-1, 0)]
    [InlineData(0, 1)]
    [InlineData(0, -1)]
    [InlineData(1, 1)]
    [InlineData(-1, 1)]
    [InlineData(1, -1)]
    [InlineData(-1, -1)]
    public void Push_ShouldMoveTheEntityOneStep_InEachDirection(int x, int y)
    {
        var pushed = Unit(At(4, 4));

        var push = Push(pushed, At(4, 4), new Vector2Int(x, y));

        Positions(push.Points).Should().Equal(At(4, 4), At(4 + x, 4 + y));
        push.Stopped.Should().BeFalse();
    }

    //   0123456
    // 4 ___P__*    > 3 steps; the direction counts by its signs only
    [Fact]
    public void Push_ShouldMoveTheEntityStepByStep_ForItsLength()
    {
        var pushed = Unit(At(3, 4));

        var push = Push(pushed, At(3, 4), new Vector2Int(5, 0), length: 3);

        Positions(push.Points).Should().Equal(At(3, 4), At(4, 4), At(5, 4), At(6, 4));
        push.Stopped.Should().BeFalse();
    }

    //   0123456
    // 4 ___Pa__    and with an enemy: >
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Push_ShouldBeStopped_ByAUnit_OfAnyTeam(int blockerTeam)
    {
        var pushed = Unit(At(3, 4));
        Unit(At(4, 4), blockerTeam);

        var push = Push(pushed, At(3, 4), Right);

        Positions(push.Points).Should().Equal(At(3, 4));
        push.Stopped.Should().BeTrue();
    }

    //   0123456
    // 4 ___P*e_    > 2 steps
    [Fact]
    public void Push_ShouldBeStopped_AfterTheStepsItCouldTake()
    {
        var pushed = Unit(At(3, 4));
        Unit(At(5, 4), Enemies);

        var push = Push(pushed, At(3, 4), Right, length: 2);

        Positions(push.Points).Should().Equal(At(3, 4), At(4, 4));
        push.Stopped.Should().BeTrue();
    }

    //   0123456
    // 3 ___Px__
    // 4 ___Pw__    >, both: the structure stops the one above, its walkable area lets the one below in
    // 5 ____x__
    [Fact]
    public void Push_ShouldBeStopped_ByAStructure_ButNotOnItsWalkableArea()
    {
        Structure(At(4, 3), new Vector2Int(1, 3), [], walkable: [At(4, 4)]);
        var onTheStructure = Unit(At(3, 3));
        var onTheWalkableArea = Unit(At(3, 4));

        Push(onTheStructure, At(3, 3), Right).Stopped.Should().BeTrue();
        Positions(Push(onTheWalkableArea, At(3, 4), Right).Points).Should().Equal(At(3, 4), At(4, 4));
    }

    //   0123456
    // 8 ____P^_    >
    [Fact]
    public void Push_ShouldBeStopped_ByAMountain()
    {
        var pushed = Unit(At(4, 8));

        Push(pushed, At(4, 8), Right).Stopped.Should().BeTrue();
    }

    //   0123456789
    // 4 ________P|    > past the map's edge
    [Fact]
    public void Push_ShouldBeStopped_ByTheMapsEdge()
    {
        var pushed = Unit(At(9, 4));

        var push = Push(pushed, At(9, 4), Right);

        Positions(push.Points).Should().Equal(At(9, 4));
        push.Stopped.Should().BeTrue();
    }

    //   0123456
    // 4 ___Pr__    > a reservation everybody passes and nobody stands on
    [Fact]
    public void Push_ShouldBeStopped_ByAReservation()
    {
        var pushed = Unit(At(3, 4));
        Reservation(At(4, 4));

        Push(pushed, At(3, 4), Right).Stopped.Should().BeTrue();
    }

    //   0123456
    // 2 _PPP*__
    // 3 _PPP*__
    // 4 _PPP*__    > a 3x3 (and a 2x2) pushed whole
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void Push_ShouldMoveALargerEntityWhole(int size)
    {
        var pushed = Unit(At(1, 2), size: size);

        var push = Push(pushed, At(1, 2), Right, size: size);

        Positions(push.Points).Should().Equal(At(1, 2), At(2, 2));
        push.Stopped.Should().BeFalse();
    }

    //   0123456
    // 2 _PPP___
    // 3 _PPP___
    // 4 _PPPe__    > one tile of the footprint's way blocked
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void Push_ShouldStopALargerEntity_WhenOneTileOfItsWayIsBlocked(int size)
    {
        var pushed = Unit(At(1, 2), size: size);
        Unit(At(1 + size, 1 + size), Enemies);

        Push(pushed, At(1, 2), Right, size: size).Stopped.Should().BeTrue();
    }

    //   0123456
    // 3 _o*/P__    < 2 steps: up the step and onto the high ground
    [Fact]
    public void Push_ShouldGoUpAnAscendable()
    {
        Structure(At(1, 3), new Vector2Int(2, 1), [At(1, 3), At(2, 3)]);
        Structure(At(3, 3), Vector2Int.One, [At(3, 3)], ascendable: true);
        var pushed = Unit(At(4, 3));

        var push = Push(pushed, At(4, 3), Left, length: 2);

        Levels(push.Points).Should().Equal((At(4, 3), false), (At(3, 3), true), (At(2, 3), true));
        push.Stopped.Should().BeFalse();
    }

    //   0123456
    // 3 ___/P__    < an enemy of the gate's owner: the gate is closed to it
    [Fact]
    public void Push_ShouldBeStopped_ByAClosedGate_ButNotByAnOpenOne()
    {
        Structure(At(3, 3), Vector2Int.One, [At(3, 3)], ascendable: true);
        var enemy = Unit(At(4, 3), Enemies);

        Push(enemy, At(4, 3), Left, team: Enemies).Stopped.Should().BeTrue();

        _pathfinding.RemoveEntity(enemy);
        _pathfinding.UpdateAround(enemy);
        var ally = Unit(At(4, 3));
        Levels(Push(ally, At(4, 3), Left).Points).Should().Equal((At(4, 3), false), (At(3, 3), true));
    }

    //   0123456
    // 4 ___Poo*    > off the high ground (no ascendable): stopped where it can't climb down, down for a climber
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Push_ShouldBeStoppedByALedge_UnlessItCanClimbDown(bool climbs)
    {
        Structure(At(4, 4), new Vector2Int(2, 1), [At(4, 4), At(5, 4)]);
        var connector = climbs ? Climber : LowHighGroundConnector.Default;
        var pushed = Unit(At(5, 4), isOnHighGround: true);

        var push = Push(pushed, At(5, 4), Right, fromHighGround: true, connector: connector);

        if (climbs)
            Levels(push.Points).Should().Equal((At(5, 4), true), (At(6, 4), false));
        else
            push.Stopped.Should().BeTrue();
    }

    //   0123456
    // 4 ___Poo_    > into the high ground's side: nothing climbs up here
    [Fact]
    public void Push_ShouldBeStopped_ByHighGroundItCanNotClimb()
    {
        Structure(At(4, 4), new Vector2Int(2, 1), [At(4, 4), At(5, 4)]);
        var pushed = Unit(At(3, 4));

        Push(pushed, At(3, 4), Right).Stopped.Should().BeTrue();
    }

    //   0123456
    // 4 ___Pe__
    // 5 ___e*__    > and v: the corner between the two enemies is cut
    [Fact]
    public void Push_ShouldBeStopped_DiagonallyBetweenTwoBlockedPoints()
    {
        var pushed = Unit(At(3, 4));
        Unit(At(4, 4), Enemies);
        Unit(At(3, 5), Enemies);

        Push(pushed, At(3, 4), new Vector2Int(1, 1)).Stopped.Should().BeTrue();
    }

    //   0123456
    // 4 __F*___    > F follows onto the point P left
    [Fact]
    public void Push_ShouldDragTheFollower_OnceOutOfItsLeash()
    {
        var (pushed, follower) = PushedAndFollower(At(3, 4), At(2, 4));

        var push = Push(pushed, At(3, 4), Right, follower: follower);

        Positions(push.Points).Should().Equal(At(3, 4), At(4, 4));
        Positions(push.FollowerPoints).Should().Equal(At(2, 4), At(3, 4));
    }

    //   0123456
    // 4 ___P*__
    // 5 ___F___    > F is still within its leash
    [Fact]
    public void Push_ShouldLeaveTheFollower_WhileWithinItsLeash()
    {
        var (pushed, follower) = PushedAndFollower(At(3, 4), At(3, 5));

        var push = Push(pushed, At(3, 4), Right, follower: follower);

        Positions(push.Points).Should().Equal(At(3, 4), At(4, 4));
        Positions(push.FollowerPoints).Should().Equal(At(3, 5), At(3, 5));
    }

    //   0123456
    // 4 ___PF__    > onto its own follower, which occupies space (it stays, within its leash)
    [Fact]
    public void Push_ShouldBeStopped_ByItsOwnFollower()
    {
        var (pushed, follower) = PushedAndFollower(At(3, 4), At(4, 4));

        Push(pushed, At(3, 4), Right, follower: follower).Stopped.Should().BeTrue();
    }

    //   0123456
    // 4 _FFP*__
    // 5 _FFa___    > a 2x2 F would follow onto the ally
    [Fact]
    public void Push_ShouldBeStopped_WhenTheFollowerWouldEndWhereItCanNotStand()
    {
        var (pushed, follower) = PushedAndFollower(At(3, 4), At(1, 4), followerSize: 2);
        Unit(At(3, 5));

        var push = Push(pushed, At(3, 4), Right, follower: follower);

        push.Stopped.Should().BeTrue();
        Positions(push.FollowerPoints).Should().Equal(At(1, 4));
    }

    //   0123456
    // 3 ___S___
    // 4 ___P*__    > still within its leash of S
    [Fact]
    public void Push_ShouldMoveATetheredEntity_WhileItStaysWithinItsLeash()
    {
        var source = Unit(At(3, 3));
        var pushed = Unit(At(3, 4));

        var push = Push(pushed, At(3, 4), Right, leash: Leash(source, At(3, 3)));

        Positions(push.Points).Should().Equal(At(3, 4), At(4, 4));
    }

    //   0123456
    // 3 __S____
    // 4 ___P*__    > two from S: out of its leash
    [Fact]
    public void Push_ShouldStopATetheredEntity_WhereItWouldLeaveItsLeash()
    {
        var source = Unit(At(2, 3));
        var pushed = Unit(At(3, 4));

        var push = Push(pushed, At(3, 4), Right, leash: Leash(source, At(2, 3)));

        push.Stopped.Should().BeTrue();
    }

    //   0123456
    // 4 ___P*__    > the enemy on * moved away (to (4, 6)) in a preview
    // 6 ____e__
    [Fact]
    public void Push_ShouldPassWhereAMovedEntityStood_AndBeStoppedWhereItStandsNow()
    {
        var pushed = Unit(At(3, 4));
        var enemy = Unit(At(4, 4), Enemies);

        var pastIt = Push(pushed, At(3, 4), Right, length: 3,
            moved: [new MovedEntity(enemy, At(4, 6), 1, false, true)]);
        var intoIt = Push(pushed, At(3, 4), Right, length: 3,
            moved: [new MovedEntity(enemy, At(5, 4), 1, false, true)]);

        Positions(pastIt.Points).Should().Equal(At(3, 4), At(4, 4), At(5, 4), At(6, 4));
        Positions(intoIt.Points).Should().Equal(At(3, 4), At(4, 4));
        intoIt.Stopped.Should().BeTrue();
    }

    //   0123456
    // 4 ___P*__    > an entity a preview moved onto * that doesn't occupy space (e.g. a doodad lying there)
    [Fact]
    public void Push_ShouldNotBeStopped_WhereAPreviewMovedAnEntityWhichDoesNotOccupySpace()
    {
        var pushed = Unit(At(3, 4));

        var push = Push(pushed, At(3, 4), Right, moved: [new MovedEntity(Guid.NewGuid(), At(4, 4), 1, false, false)]);

        Positions(push.Points).Should().Equal(At(3, 4), At(4, 4));
    }

    //   0123456
    // 4 ___P*__
    // 5 ____F__    > F, moved to (4, 5) earlier in a preview, stays within its leash: nothing it left blocks P
    [Fact]
    public void Push_ShouldNotBeStopped_ByItsOwnFollowerWhereAPreviewMovedIt()
    {
        var (pushed, follower) = PushedAndFollower(At(3, 4), At(3, 5));
        var followerMoved = follower with { Point = _pathfinding.GetPointAt(At(4, 5), false, 1)! };

        var push = Push(pushed, At(3, 4), Right, follower: followerMoved,
            moved: [new MovedEntity(follower.Id, At(4, 5), 1, false, true), new MovedEntity(pushed, At(3, 4), 1, false, true)]);

        Positions(push.Points).Should().Equal(At(3, 4), At(4, 4));
        Positions(push.FollowerPoints).Should().Equal(At(4, 5), At(4, 5));
    }

    //   012345
    // 4 __HH__
    // 5 __HP__    > P (1x1) stands on H (2x2, an enemy): whichever is pushed, both go a tile right
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Push_ShouldMoveTheWholeBody_WhicheverMemberIsPushed(bool pushingP)
    {
        var p = Unit(At(3, 5));
        var h = Unit(At(2, 4), Enemies, 2);
        var asP = new BodyMember(p, At(1, 1), 1, Team.Default, LowHighGroundConnector.Default, Passage.None);
        var asH = new BodyMember(h, At(-1, -1), 2, Enemies, LowHighGroundConnector.Default, Passage.None);

        var push = pushingP
            ? Push(p, At(3, 5), Right, body: new Body(p, [asH]))
            : Push(h, At(2, 4), Right, team: Enemies, size: 2, body: new Body(h, [asP]));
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
        var p = Unit(At(3, 5));
        var h = Unit(At(2, 4), Enemies, 2);
        Unit(At(4, 4));
        var body = new Body(p, [new BodyMember(h, At(-1, -1), 2, Enemies, LowHighGroundConnector.Default,
            Passage.None)]);

        Push(p, At(3, 5), Right).Stopped.Should().BeFalse();
        Push(p, At(3, 5), Right, body: body).Stopped.Should().BeTrue();
    }

    //   012345
    // 4 _FP*__    > P (an enemy) stands on the hauler its cart F follows: the cart follows the hauler
    [Fact]
    public void Push_ShouldDragTheFollowerOfAMemberOfTheBody()
    {
        var p = Unit(At(2, 4), Enemies);
        var hauler = Unit(At(2, 4));
        var cart = Unit(At(1, 4));
        var body = new Body(p, [new BodyMember(hauler, Vector2Int.Zero, 1, Team.Default,
            LowHighGroundConnector.Default, Passage.None)]);
        var follower = new Follower(cart, hauler, _pathfinding.GetPointAt(At(1, 4), false, 1)!, 1, Team.Default, 1,
            true);

        var push = Push(p, At(2, 4), Right, team: Enemies, follower: follower, body: body);

        Positions(push.Points).Should().Equal(At(2, 4), At(3, 4));
        Positions(push.FollowerPoints).Should().Equal(At(1, 4), At(2, 4));
    }

    #region Helpers

    private static Vector2Int At(int x, int y) => new(x, y);

    private PushPath Push(Guid pushed, Vector2Int from, Vector2Int direction, int length = 1, Team? team = null,
        int size = 1, bool fromHighGround = false, LowHighGroundConnector? connector = null,
        Follower? follower = null, Leash? leash = null, IReadOnlyCollection<MovedEntity>? moved = null,
        Body? body = null)
    {
        var unitTeam = team ?? Team.Default;
        var unitConnector = connector ?? LowHighGroundConnector.Default;
        var point = _pathfinding.GetPointAt(from, fromHighGround, size, unitConnector, unitTeam)!;
        return _pathfinding.GetPushPath(point, direction, length, unitConnector, unitTeam, size, pushed, follower,
            leash, moved, body);
    }

    private (Guid Pushed, Follower Follower) PushedAndFollower(Vector2Int pushedAt, Vector2Int followerAt,
        int followerSize = 1)
    {
        var pushed = Unit(pushedAt);
        var follower = Unit(followerAt, size: followerSize);
        var point = _pathfinding.GetPointAt(followerAt, false, followerSize)!;
        return (pushed, new Follower(follower, pushed, point, followerSize, Team.Default, 1, true));
    }

    private Leash Leash(Guid source, Vector2Int at) => new(source, _pathfinding.GetPointAt(at, false, 1)!, 1, 1);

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

    /// <summary>A reservation: everybody passes it, nobody stops on it.</summary>
    private void Reservation(Vector2Int at)
    {
        var id = Guid.NewGuid();
        _pathfinding.AddOrUpdateEntity(new PathfindingEntity(id, at, Vector2Int.One, Team.Default, false,
            (_, _) => true, (_, _, _) => false, (_, _) => false));
        _pathfinding.UpdateAround(id);
    }

    /// <summary>
    /// A structure of the first team: nothing passes its low ground but its walkable area, everybody walks its high
    /// ground; an ascendable one connects its high ground to the low ground next to it for its allies.
    /// </summary>
    private void Structure(Vector2Int at, Vector2Int size, Vector2Int[] highGround, bool ascendable = false,
        Vector2Int[]? walkable = null)
    {
        var id = Guid.NewGuid();
        var upperBounds = at + size;
        walkable ??= [];
        _pathfinding.AddOrUpdateEntity(new PathfindingEntity(id, at, size, Team.Default, false,
            (point, _) => Open(point),
            (from, to, team) => ascendable && highGround.Contains(to.Position)
                                           && (from.IsHighGround || Team.Default.IsAllyTo(team)),
            (point, _) => Open(point)));
        if (ascendable)
            _pathfinding.AddAscendableHighGround(id, [highGround]);
        if (highGround.Length > 0)
            _pathfinding.AddHighGround(id, highGround);
        _pathfinding.UpdateAround(id);
        return;

        bool Open(Point point) => (point.IsHighGround && highGround.Contains(point.Position))
                                  || (point.IsLowGround && walkable.Contains(point.Position))
                                  || point.Position.IsInBoundsOf(at, upperBounds) is false;
    }

    private static Vector2Int[] Positions(IEnumerable<Point> points) => points.Select(x => x.Position).ToArray();

    private static (Vector2Int, bool)[] Levels(IEnumerable<Point> points)
        => points.Select(x => (x.Position, x.IsHighGround)).ToArray();

    #endregion Helpers
}
