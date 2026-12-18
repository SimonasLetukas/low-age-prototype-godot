using FluentAssertions;
using LowAgeVisualData;

namespace LowAgeTests.Core;

/// <summary>Which tiles an image has in a layout.</summary>
public class TileLayoutTests
{
    private static readonly TileLayoutId Id = new("test-layout");

    private static readonly TileLayout Sut = new(Id, TileMatch.Sides,
        Block: [[TileConnections.TopLeft, null]], Centre: TileConnections.Sides);

    private static TileLook Look(int centres, IList<float>? weights = null) => new("test.png", Id, centres, weights);

    [Fact]
    public void Tiles_ShouldBeTheBlocksSideBySide_WithTheCentreTilesBelow()
        => Sut.TilesOf(Look(centres: 5), columns: 4, rows: 3).Should().Equal(
            new LookTile(0, 0, TileConnections.TopLeft, 1),
            new LookTile(2, 0, TileConnections.TopLeft, 1),
            new LookTile(0, 1, TileConnections.Sides, 1),
            new LookTile(1, 1, TileConnections.Sides, 1),
            new LookTile(2, 1, TileConnections.Sides, 1),
            new LookTile(3, 1, TileConnections.Sides, 1),
            new LookTile(0, 2, TileConnections.Sides, 1));

    [Fact]
    public void CentreTiles_ShouldHaveTheWeightsOfTheLook()
        => Sut.TilesOf(Look(centres: 2, weights: [0.5f, 2]), columns: 2, rows: 2)
            .Where(tile => tile.Connections is TileConnections.Sides)
            .Select(tile => tile.Weight).Should().Equal(0.5f, 2);

    [Theory]
    [InlineData(3, 2)] // half a block
    [InlineData(2, 1)] // no row for the centre tiles
    [InlineData(2, 3)] // a row without tiles
    public void AnImageWhichDoesNotFit_ShouldBeRefused(int columns, int rows)
    {
        var act = () => Sut.TilesOf(Look(centres: 1), columns, rows);

        act.Should().Throw<ArgumentException>().WithMessage("test.png*test-layout*");
    }

    [Fact]
    public void WeightsForOtherTiles_ShouldBeRefused()
    {
        var act = () => Sut.TilesOf(Look(centres: 2, weights: [1]), columns: 2, rows: 2);

        act.Should().Throw<ArgumentException>().WithMessage("*1 weights for 2 centre tiles*");
    }
}
