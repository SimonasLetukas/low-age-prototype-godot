using FluentAssertions;
using Godot;

namespace LowAgeTests;

public class InterfaceScalerTests
{
    [Theory]
    [InlineData(2560, 1380, 2, 2)] // Maximized with a title bar
    [InlineData(3840, 2160, 2, 2)]
    [InlineData(3840, 2160, 1, 1)]
    [InlineData(2350, 1300, 2, 1.75f)] // Inside the editor
    [InlineData(1920, 1080, 2, 1.5f)]
    [InlineData(1280, 720, 2, 1)]
    [InlineData(640, 360, 2, 1)]
    public void TheScale_ShouldBeTheOneChosen_AsFarAsTheWindowHasRoom(int width, int height, int chosen, float expected)
        => InterfaceScaler.ScaleFor(new Vector2I(width, height), chosen).Should().Be(expected);

    [Theory]
    [InlineData(1280, 720, 3456, 2100, 2, 2560, 1440)]
    [InlineData(1280, 720, 1920, 1040, 2, 1920, 1040)] // As far as the screen allows
    [InlineData(1280, 720, 3456, 2100, 1, 1280, 720)]
    [InlineData(3000, 1000, 3456, 2100, 2, 3000, 1440)] // Never smaller
    [InlineData(1280, 720, 0, 0, 2, 1280, 720)] // Without a screen
    public void TheWindow_ShouldGrowToMakeRoom_AsFarAsTheScreenAllows(int width, int height, int screenWidth,
        int screenHeight, int chosen, int expectedWidth, int expectedHeight)
        => InterfaceScaler.SizeFor(new Vector2I(width, height), new Vector2I(screenWidth, screenHeight), chosen)
            .Should().Be(new Vector2I(expectedWidth, expectedHeight));
}
