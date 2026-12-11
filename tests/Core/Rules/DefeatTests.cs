using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core.Rules;

using Game = LowAgeCore.Game;

/// <summary>
/// Losing: a confirmed loss and losing through an effect.
/// </summary>
[Collection(SharedRandomCollection.Name)]
public class DefeatTests : GameTestBed
{
    [Fact]
    public void GameLost_ShouldDefeatThePlayer_DestroyTheirEntities_AndTellTheHost()
    {
        var own = PlacedUnit(CoreTestData.Revelators);
        var other = PlacedUnit(CoreTestData.Uee);

        try
        {
            Sut.Apply(new GameLostEvent { PlayerStableId = CoreTestData.Revelators.StableId }, Host)
                .Should().BeTrue();

            CoreTestData.Revelators.Defeated.Should().BeTrue();
            own.Lifecycle.IsBeingDestroyed.Should().BeTrue();
            other.Lifecycle.IsBeingDestroyed.Should().BeFalse();
            Host.Log.Should().Equal("lost");
        }
        finally
        {
            CoreTestData.Revelators.Defeated = false;
        }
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
