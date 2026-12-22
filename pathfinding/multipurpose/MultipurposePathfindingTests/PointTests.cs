using FluentAssertions;
using LowAgeCommon;
using MultipurposePathfinding;
using Newtonsoft.Json;

namespace MultipurposePathfindingTests;

public class PointTests
{
    [Fact]
    public void IsImpassible_ShouldReturnTrue_WhenOriginalTerrainHasInfiniteWeight()
    {
        var config = new Configuration();
        var point = new Point
        {
            Id = 0,
            Position = Vector2Int.One,
            HighGroundAscensionLevel = 0,
            IsHighGround = false,
            ConnectedToLowGround = false,
            IsImpassable = false,
            OriginalTerrainIndex = 1,
            Configuration = config
        };

        point.IsImpassable.Should().BeTrue();
    }
    
    [Fact]
    public void IsImpassible_ShouldReturnTrue_WhenItWasSetAsTrue()
    {
        var config = new Configuration();
        var point = new Point
        {
            Id = 0,
            Position = Vector2Int.One,
            HighGroundAscensionLevel = 0,
            IsHighGround = false,
            ConnectedToLowGround = false,
            IsImpassable = true,
            OriginalTerrainIndex = 0,
            Configuration = config
        };

        point.IsImpassable.Should().BeTrue();
    }
    
    [Fact]
    public void IsImpassible_ShouldReturnFalse_WhenItWasSetAsFalseAndTerrainWeightIsNotInfinite()
    {
        var config = new Configuration();
        var point = new Point
        {
            Id = 0,
            Position = Vector2Int.One,
            HighGroundAscensionLevel = 0,
            IsHighGround = false,
            ConnectedToLowGround = false,
            IsImpassable = false,
            OriginalTerrainIndex = 0,
            Configuration = config
        };

        point.IsImpassable.Should().BeFalse();
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(0, true)]
    [InlineData(0, false)]
    public void APoint_ShouldSurviveASerializationRoundTrip_WithItsTerrainAndImpassability(int terrain,
        bool setImpassable)
    {
        var config = new Configuration();
        // As the graph gives its points: weights for the impassable and high ground indexes too
        config.TerrainWeights[config.ImpassableIndex] = float.PositiveInfinity;
        config.TerrainWeights[config.HighGroundIndex] = 1.0f;
        var point = new Point
        {
            Id = 3,
            Position = Vector2Int.One,
            HighGroundAscensionLevel = 0,
            IsHighGround = false,
            IsImpassable = setImpassable,
            OriginalTerrainIndex = terrain,
            Configuration = config
        };

        var json = JsonConvert.SerializeObject(point);
        var read = JsonConvert.DeserializeObject<Point>(json)!;

        JsonConvert.SerializeObject(read).Should().Be(json);
        read.IsImpassable.Should().Be(point.IsImpassable);
        read.CalculatedTerrainIndex.Should().Be(point.CalculatedTerrainIndex);
    }
}
