using FluentAssertions;
using DijkstraMap;
using LowAgeCommon;
using MultipurposePathfinding;

namespace MultipurposePathfindingTests;

/// <summary>
/// A mover with a <see cref="Passage"/> through units, of the first team and 1x1 unless a test says otherwise. Units of
/// every team let it pass (their allies pass them anyway) and nobody stops on them; structures judge it by its team.
/// Each test draws its scenario:
/// <code>
///   _ empty tile        M the mover         e an enemy unit       t a third team's unit     a an ally of the mover
///   x a structure       o high ground       / a one-step ascendable (connects the high ground next to it)
///   r an entity letting a mover through units pass, whatever its team, and blocking everyone else (a reservation
///     held for a unit)
///   F the mover's follower                   * where the mover goes
///   MM … a larger mover, drawn on each tile it covers
/// </code>
/// </summary>
public class PassageTests
{
    private readonly Pathfinding _pathfinding = NewPathfinding(new Vector2Int(10, 10), _ => new Terrain(0));
    private const float AnyRange = 1000f;
    private static readonly Team Mover = Team.Default;
    private static readonly Team Enemies = new(2);
    private static readonly Team ThirdTeam = new(3);

    //   0123456
    // 3 xxxxxxx
    // 4 _M_ee_*
    // 5 xxxxxxx
    [Fact]
    public void Mover_ShouldPassALineOfEnemies_WithThePassage_AndNotWithout()
    {
        Corridor(7);
        Unit(_pathfinding, At(1, 4), Mover);
        Unit(_pathfinding, At(3, 4), Enemies);
        Unit(_pathfinding, At(4, 4), Enemies);

        Contains(Available(At(1, 4), Passage.None), At(6, 4)).Should().BeFalse();
        var available = Available(At(1, 4), Passage.Units);
        var path = _pathfinding.FindPath(LowGroundPoint(At(6, 4)), LowHighGroundConnector.Default, Mover, 1,
            passage: Passage.Units);

        Contains(available, At(6, 4)).Should().BeTrue();
        Positions(path).Should().Equal(At(1, 4), At(2, 4), At(3, 4), At(4, 4), At(5, 4), At(6, 4));
        Contains(available, At(3, 4)).Should().BeTrue("it passes the enemy there");
        _pathfinding.CanStandOn(LowGroundPoint(At(3, 4)), LowHighGroundConnector.Default, Mover, 1).Should()
            .BeFalse("it doesn't stop on a unit");
    }

    //   01234567
    // 3 xxxxxxxx
    // 4 _M_ate_*
    // 5 xxxxxxxx
    [Fact]
    public void Mover_ShouldPassUnitsOfEveryTeam()
    {
        Corridor(8);
        Unit(_pathfinding, At(1, 4), Mover);
        Unit(_pathfinding, At(3, 4), Mover);
        Unit(_pathfinding, At(4, 4), ThirdTeam);
        Unit(_pathfinding, At(5, 4), Enemies);

        Contains(Available(At(1, 4), Passage.None), At(4, 4)).Should().BeFalse("it passes only its ally");
        Contains(Available(At(1, 4), Passage.Units), At(7, 4)).Should().BeTrue();
    }

    //   012345
    // 3 xxxxxx
    // 4 _M_x_*
    // 5 xxxxxx
    [Fact]
    public void Mover_ShouldNotPassAStructure()
    {
        Corridor(6);
        Unit(_pathfinding, At(1, 4), Mover);
        Structure(_pathfinding, At(3, 4), Vector2Int.One, []);

        Contains(Available(At(1, 4), Passage.Units), At(5, 4)).Should().BeFalse();
    }

    //   012345
    // 3 xxxxxx
    // 4 _M_r_*
    // 5 xxxxxx
    [Fact]
    public void Mover_ShouldPassAnEntityLettingAMoverThroughUnitsPass_WhateverItsTeam()
    {
        Corridor(6);
        Unit(_pathfinding, At(1, 4), Mover);
        var id = Guid.NewGuid();
        _pathfinding.AddOrUpdateEntity(new PathfindingEntity(id, At(3, 4), Vector2Int.One, Enemies, false,
            (_, _, passage) => passage.ThroughUnits, (_, _, _) => false, (_, _) => false));
        _pathfinding.UpdateAround(id);

        Contains(Available(At(1, 4), Passage.None), At(5, 4)).Should().BeFalse();
        Contains(Available(At(1, 4), Passage.Units), At(5, 4)).Should().BeTrue();
    }

    //   012
    // 0 Me_     e or x at (1, 0) and (0, 1)
    // 1 e*_
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Diagonal_ShouldBeOpenBetweenTwoUnits_ButStayCutBetweenTwoStructures(bool units)
    {
        Unit(_pathfinding, At(0, 0), Mover);
        foreach (var corner in new[] { At(1, 0), At(0, 1) })
        {
            if (units)
                Unit(_pathfinding, corner, Enemies);
            else
                Structure(_pathfinding, corner, Vector2Int.One, []);
        }

        var from = LowGroundPoint(At(0, 0));
        var to = LowGroundPoint(At(1, 1));

        _pathfinding.GetStepWeight(from, to, LowHighGroundConnector.Default, Mover, 1).Should()
            .Be(float.PositiveInfinity, "no cutting the corner between two points its team can't pass");
        _pathfinding.GetStepWeight(from, to, LowHighGroundConnector.Default, Mover, 1, Passage.Units).Should()
            .Be(units ? new Configuration().DiagonalCost : float.PositiveInfinity);
        Contains(Available(At(0, 0), Passage.Units, range: 1.5f), At(1, 1)).Should().Be(units);
    }

    //   0123456
    // 3 _oo/_M_    an enemy on the step /, * on the high ground at (2, 3)
    [Fact]
    public void Mover_ShouldGoUpAnAscendable_ThroughAUnitOnItsStep()
    {
        Structure(_pathfinding, At(1, 3), new Vector2Int(2, 1), [At(1, 3), At(2, 3)]);
        Structure(_pathfinding, At(3, 3), Vector2Int.One, [At(3, 3)], ascendable: true);
        Unit(_pathfinding, At(5, 3), Mover);
        Unit(_pathfinding, At(3, 3), Enemies, isOnHighGround: true);

        Contains(Available(At(5, 3), Passage.None), At(2, 3), highGround: true).Should().BeFalse();
        Contains(Available(At(5, 3), Passage.Units), At(2, 3), highGround: true).Should().BeTrue();
    }

    //   0123456
    // 3 _oo/_M_    the step / closes to all but its owner's allies, * on the high ground at (2, 3)
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ClosedGate_ShouldLetInOnlyItsOwnersAllies_WhateverTheirPassage(bool ownGate)
    {
        var owner = ownGate ? Mover : Enemies;
        Structure(_pathfinding, At(1, 3), new Vector2Int(2, 1), [At(1, 3), At(2, 3)], owner: owner);
        Structure(_pathfinding, At(3, 3), Vector2Int.One, [At(3, 3)], ascendable: true, owner: owner, closing: true);
        Unit(_pathfinding, At(5, 3), Mover);

        Contains(Available(At(5, 3), Passage.Units), At(2, 3), highGround: true).Should().Be(ownGate);
    }

    //   0123456789
    // 2 xxxxxxxxxx
    // 3 MM_e___*__
    // 4 MM__e_____
    // 5 xxxxxxxxxx
    [Fact]
    public void LargerMover_ShouldPassUnits()
    {
        Structure(_pathfinding, At(0, 2), new Vector2Int(10, 1), []);
        Structure(_pathfinding, At(0, 5), new Vector2Int(10, 1), []);
        Unit(_pathfinding, At(0, 3), Mover, size: 2);
        Unit(_pathfinding, At(3, 3), Enemies);
        Unit(_pathfinding, At(4, 4), Enemies);

        Contains(Available(At(0, 3), Passage.None, moverSize: 2), At(7, 3)).Should().BeFalse();
        Contains(Available(At(0, 3), Passage.Units, moverSize: 2), At(7, 3)).Should().BeTrue();
    }

    //   01234
    // 1 xxxxx
    // 2 _Me*_    a reach of 2
    // 3 xxxxx
    [Fact]
    public void Reach_ShouldGoPastAUnit_WithThePassage()
    {
        Structure(_pathfinding, At(0, 1), new Vector2Int(5, 1), []);
        Structure(_pathfinding, At(0, 3), new Vector2Int(5, 1), []);
        Unit(_pathfinding, At(1, 2), Mover);
        Unit(_pathfinding, At(2, 2), Enemies);
        var mover = LowGroundPoint(At(1, 2));

        var plain = _pathfinding.GetPointsInReach(mover, LowHighGroundConnector.Default, Mover, 1, 2).ToList();
        var passing = _pathfinding.GetPointsInReach(mover, LowHighGroundConnector.Default, Mover, 1, 2,
            Passage.Units).ToList();

        Contains(plain, At(2, 2)).Should().BeTrue("the enemy is reached");
        Contains(plain, At(3, 2)).Should().BeFalse("not past it");
        Contains(passing, At(3, 2)).Should().BeTrue();
    }

    //   0123456789
    // 3 xxxxxxxxxx
    // 4 FM_ee_*___    within a range of 6.5: right past the enemies, (5, 4) isn't offered (F would land on (4, 4))
    // 5 xxxxxxxxxx
    [Fact]
    public void Follower_ShouldBeDraggedThroughUnits_AndLandOnlyWhereItCanStand()
    {
        Corridor(10);
        var mover = Unit(_pathfinding, At(1, 4), Mover);
        var followerId = Unit(_pathfinding, At(0, 4), Mover);
        Unit(_pathfinding, At(3, 4), Enemies);
        Unit(_pathfinding, At(4, 4), Enemies);
        var follower = new Follower(followerId, mover, LowGroundPoint(At(0, 4)), 1, Mover, 1, true);

        Contains(Available(At(1, 4), Passage.None, follower, 6.5f), At(6, 4)).Should().BeFalse();
        var available = Available(At(1, 4), Passage.Units, follower, 6.5f);
        var path = _pathfinding.FindPath(LowGroundPoint(At(6, 4)), LowHighGroundConnector.Default, Mover, 1,
            follower, Passage.Units).ToList();
        var followerPoints = _pathfinding.GetFollowerPoints(path, 1, follower, LowHighGroundConnector.Default);

        Contains(available, At(6, 4)).Should().BeTrue();
        Contains(available, At(5, 4)).Should().BeFalse("the follower would land on the enemy at (4, 4)");
        _pathfinding.FindPath(LowGroundPoint(At(5, 4)), LowHighGroundConnector.Default, Mover, 1, follower,
            Passage.Units).Should().BeEmpty();
        Positions(followerPoints).Should().Equal(At(0, 4), At(1, 4), At(2, 4), At(3, 4), At(4, 4), At(5, 4));
    }

    //   0123456
    // 2 _M__*__    searched with the passage, then a temporary search without it; FindPath for another team
    [Fact]
    public void FindPath_ShouldFollowTheLastPassageSearch_AndFindNothingForAnotherMover()
    {
        Unit(_pathfinding, At(1, 2), Mover);
        var target = LowGroundPoint(At(4, 2));
        Available(At(1, 2), Passage.Units);

        _pathfinding.GetAvailablePoints(At(1, 2), AnyRange, false, LowHighGroundConnector.Default, Mover, 1, true);

        _pathfinding.FindPath(target, LowHighGroundConnector.Default, Mover, 1, passage: Passage.Units).Should()
            .NotBeEmpty();
        _pathfinding.FindPath(target, LowHighGroundConnector.Default, ThirdTeam, 1, passage: Passage.Units)
            .Should().BeEmpty();
    }

    /// <summary>
    /// Generated 12x12 maps (terrain, mounds with gates of either team, walls, units of three teams on both levels):
    /// among units, a mover with the passage reaches what a mover without it reaches on the same map without the
    /// units, at the same costs, with the same weight for every step.
    /// </summary>
    [Theory]
    [MemberData(nameof(Layouts))]
    public void Passage_ShouldReachWhatAPlainMoverReaches_OnTheSameMapWithoutTheUnits(int seed, int moverSize)
    {
        var layout = Layout.Generate(seed, moverSize);
        var withUnits = layout.Build(withUnits: true);
        var withoutUnits = layout.Build(withUnits: false);
        const float range = 7.5f;

        var passing = withUnits.GetAvailablePoints(layout.Mover, range, false, LowHighGroundConnector.Default,
            Mover, moverSize, passage: Passage.Units).ToList();
        var plain = withoutUnits.GetAvailablePoints(layout.Mover, range, false, LowHighGroundConnector.Default,
            Mover, moverSize).ToList();

        // The plain search may list a point twice
        Levels(passing).Should().OnlyHaveUniqueItems();
        Levels(passing).Should().BeEquivalentTo(Levels(plain).Distinct(),
            $"{layout}: only with the passage {string.Join(" ", Levels(passing).Except(Levels(plain)))}, " +
            $"only without it {string.Join(" ", Levels(plain).Except(Levels(passing)))}");
        foreach (var point in passing.Where(point => point.Position.Equals(layout.Mover) is false))
        {
            var path = withUnits.FindPath(point, LowHighGroundConnector.Default, Mover, moverSize,
                passage: Passage.Units).ToList();
            var plainPath = withoutUnits.FindPath(point, LowHighGroundConnector.Default, Mover, moverSize).ToList();

            Cost(withUnits, path, moverSize, Passage.Units).Should()
                .BeApproximately(Cost(withoutUnits, plainPath, moverSize, Passage.None), 0.001f,
                    $"to {point} on {layout}");
            foreach (var (from, to) in path.Zip(path.Skip(1)))
                withUnits.GetStepWeight(from, to, LowHighGroundConnector.Default, Mover, moverSize, Passage.Units)
                    .Should().Be(withoutUnits.GetStepWeight(from, to, LowHighGroundConnector.Default, Mover,
                        moverSize), $"from {from} to {to} on {layout}");
        }
    }

    public static IEnumerable<object[]> Layouts()
        => Enumerable.Range(1, 15).SelectMany(seed => new[] { 1, 2, 3 }.Select(size => new object[] { seed, size }));

    #region Helpers

    private static Vector2Int At(int x, int y) => new(x, y);

    private static Pathfinding NewPathfinding(Vector2Int mapSize, Func<Vector2Int, Terrain> terrainAt)
    {
        var pathfinding = new Pathfinding();
        var config = new Configuration
        {
            MapSize = mapSize,
            MaxNumberOfTeams = 3
        };
        var initialized = false;
        pathfinding.FinishedInitializing += () => initialized = true;
        pathfinding.Initialize(IterateVector2Int.Positions(mapSize).Select(position => (position, terrainAt(position))),
            config);
        while (initialized is false)
        {
            pathfinding.IterateInitialization(0.01f);
        }

        return pathfinding;
    }

    /// <summary>Walls along rows 3 and 5, the given number of tiles from the left edge.</summary>
    private void Corridor(int length)
    {
        Structure(_pathfinding, At(0, 3), new Vector2Int(length, 1), []);
        Structure(_pathfinding, At(0, 5), new Vector2Int(length, 1), []);
    }

    /// <summary>A unit: its allies and movers through units pass it, nobody stops on it.</summary>
    private static Guid Unit(Pathfinding pathfinding, Vector2Int at, Team team, int size = 1,
        bool isOnHighGround = false)
    {
        var id = Guid.NewGuid();
        pathfinding.AddOrUpdateEntity(new PathfindingEntity(id, at, Vector2Int.One * size, team, isOnHighGround,
            (_, forTeam, passage) => passage.ThroughUnits || team.IsAllyTo(forTeam), (_, _, _) => false,
            (_, _) => false));
        pathfinding.UpdateAround(id);
        return id;
    }

    /// <summary>
    /// A structure: nothing passes its low ground, everybody walks its high ground; an ascendable one connects its high
    /// ground to the low ground next to it, for its owner's allies only when it closes.
    /// </summary>
    private static void Structure(Pathfinding pathfinding, Vector2Int at, Vector2Int size, Vector2Int[] highGround,
        bool ascendable = false, Team? owner = null, bool closing = false)
    {
        var id = Guid.NewGuid();
        var upperBounds = at + size;
        var ownerTeam = owner ?? Mover;
        pathfinding.AddOrUpdateEntity(new PathfindingEntity(id, at, size, ownerTeam, false,
            (point, _) => OnHighGround(point) || point.Position.IsInBoundsOf(at, upperBounds) is false,
            (from, to, team) => ascendable && highGround.Contains(to.Position)
                                           && (from.IsHighGround || closing is false || ownerTeam.IsAllyTo(team)),
            (point, _) => OnHighGround(point) || point.Position.IsInBoundsOf(at, upperBounds) is false));
        if (ascendable)
            pathfinding.AddAscendableHighGround(id, [highGround]);
        if (highGround.Length > 0)
            pathfinding.AddHighGround(id, highGround);
        pathfinding.UpdateAround(id);
        return;

        bool OnHighGround(Point point) => point.IsHighGround && highGround.Contains(point.Position);
    }

    private List<Point> Available(Vector2Int from, Passage passage, Follower? follower = null,
        float range = AnyRange, int moverSize = 1)
    {
        _pathfinding.ClearCache();
        return _pathfinding.GetAvailablePoints(from, range, false, LowHighGroundConnector.Default, Mover, moverSize,
            follower: follower, passage: passage).ToList();
    }

    private Point LowGroundPoint(Vector2Int at) => _pathfinding.GetPointAt(at, false, 1)!;

    /// <summary>What the path costs, as the Dijkstra adds it up.</summary>
    private static float Cost(Pathfinding pathfinding, IList<Point> path, int size, Passage passage)
    {
        var cost = 0f;
        foreach (var (from, to) in path.Zip(path.Skip(1)))
        {
            var weight = pathfinding.GetStepWeight(from, to, LowHighGroundConnector.Default, Mover, size, passage);
            cost += weight * 0.5f * (TerrainWeight(from) + TerrainWeight(to));
        }

        return cost;
    }

    private static float TerrainWeight(Point point)
        => new Configuration().TerrainWeights.GetValueOrDefault(point.UnoccupiedTerrainIndex, 1f);

    private static Vector2Int[] Positions(IEnumerable<Point> points) => points.Select(x => x.Position).ToArray();

    private static (Vector2Int, bool)[] Levels(IEnumerable<Point> points)
        => points.Select(x => (x.Position, x.IsHighGround)).ToArray();

    private static bool Contains(IEnumerable<Point> points, Vector2Int at, bool highGround = false)
        => points.Any(point => point.Position.Equals(at) && point.IsHighGround == highGround);

    /// <summary>A generated map: its terrain, structures and units, and where the mover stands.</summary>
    private sealed class Layout
    {
        private static readonly Vector2Int MapSize = new(12, 12);

        private readonly Dictionary<Vector2Int, int> _terrain = new();
        private readonly List<(Vector2Int At, Vector2Int Size, Vector2Int[] HighGround, bool Ascendable, Team Owner,
            bool Closing)> _structures = [];
        private readonly List<(Vector2Int At, Team Team, int Size, bool OnHighGround)> _units = [];
        private readonly int _seed;
        private readonly int _moverSize;

        public Vector2Int Mover { get; private set; }

        private Layout(int seed, int moverSize)
        {
            _seed = seed;
            _moverSize = moverSize;
        }

        public static Layout Generate(int seed, int moverSize)
        {
            var layout = new Layout(seed, moverSize);
            var random = new Random(seed);
            var taken = new HashSet<Vector2Int>();
            var highGround = new List<Vector2Int>();

            foreach (var position in IterateVector2Int.Positions(MapSize))
            {
                var roll = random.Next(100);
                layout._terrain[position] = roll < 6 ? 1 : roll < 18 ? 2 : 0;
            }

            for (var mound = 0; mound < 2; mound++)
            {
                var size = new Vector2Int(random.Next(2, 4), random.Next(1, 3));
                var at = new Vector2Int(random.Next(1, MapSize.X - size.X), random.Next(1, MapSize.Y - size.Y - 1));
                var step = at + new Vector2Int(random.Next(size.X), size.Y);
                var tiles = IterateVector2Int.Positions(at, at + size).ToArray();
                if (tiles.Append(step).Any(taken.Contains))
                    continue;

                taken.UnionWith(tiles.Append(step));
                highGround.AddRange(tiles.Append(step));
                var owner = new Team(random.Next(1, 3));
                layout._structures.Add((at, size, tiles, false, owner, false));
                layout._structures.Add((step, Vector2Int.One, [step], true, owner, random.Next(2) == 0));
            }

            for (var wall = 0; wall < 2; wall++)
            {
                var size = random.Next(2) == 0 ? new Vector2Int(random.Next(1, 4), 1) : new Vector2Int(1, random.Next(1, 4));
                var at = new Vector2Int(random.Next(MapSize.X - size.X), random.Next(MapSize.Y - size.Y));
                var tiles = IterateVector2Int.Positions(at, at + size).ToArray();
                if (tiles.Any(taken.Contains))
                    continue;

                taken.UnionWith(tiles);
                layout._structures.Add((at, size, [], false, new Team(random.Next(1, 3)), false));
            }

            var free = IterateVector2Int.Positions(MapSize)
                .Where(position => taken.Contains(position) is false && layout._terrain[position] != 1)
                .ToList();
            layout.Mover = free
                .Where(position => IterateVector2Int.Positions(position, position + Vector2Int.One * moverSize)
                    .All(free.Contains))
                .OrderBy(_ => random.Next())
                .First();
            var standing = IterateVector2Int.Positions(layout.Mover, layout.Mover + Vector2Int.One * moverSize)
                .ToHashSet();

            for (var unit = 0; unit < 12; unit++)
            {
                var team = new Team(random.Next(1, 4));
                var onHighGround = highGround.Count > 0 && random.Next(4) == 0;
                var size = onHighGround is false && random.Next(5) == 0 ? 2 : 1;
                var candidates = (onHighGround ? highGround : free)
                    .Where(position => IterateVector2Int.Positions(position, position + Vector2Int.One * size)
                        .All(tile => standing.Contains(tile) is false
                                     && (onHighGround || free.Contains(tile))))
                    .ToList();
                if (candidates.Count == 0)
                    continue;

                var at = candidates[random.Next(candidates.Count)];
                standing.UnionWith(IterateVector2Int.Positions(at, at + Vector2Int.One * size));
                layout._units.Add((at, team, size, onHighGround));
            }

            return layout;
        }

        public Pathfinding Build(bool withUnits)
        {
            var pathfinding = NewPathfinding(MapSize, position => new Terrain(_terrain[position]));
            foreach (var structure in _structures)
                Structure(pathfinding, structure.At, structure.Size, structure.HighGround, structure.Ascendable,
                    structure.Owner, structure.Closing);

            Unit(pathfinding, Mover, PassageTests.Mover, _moverSize);
            if (withUnits)
                foreach (var unit in _units)
                    Unit(pathfinding, unit.At, unit.Team, unit.Size, unit.OnHighGround);

            pathfinding.ClearCache();
            return pathfinding;
        }

        public override string ToString() => $"layout {_seed} (mover of size {_moverSize} at {Mover}; units " +
                                             $"{string.Join(" ", _units.Select(unit => $"{unit.At}x{unit.Size}{(unit.OnHighGround ? "h" : "")}"))})";
    }

    #endregion Helpers
}
