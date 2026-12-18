using FluentAssertions;
using LowAgeCommon;
using MultipurposePathfinding;

namespace LowAgeTests.Core;

using Ascendable = LowAgeCore.Ascendable;
using HighGround = LowAgeCore.HighGround;

/// <summary>
/// High ground provided by entities' behaviours, and where units can move on and through entities.
/// </summary>
public class HighGroundTests
{
    private static readonly Team Allies = new(1);
    private static Team Enemies => CoreTestData.Revelators.Team;

    private static LowAgeCore.Unit Unit(Player player, Vector2Int at) =>
        new(TestBlueprints.Unit(), player, Guid.NewGuid())
        {
            PrimaryPosition = at
        };

    private static LowAgeCore.Structure Structure(Vector2Int at)
    {
        var blueprint = TestBlueprints.Structure(size: new Vector2Int(2, 2));
        return new LowAgeCore.Structure(blueprint, CoreTestData.Uee, Guid.NewGuid()) { PrimaryPosition = at };
    }

    private static Point PointAt(Vector2Int position, bool highGround) => new()
    {
        Id = position.X * 100 + position.Y, Position = position, HighGroundAscensionLevel = 0,
        IsHighGround = highGround
    };

    private static Data.HighGround TopLeftHighGround() => new(new BehaviourId("test-high-ground"), "", "",
        [new Area(Vector2Int.Zero, Vector2Int.One)]);

    [Fact]
    public void HighGround_ShouldProvideItsAreaOnTheOwner()
    {
        var owner = Structure(new Vector2Int(3, 4));
        var sut = new HighGround(TopLeftHighGround());

        owner.ApplyBehaviour(sut, null, false);

        sut.LevelByLocalPosition.Keys.Should().Equal(Vector2Int.Zero);
        sut.LevelByPosition.Keys.Should().Equal(new Vector2Int(3, 4));
        owner.ProvidesHighGround.Should().BeTrue();
    }

    [Fact]
    public void Levels_ShouldBeNamedByTheirPlaceInTheData_WhicheverWayTheOwnerFaces()
    {
        var owner = Structure(new Vector2Int(3, 4));
        owner.RotateClockwise();
        var sut = new Ascendable(new Data.Ascendable(new BehaviourId("test-ascendable"), "", "",
            [new Area(Vector2Int.Zero, Vector2Int.One), new Area(new Vector2Int(1, 0), Vector2Int.One)],
            closingEnabled: false));

        owner.ApplyBehaviour(sut, null, false);

        sut.LevelByPosition.Should().Equal(new Dictionary<Vector2Int, int>
        {
            [new Vector2Int(4, 4)] = 0, [new Vector2Int(4, 5)] = 1
        });
        sut.LeveledPositions.Select(positions => positions.Single()).Should()
            .Equal(new Vector2Int(4, 4), new Vector2Int(4, 5));
    }

    [Fact]
    public void HighGround_ShouldRotateWithItsOwner()
    {
        var owner = Structure(Vector2Int.Zero);
        owner.RotateClockwise();
        var sut = new HighGround(TopLeftHighGround());

        owner.ApplyBehaviour(sut, null, false);

        sut.LevelByLocalPosition.Keys.Should().NotContain(Vector2Int.Zero,
            "the top-left corner moved when the structure was rotated");
    }

    [Fact]
    public void Entity_ShouldBeMovedOnOnlyAtItsHighGround_OrOutsideIt()
    {
        var owner = Structure(new Vector2Int(3, 4));
        owner.ApplyBehaviour(new HighGround(TopLeftHighGround()), null, false);
        var walkable = owner.Footprint.WalkablePositionsAt(owner.PrimaryPosition).ToHashSet();

        owner.CanBeMovedOnAt(PointAt(new Vector2Int(3, 4), highGround: true), Allies).Should().BeTrue();
        owner.CanBeMovedOnAt(PointAt(new Vector2Int(20, 20), highGround: false), Allies).Should().BeTrue();

        var insideWithoutHighGround = owner.OccupyingPositions
            .First(p => p != new Vector2Int(3, 4) && walkable.Contains(p) is false);
        owner.CanBeMovedOnAt(PointAt(insideWithoutHighGround, highGround: false), Allies).Should().BeFalse();
        owner.CanBeMovedThroughAt(PointAt(insideWithoutHighGround, highGround: false), Allies).Should().BeFalse();
    }

    [Fact]
    public void Units_ShouldOnlyLetAlliesThrough()
    {
        var unit = Unit(CoreTestData.Uee, Vector2Int.Zero);
        var point = PointAt(Vector2Int.Zero, false);

        unit.CanBeMovedThroughAt(point, CoreTestData.Uee.Team).Should().BeTrue();
        unit.CanBeMovedThroughAt(point, CoreTestData.Revelators.Team).Should().BeFalse();
    }

    [Fact]
    public void ClosedAscendable_ShouldOnlyLetAlliesUpFromTheLowGround()
    {
        var owner = Structure(Vector2Int.Zero);
        var sut = new Ascendable(new Data.Ascendable(new BehaviourId("test-ascendable"), "", "",
            [new Area(Vector2Int.Zero, Vector2Int.One)],
            closingEnabled: true));
        owner.ApplyBehaviour(sut, null, false);
        var lowGround = PointAt(new Vector2Int(0, 1), false);
        var path = PointAt(Vector2Int.Zero, true);

        sut.AllowsConnectionBetweenPoints(lowGround, path, owner.Player.Team).Should().BeTrue();
        sut.AllowsConnectionBetweenPoints(lowGround, path, Enemies).Should().BeFalse();
        sut.AllowsConnectionBetweenPoints(PointAt(new Vector2Int(1, 1), true), path, Enemies).Should().BeTrue(
            "anyone already on the high ground can continue");
        owner.AllowsConnectionBetweenPoints(lowGround, path, Enemies).Should().BeFalse();
    }
}
