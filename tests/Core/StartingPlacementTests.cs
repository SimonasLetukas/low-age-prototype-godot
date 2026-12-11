using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core;

/// <summary>
/// Where a player's starting entities go and which way they face.
/// </summary>
public class StartingPlacementTests
{
    [Theory]
    [InlineData(0, 4, IsometricRotation.BottomRight)]
    [InlineData(8, 4, IsometricRotation.TopLeft)]
    [InlineData(4, 0, IsometricRotation.BottomLeft)]
    [InlineData(4, 8, IsometricRotation.TopRight)]
    [InlineData(4, 4, IsometricRotation.TopRight)]
    public void Facing_ShouldTurnTowardsTheMapCentre(float areaX, float areaY, IsometricRotation expected)
    {
        StartingPlacement.Facing((4, 4), (areaX, areaY)).Should().Be(expected);
    }

    [Fact]
    public void MapAndAreaCentres_ShouldBeInTheMiddle()
    {
        StartingPlacement.MapCenter(new Vector2Int(10, 6)).Should().Be((4.5f, 2.5f));
        StartingPlacement.AreaCenter(new Area(new Vector2Int(2, 2), new Vector2Int(3, 4))).Should().Be((3.5f, 4f));
    }

    [Fact]
    public void Positions_ShouldBeOrderedFarthestFromTheMapCentre_ThenClosestToTheArea_ThenByXAndY()
    {
        var positions = new[] { new Vector2Int(1, 1), new Vector2Int(0, 1), new Vector2Int(1, 0), 
            new Vector2Int(0, 0) };

        StartingPlacement.OrderedFarthestFromMapCenter(positions, (5, 5), (1, 1)).Should().Equal(
            new Vector2Int(0, 0), new Vector2Int(0, 1), new Vector2Int(1, 0), new Vector2Int(1, 1));
    }
}
