using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core;

using Game = LowAgeCore.Game;

/// <summary>
/// The core game root: one per perspective, with its own state.
/// </summary>
public class GameTests
{
    private static readonly Blueprint Content = new TestContent().With(TestBlueprints.Unit()).Build();

    private static readonly List<Player> Players = [CoreTestData.Uee, CoreTestData.Revelators];

    [Fact]
    public void New_ShouldHoldItsPerspective_AndStateForEveryPlayer()
    {
        var sut = new Game(Content, Players, CoreTestData.Uee)
        {
            GameId = Guid.NewGuid(),
            MapSize = new Vector2Int(10, 12)
        };

        sut.Perspective.Should().Be(CoreTestData.Uee);
        sut.Players.Should().Equal(Players);
        sut.Content.Should().BeSameAs(Content);
        sut.Resources.GetCurrentPlayerStockpile(CoreTestData.Revelators).Should().NotBeNull();
        sut.Entities.Should().NotBeNull();
        sut.MapSize.Should().Be(new Vector2Int(10, 12));
        sut.LoadingSavedGame.Should().BeFalse();
    }

    [Fact]
    public void GamesOfDifferentPerspectives_ShouldNotShareState()
    {
        var uee = new Game(Content, Players, CoreTestData.Uee);
        var revelators = new Game(Content, Players, CoreTestData.Revelators);
        var server = new Game(Content, Players, null);

        uee.Resources.Should().NotBeSameAs(revelators.Resources);
        uee.Research.Should().NotBeSameAs(revelators.Research);
        uee.Entities.Should().NotBeSameAs(revelators.Entities);
        server.Perspective.Should().BeNull();
    }
}
