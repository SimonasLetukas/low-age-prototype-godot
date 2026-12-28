using FluentAssertions;
using LowAgeCommon;
using MultipurposePathfinding;

namespace LowAgeTests.Core;

/// <summary>
/// Entities occupying the core grid's tiles, and where actors see from.
/// </summary>
public class OccupationTests
{
    private readonly TileGrid _grid = new(new Vector2Int(4, 4), TestContent.DefaultTiles);

    public OccupationTests()
    {
        foreach (var position in IterateVector2Int.Positions(new Vector2Int(4, 4)))
        {
            _grid.AddGroundTile(position, TileId.Grass);
            _grid.SetPoint(new Point { Id = position.X * 4 + position.Y, Position = position,
                HighGroundAscensionLevel = 0, IsHighGround = false });
        }
    }

    private static LowAgeCore.Unit Unit(Vector2Int at) =>
        new(TestBlueprints.Unit(vision: 4), CoreTestData.Uee, Guid.NewGuid())
        {
            PrimaryPosition = at
        };

    [Fact]
    public void AddOccupation_ShouldOccupyTheEntitysTiles_OnlyOnce()
    {
        var unit = Unit(new Vector2Int(1, 1));

        _grid.AddOccupation(unit).Should().ContainSingle().Which.Position.Should().Be(new Vector2Int(1, 1));
        _grid.AddOccupation(unit).Should().BeEmpty("it already occupies its tile");

        _grid.GetTile(new Vector2Int(1, 1), false)!.GetOccupants().Should().Equal(unit);
    }

    [Fact]
    public void RemoveOccupation_ShouldFreeTheEntitysTiles()
    {
        var unit = Unit(new Vector2Int(2, 0));
        _grid.AddOccupation(unit);

        _grid.RemoveOccupation(unit).Should().ContainSingle();

        _grid.GetTile(new Vector2Int(2, 0), false)!.IsOccupied().Should().BeFalse();
    }

    [Fact]
    public void AUnitOnHighGround_ShouldOccupyTheHighGroundTile()
    {
        var position = new Vector2Int(3, 3);
        var highGround = _grid.EnsureHighGroundTile(position).Tile;
        highGround.Point = new Point { Id = 100, Position = position, HighGroundAscensionLevel = 0, IsHighGround = true };
        var unit = Unit(position);
        unit.IsPointOnHighGround = true;

        _grid.AddOccupation(unit).Should().Equal(highGround);
        _grid.GetTile(position, false)!.IsOccupied().Should().BeFalse();
    }

    [Fact]
    public void GetVision_ShouldSeeFromTheOccupiedPositionsAndAlongThePath_WithTheVisionRange()
    {
        var unit = Unit(new Vector2Int(1, 1));

        var vision = unit.GetVision([new VisionSource(new Vector2Int(1, 2), true),
            new VisionSource(new Vector2Int(1, 1), false)]);

        vision.Should().NotBeNull();
        vision!.Value.From.Should().BeEquivalentTo([new VisionSource(new Vector2Int(1, 1), false),
            new VisionSource(new Vector2Int(1, 2), true)]);
        vision.Value.Range.Should().Be((int)unit.Stats.Vision!.CurrentAmount);
    }
}
