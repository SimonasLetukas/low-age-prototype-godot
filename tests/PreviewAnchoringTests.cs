using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests;

public class PreviewAnchoringTests
{
    [Fact]
    public void TheTopMostTile_ShouldBeTheHighestOnTheScreen_AndTheLeftmostOfThose()
    {
        PreviewAnchoring.TopMost(new Area(3, 3, 3, 3).ToList()).Should().Be(new Vector2Int(3, 3));
        PreviewAnchoring.TopMost([new Vector2Int(5, 4), new Vector2Int(4, 5), new Vector2Int(5, 5)]).Should()
            .Be(new Vector2Int(4, 5), "both are as high, (4, 5) is drawn further left");
    }

    [Fact]
    public void AOneTileFirstLayer_ShouldSitOnTheAnchor()
        => PreviewAnchoring.Centre(new Vector2Int(2, 7), new Vector2Int(10, 10), [new Vector2Int(10, 10)]).Should()
            .Be(new Vector2Int(2, 7));

    [Fact]
    public void ALargerFirstLayer_ShouldHaveItsTopMostTileOnTheAnchor()
        => PreviewAnchoring.Centre(new Vector2Int(2, 7), new Vector2Int(10, 10), new Area(9, 9, 3, 3).ToList())
            .Should().Be(new Vector2Int(3, 8), "a 3×3 around its centre starts one tile up and left");

    [Fact]
    public void AnEmptyFirstLayer_ShouldLeaveTheAnchorAsTheCentre()
        => PreviewAnchoring.Centre(new Vector2Int(2, 7), new Vector2Int(10, 10), []).Should()
            .Be(new Vector2Int(2, 7));
}
