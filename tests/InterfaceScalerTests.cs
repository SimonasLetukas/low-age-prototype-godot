using FluentAssertions;
using Godot;

namespace LowAgeTests;

public class InterfaceScalerTests
{
    [Theory]
    [InlineData(2560, 1380, 2, 2)] // Maximized with a title bar
    [InlineData(3840, 2160, 2, 2)]
    [InlineData(3840, 2160, 1, 1)]
    [InlineData(1920, 1080, 2, 1)] // The panels would cover each other
    [InlineData(640, 360, 2, 1)]
    public void TheScale_ShouldBeTheOneChosen_AsFarAsTheWindowHasRoom(int width, int height, int chosen, int expected)
        => InterfaceScaler.ScaleFor(new Vector2I(width, height), chosen).Should().Be(expected);
}
