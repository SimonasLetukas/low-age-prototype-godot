using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core.Rules;

using Game = LowAgeCore.Game;

/// <summary>
/// Losing: a confirmed loss and losing through an effect.
/// </summary>
public class DefeatTests : GameTestBed
{
    [Fact]
    public void GameLost_ShouldDefeatThePlayer_DestroyTheirEntities_AndTellTheHost()
    {
        var own = PlacedUnit(CoreTestData.Revelators);
        var other = PlacedUnit(CoreTestData.Uee);

        Sut.Apply(new GameLostEvent { PlayerStableId = CoreTestData.Revelators.StableId }, Host)
            .Should().BeTrue();

        Sut.Defeat.IsDefeated(CoreTestData.Revelators).Should().BeTrue();
        Sut.Defeat.IsDefeated(CoreTestData.Uee).Should().BeFalse();
        own.Lifecycle.IsBeingDestroyed.Should().BeTrue();
        other.Lifecycle.IsBeingDestroyed.Should().BeFalse();
        Host.Log.Should().Equal("lost");
    }

    [Fact]
    public void Requests_ShouldNotBeSent_WhileASaveLoads()
    {
        var requested = new List<IGameEvent>();
        Sut.EventRequested += requested.Add;
        Sut.Events.Load([new ActionPhaseStartedEvent { Turn = 1 }]);

        Sut.Effects.RaiseGameLost(CoreTestData.Uee);

        requested.Should().BeEmpty("the save already holds the events this peer sent");
    }

    [Fact]
    public void GameOver_ShouldNeedALoss_EvenWithASingleTeam()
    {
        var alone = new Game(Content, [CoreTestData.Uee], CoreTestData.Uee);

        alone.Defeat.IsGameOver.Should().BeFalse("one team from the start is not a win");
    }

    [Fact]
    public void Defeat_ShouldBelongToTheGame_NotToThePlayersSharedWithOtherGames()
    {
        var otherGame = new Game(Content, [CoreTestData.Uee, CoreTestData.Revelators], CoreTestData.Revelators);

        Sut.Apply(new GameLostEvent { PlayerStableId = CoreTestData.Revelators.StableId }, Host);

        otherGame.Defeat.IsDefeated(CoreTestData.Revelators).Should().BeFalse();
    }

    [Fact]
    public void LosingThroughAnEffect_ShouldBeRequested_OnlyForThisPeersPlayer()
    {
        var requested = new List<IGameEvent>();
        Sut.EventRequested += requested.Add;

        Sut.Effects.RaiseGameLost(CoreTestData.Revelators);
        Sut.Effects.RaiseGameLost(CoreTestData.Uee);

        requested.Should().ContainSingle().Which.Should().BeOfType<GameLostEvent>()
            .Which.PlayerStableId.Should().Be(CoreTestData.Uee.StableId);
    }
}
