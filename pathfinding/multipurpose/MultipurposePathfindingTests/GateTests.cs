using DijkstraMap;
using FluentAssertions;
using LowAgeCommon;
using MultipurposePathfinding;

namespace MultipurposePathfindingTests;

/// <summary>
/// A closing path (a gate) whose lock changes: locked, only its owner's side comes onto it from the low ground; open,
/// every team does. The entity answers whether a connection is allowed when its connections are built, so a changed
/// lock has them built again (<see cref="Pathfinding.UpdateAround"/>). Each test draws its scenario:
/// <code>
///   _ empty tile        o the gate's high ground (no path down of its own)        g the gate's path (one step)
///   M the mover         * where the mover is asked to reach (on the gate's path, its high ground)
/// </code>
/// </summary>
public class GateTests
{
    private readonly Pathfinding _pathfinding = NewPathfinding(new Vector2Int(8, 8));
    private static readonly Team Owner = Team.Default;
    private static readonly Team Enemies = new(2);
    private const float AnyRange = 100f;

    //   01234567
    // 3 _ogo____    the gate along row 3, its path in the middle; the mover below it, on the low ground
    // 4 __M_____
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AGate_ShouldLetEnemiesOntoItsPathOnlyWhileOpen_ItsSideAlways(bool enemy)
    {
        var mover = enemy ? Enemies : Owner;
        var gate = Gate(At(1, 3), out var setOpen);

        Reaches(At(2, 4), mover, At(2, 3)).Should().Be(enemy is false, "locked: only its side comes in");

        setOpen(true);
        _pathfinding.UpdateAround(gate);
        Reaches(At(2, 4), mover, At(2, 3)).Should().BeTrue("open: everyone comes in");
        Reaches(At(2, 4), mover, At(1, 3)).Should().BeTrue("and up onto its high ground");

        setOpen(false);
        _pathfinding.UpdateAround(gate);
        Reaches(At(2, 4), mover, At(2, 3)).Should().Be(enemy is false, "locked again");
    }

    //   01234567
    // 3 _oggo___    a gate whose path is two wide; a 2×2 enemy below it
    // 4 __MM____
    // 5 __MM____
    [Fact]
    public void AGate_ShouldLetALargerEnemyOntoItsPathOnlyWhileOpen()
    {
        var gate = Gate(At(1, 3), out var setOpen, pathWidth: 2);

        Reaches(At(2, 4), Enemies, At(2, 3), size: 2).Should().BeFalse("locked");

        setOpen(true);
        _pathfinding.UpdateAround(gate);
        Reaches(At(2, 4), Enemies, At(2, 3), size: 2).Should().BeTrue("open");
    }

    #region Helpers

    private static Vector2Int At(int x, int y) => new(x, y);

    private bool Reaches(Vector2Int from, Team team, Vector2Int to, int size = 1)
    {
        _pathfinding.ClearCache();
        return _pathfinding.GetAvailablePoints(from, AnyRange, false, LowHighGroundConnector.Default, team, size)
            .Any(point => point.Position.Equals(to) && point.IsHighGround);
    }

    /// <summary>
    /// A gate along a row: high ground at its ends, a closing path of one step between them that lets only its owner's
    /// side up from the low ground until it is open.
    /// </summary>
    private Guid Gate(Vector2Int at, out Action<bool> setOpen, int pathWidth = 1)
    {
        var id = Guid.NewGuid();
        var size = new Vector2Int(pathWidth + 2, 1);
        var all = IterateVector2Int.Positions(at, at + size).ToList();
        var path = all.Skip(1).Take(pathWidth).ToList();
        var opened = false;
        setOpen = open => opened = open;
        _pathfinding.AddOrUpdateEntity(new PathfindingEntity(id, at, size, Owner, false,
            (point, _) => point.IsHighGround,
            (from, to, team) => path.Contains(to.Position)
                                && (from.IsHighGround || opened || Owner.IsAllyTo(team)),
            (point, _) => point.IsHighGround));
        _pathfinding.AddAscendableHighGround(id, [path]);
        _pathfinding.AddHighGround(id, all);
        _pathfinding.UpdateAround(id);
        return id;
    }

    private static Pathfinding NewPathfinding(Vector2Int mapSize)
    {
        var pathfinding = new Pathfinding();
        var initialized = false;
        pathfinding.FinishedInitializing += () => initialized = true;
        pathfinding.Initialize(IterateVector2Int.Positions(mapSize).Select(position => (position, new Terrain(0))),
            new Configuration { MapSize = mapSize, MaxNumberOfTeams = 2 });
        while (initialized is false)
            pathfinding.IterateInitialization(0.01f);

        return pathfinding;
    }

    #endregion
}
