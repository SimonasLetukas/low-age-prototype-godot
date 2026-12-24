using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core.Rules;

using Game = LowAgeCore.Game;

/// <summary>
/// Losing: a confirmed loss, losing through an effect and losing with no entity left on the map.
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
    public void GameLost_ShouldDestroyThePlayersEntities_InTheSameOrderOnEveryPeer_ByInstanceId()
    {
        var ids = new[] { Guid.Parse("33333333-0000-0000-0000-000000000000"),
            Guid.Parse("11111111-0000-0000-0000-000000000000"), Guid.Parse("22222222-0000-0000-0000-000000000000") };
        foreach (var (id, index) in ids.Select((id, index) => (id, index))) // created in another order than by id
        {
            var unit = (LowAgeCore.Unit)Sut.Entities.Create(Plain, CoreTestData.Revelators, id);
            unit.ForceCandidate(new Vector2Int(index, 0), 1);
            unit.TryPlace();
        }

        var destroyed = new List<Guid>();
        Sut.Entities.EntityDestroyed += (entity, _, _) => destroyed.Add(entity.InstanceId);

        Sut.Apply(new GameLostEvent { PlayerStableId = CoreTestData.Revelators.StableId }, Host);

        destroyed.Should().Equal(ids.Order(), "the registry's order differs between peers (own entities are added "
                                              + "when placed, the others' when confirmed)");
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
    [Fact]
    public void NoEntityLeftOnTheMap_ShouldBeALoss_RequestedOnce_ForThisPeersPlayer()
    {
        var requested = Requested();
        var own = PlacedUnit(CoreTestData.Uee);
        PlacedUnit(CoreTestData.Revelators).Destroy(null);

        Sut.Defeat.CheckEntitiesLeft();
        requested.Should().BeEmpty("this peer's player still has an entity; the other player's peer asks for theirs");

        own.Destroy(null);
        Sut.Defeat.CheckEntitiesLeft();
        Sut.Defeat.CheckEntitiesLeft();

        requested.Should().ContainSingle().Which.Should().BeOfType<GameLostEvent>()
            .Which.PlayerStableId.Should().Be(CoreTestData.Uee.StableId);
    }

    [Fact]
    public void NoEntityLeftOnTheMap_ShouldNotBeALoss_BeforeThePlayerHadOne()
    {
        var requested = Requested();
        var candidate = (LowAgeCore.Unit)Sut.Entities.Create(Plain, CoreTestData.Uee, Guid.NewGuid());
        candidate.ForceCandidate(Vector2Int.Zero, 1);

        Sut.Defeat.CheckEntitiesLeft();

        requested.Should().BeEmpty("the game hasn't placed the player's starting entities yet");
    }

    [Fact]
    public void AnEntityOnTheMap_ShouldKeepThePlayerInTheGame_ButACandidateShouldNot()
    {
        var requested = Requested();
        var first = PlacedUnit(CoreTestData.Uee);
        var second = PlacedUnit(CoreTestData.Uee, at: new Vector2Int(1, 0));
        var candidate = (LowAgeCore.Unit)Sut.Entities.Create(Plain, CoreTestData.Uee, Guid.NewGuid());
        candidate.ForceCandidate(new Vector2Int(2, 0), 1);

        first.Destroy(null);
        Sut.Defeat.CheckEntitiesLeft();
        requested.Should().BeEmpty();

        second.Destroy(null);
        Sut.Defeat.CheckEntitiesLeft();
        requested.Should().ContainSingle("a candidate isn't on the map yet");
    }

    [Fact]
    public void LosingThroughAnEffect_AndWithNoEntityLeft_ShouldBeOneLoss()
    {
        var requested = Requested();
        PlacedUnit(CoreTestData.Uee).Destroy(null);

        Sut.Effects.RaiseGameLost(CoreTestData.Uee);
        Sut.Defeat.CheckEntitiesLeft();

        requested.Should().ContainSingle();
    }

    [Fact]
    public void NoEntityLeftOnTheMap_ShouldNotBeRequested_WhileASaveLoads_ButOnceItIsLoaded()
    {
        var requested = Requested();
        PlacedUnit(CoreTestData.Uee).Destroy(null);
        Sut.Events.Load([new ActionPhaseStartedEvent { Turn = 1 }]);

        Sut.Defeat.CheckEntitiesLeft();
        requested.Should().BeEmpty("the save already holds the events this peer sent");

        Sut.Events.ExecutePending(_ => { }, () => true, () => true);
        Sut.Defeat.CheckEntitiesLeft();
        requested.Should().ContainSingle();
    }

    private List<IGameEvent> Requested()
    {
        var requested = new List<IGameEvent>();
        Sut.EventRequested += requested.Add;
        return requested;
    }
}
