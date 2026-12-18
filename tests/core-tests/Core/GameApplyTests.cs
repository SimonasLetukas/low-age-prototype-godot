using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core;

using Game = LowAgeCore.Game;

/// <summary>
/// Applying game events to the core game: what it dispatches itself and what it hands to its host.
/// </summary>
public class GameApplyTests : GameTestBed
{
    [Fact]
    public void MapCreated_ShouldCreateTheMap_LetTheHostShowIt_ThenInitializeIt()
    {
        var game = new Game(Content, [CoreTestData.Uee, CoreTestData.Revelators], CoreTestData.Uee);
        var host = new FakeHost();
        var tilesAddedBeforeTheHostKnew = -1;
        host.MapCreated = () => tilesAddedBeforeTheHostKnew = game.Map!.Grid.GetTile(Vector2Int.Zero, false) is null 
            ? 0 : 1;

        game.Apply(new MapCreatedEvent("test", new Vector2Int(4, 4), [], GrassTiles(4)), host).Should().BeTrue();

        tilesAddedBeforeTheHostKnew.Should().Be(0, "the host's views see the tiles being added");
        game.Map!.Size.Should().Be(new Vector2Int(4, 4));
        game.MapView.Should().BeSameAs(host.MapView);
        game.Map.IsInitialized.Should().BeTrue();
        game.Map.Grid.GetTile(new Vector2Int(3, 3), false)!.Point.Should().NotBeNull();
        host.Log.Should().Equal("map");
    }

    [Fact]
    public void PlanningPhaseEnded_ShouldDestroyTheCancelledCandidates_AndEndThePhase()
    {
        var candidate = (LowAgeCore.Unit)Sut.Entities.Create(Plain,
            CoreTestData.Uee, Guid.NewGuid());
        candidate.ForceCandidate(Vector2Int.Zero, 1);
        var placed = PlacedUnit(CoreTestData.Uee);
        var ended = new List<TurnPhase>();
        Sut.Turns.WhenPhaseEnded += (_, phase) => ended.Add(phase);

        Sut.Apply(new PlanningPhaseEndedResponseEvent
        {
            CancelledCandidateEntities = [candidate.InstanceId, placed.InstanceId]
        }, Host);

        candidate.Lifecycle.IsBeingDestroyed.Should().BeTrue();
        placed.Lifecycle.IsBeingDestroyed.Should().BeFalse("only candidates are cancelled");
        ended.Should().Equal(TurnPhase.Planning);
    }

    [Fact]
    public void ActionPhaseStarted_ShouldAdvanceTheTurnFlow()
    {
        Sut.Apply(new ActionPhaseStartedEvent { Turn = 1 }, Host);

        Sut.Turns.CurrentPhase.Should().Be(TurnPhase.Planning, "the empty action phase ends right away");
        Sut.Turns.CurrentTurn.Should().Be(2, "action phase 1 ended into planning phase 2");
    }

    [Fact]
    public void InitializationCompleted_ShouldSetTheGameId_AndTellTheHost()
    {
        var gameId = Guid.NewGuid();

        Sut.Apply(new InitializationCompletedEvent { RandomSeed = 42, GameId = gameId }, Host);

        Sut.GameId.Should().Be(gameId);
        Sut.Random.Seed.Should().Be(42);
        Host.Log.Should().Equal("initialized");
    }

    [Fact]
    public void InitializationCompleted_ShouldSwitchToTheSessionsOptions_WhenItCarriesThem()
    {
        Sut.Options.UseLineOfSight.Should().BeTrue("the peer's own options (the defaults here)");

        Sut.Apply(new InitializationCompletedEvent { RandomSeed = 1, GameId = Guid.NewGuid(),
            Options = new GameOptions(UseLineOfSight: false, AllowSameTeamCombat: true) }, Host);

        Sut.Options.UseLineOfSight.Should().BeFalse();
        Sut.Options.AllowSameTeamCombat.Should().BeTrue();
    }

    [Fact]
    public void InitializationCompleted_WithoutOptions_ShouldKeepThePeersOwn()
    {
        Sut.Apply(new InitializationCompletedEvent { RandomSeed = 1, GameId = Guid.NewGuid() }, Host);

        Sut.Options.UseLineOfSight.Should().BeTrue();
    }

    [Fact]
    public void LocalPlayer_ShouldExist_OnlyForAPerspective()
    {
        Sut.LocalPlayer!.Player.Should().Be(CoreTestData.Uee);
        new Game(Content, [CoreTestData.Uee, CoreTestData.Revelators], null).LocalPlayer.Should().BeNull();
    }

    [Fact]
    public void ServerOnlyEvents_ShouldNotBeApplied()
    {
        Sut.Apply(new AbilityExecutionCompletedEvent { PlayerStableId = 1, AbilityExecutionRequestedEventId = Guid.NewGuid() },
            Host).Should().BeFalse();

        Host.Log.Should().BeEmpty();
    }
}
