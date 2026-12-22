using FluentAssertions;
using Godot;
using Area = LowAgeCommon.Area;

namespace LowAgeTests;

public class PatchChangeTests
{
    [Fact]
    public void Appearing_ShouldBringTheWholeAreaInFromItsCentre()
    {
        var sut = new PatchChange(null, new Area(4, 4, 1, 1));

        sut.Grows.Should().BeTrue();
        sut.Drawn.Should().Be(new Area(4, 4, 1, 1));
        sut.Kept.Should().BeNull();
        sut.Centre.Should().Be(new Vector2(4.5f, 4.5f));
        sut.Radius.Should().Be((0f, 0.5f));
        sut.Scale.Should().Be((0f, 1f));
        sut.Opacity.Should().Be((0f, 1f));
    }

    [Fact]
    public void Growing_ShouldKeepThePreviousArea_AndBringTheRestInFromItsEdge()
    {
        var sut = new PatchChange(new Area(4, 4, 1, 1), new Area(3, 3, 3, 3));

        sut.Grows.Should().BeTrue();
        sut.Drawn.Should().Be(new Area(3, 3, 3, 3));
        sut.Kept.Should().Be((new Vector2(4, 4), new Vector2(5, 5)));
        sut.Radius.Should().Be((0.5f, 1.5f));
        sut.Scale.Start.Should().BeApproximately(1 / 3f, 0.0001f);
    }

    [Fact]
    public void GrowingAtTheMapsEdge_ShouldStartWhereThePreviousAreaReaches()
    {
        var sut = new PatchChange(new Area(0, 4, 1, 1), new Area(0, 3, 2, 3));

        sut.Centre.Should().Be(new Vector2(1, 4.5f));
        sut.Radius.Should().Be((1f, 1.5f));
    }

    [Fact]
    public void Disappearing_ShouldTakeTheWholeAreaAwayToItsCentre()
    {
        var sut = new PatchChange(new Area(3, 3, 3, 3), null);

        sut.Grows.Should().BeFalse();
        sut.Drawn.Should().Be(new Area(3, 3, 3, 3));
        sut.Kept.Should().BeNull();
        sut.Radius.Should().Be((1.5f, 0f));
        sut.Scale.Should().Be((1f, 0f));
        sut.Opacity.Should().Be((1f, 0f));
    }

    [Fact]
    public void Shrinking_ShouldDrawThePreviousArea_AndKeepTheNextOne()
    {
        var sut = new PatchChange(new Area(3, 3, 3, 3), new Area(4, 4, 1, 1));

        sut.Grows.Should().BeFalse();
        sut.Drawn.Should().Be(new Area(3, 3, 3, 3));
        sut.Kept.Should().Be((new Vector2(4, 4), new Vector2(5, 5)));
        sut.Radius.Should().Be((1.5f, 0.5f));
    }
}
