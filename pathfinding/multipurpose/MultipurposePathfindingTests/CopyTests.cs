using FluentAssertions;
using DijkstraMap;
using LowAgeCommon;
using LowAgeCommon.Copying;
using MultipurposePathfinding;

namespace MultipurposePathfindingTests;

/// <summary>
/// A copied pathfinding (as a copied game has, <see cref="ObjectCopier"/>) finds the ways the original did, and from then
/// on each only knows what is added to or removed from it. Each test draws its scenario:
/// <code>
///   _ empty tile     W wall (blocks everyone)     H high ground     N what is only added to the copy     S start
/// </code>
/// </summary>
public class CopyTests
{
    private static readonly Vector2Int MapSize = new(9, 9);
    private static readonly CopyRules Rules = new([typeof(Pathfinding).Assembly, typeof(Dijkstra).Assembly,
        typeof(NetTopologySuite.Geometries.Envelope).Assembly], [typeof(CopyTests)], [], [typeof(Configuration)]);

    private readonly Pathfinding _original = NewPathfinding();

    //   0123
    // 0 S_N_    the wall W is in both, N only in the copy, which has no way past them
    // 1 __N_
    // 2 __W_ (down to 8)
    [Fact]
    public void WhatIsAddedToTheCopy_ShouldBlockOnlyThere()
    {
        Wall(_original, new Vector2Int(2, 2), new Vector2Int(1, 7));
        var before = Reached(_original);

        var copy = Copy(_original);
        Reached(copy).Should().BeEquivalentTo(before);
        Wall(copy, new Vector2Int(2, 0), new Vector2Int(1, 2));

        Reached(copy).Should().OnlyContain(position => position.X < 2);
        Reached(_original).Should().BeEquivalentTo(before);
        before.Should().Contain(new Vector2Int(8, 8), "past the open end of the wall");
    }

    //   0123
    // 0 S_W_ (down to 8)    the wall is taken from the original only
    [Fact]
    public void WhatIsRemovedFromTheOriginal_ShouldStayInTheCopy()
    {
        var wall = Wall(_original, new Vector2Int(2, 0), new Vector2Int(1, 9));
        var copy = Copy(_original);

        Remove(_original, wall);

        Reached(_original).Should().Contain(new Vector2Int(8, 8));
        Reached(copy).Should().OnlyContain(position => position.X < 2);
        Remove(copy, wall);
        Reached(copy).Should().BeEquivalentTo(Reached(_original));
    }

    //   0123
    // 3 _HH_    high ground added to the copy only
    // 4 _HH_
    [Fact]
    public void HighGround_ShouldBeOnlyWhereItWasAdded()
    {
        var copy = Copy(_original);
        var added = new List<Vector2Int>();
        copy.PointAdded += point => added.Add(point.Position);

        var tower = Wall(copy, new Vector2Int(1, 3), new Vector2Int(2, 2), update: false);
        copy.AddHighGround(tower, new Area(new Vector2Int(1, 3), new Vector2Int(2, 2)).ToList());
        copy.UpdateAround(tower);

        added.Should().HaveCount(4);
        copy.GetPointAt(new Vector2Int(1, 3), true, 1).Should().NotBeNull();
        _original.GetPointAt(new Vector2Int(1, 3), true, 1).Should().BeNull();
    }

    private static Pathfinding Copy(Pathfinding original) => new ObjectCopier(Rules).Copy(original);

    private static List<Vector2Int> Reached(Pathfinding pathfinding) => pathfinding
        .GetAvailablePoints(Vector2Int.Zero, 100, false, LowHighGroundConnector.Default, Team.Default, 1)
        .Select(point => point.Position).Distinct().ToList();

    private static Guid Wall(Pathfinding pathfinding, Vector2Int at, Vector2Int size, bool update = true)
    {
        var id = Guid.NewGuid();
        pathfinding.ClearCache();
        pathfinding.AddOrUpdateEntity(new PathfindingEntity(id, at, size, Team.Default, false, (_, _) => false,
            (_, _, _) => true, (_, _) => false));
        if (update)
            pathfinding.UpdateAround(id);
        return id;
    }

    private static void Remove(Pathfinding pathfinding, Guid id)
    {
        pathfinding.ClearCache();
        pathfinding.RemoveEntity(id);
    }

    private static Pathfinding NewPathfinding()
    {
        var pathfinding = new Pathfinding();
        pathfinding.Initialize(IterateVector2Int.Positions(MapSize).Select(position => (position, new Terrain(0))),
            new Configuration { MapSize = MapSize });
        pathfinding.IterateInitialization(0.01f);
        return pathfinding;
    }
}
