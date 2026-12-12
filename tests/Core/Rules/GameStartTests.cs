using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core.Rules;

/// <summary>
/// A peer's own part of starting a game: acknowledging its map, placing its player's starting entities and ending
/// turn 0, all through the game's requests (none while a save loads).
/// </summary>
public class GameStartTests : GameTestBed
{
    private readonly List<IGameEvent> _requested = [];

    public GameStartTests() => Sut.EventRequested += _requested.Add;

    private void CreateMap() => Sut.Apply(new MapCreatedEvent("", new Vector2Int(MapSize, MapSize),
        new Dictionary<int, Area>
        {
            [CoreTestData.Uee.StableId] = new(new Vector2Int(0, 0), new Vector2Int(4, 4)),
            [CoreTestData.Revelators.StableId] = new(new Vector2Int(4, 4), new Vector2Int(4, 4))
        }, GrassTiles(MapSize)), Host);

    [Fact]
    public void InitializationCompleted_ShouldPlaceTheStartingEntities_ThenEndTurnZero()
    {
        CreateMap();

        Sut.Apply(new InitializationCompletedEvent { RandomSeed = 1, GameId = Guid.NewGuid() }, Host);

        _requested.Select(e => e.GetType().Name).Should().Equal(nameof(EntityPlacedRequestEvent),
            nameof(EntityPlacedRequestEvent), nameof(PlanningPhaseEndedRequestEvent));
        _requested.OfType<EntityPlacedRequestEvent>().Should().OnlyContain(e =>
            e.MapPosition.X < 4 && e.MapPosition.Y < 4, "inside the player's starting area");
        _requested.OfType<PlanningPhaseEndedRequestEvent>().Single().CandidateEntities.Should().HaveCount(2);
    }

    [Fact]
    public void WhileASaveLoads_TheGame_ShouldNotStartAgain_NorSendRequests()
    {
        Sut.Events.Load([new ActionPhaseStartedEvent { Turn = 1 }]);
        CreateMap();

        Sut.Apply(new InitializationCompletedEvent { RandomSeed = 1, GameId = Guid.NewGuid() }, Host);
        Sut.ConfirmMapReady();

        _requested.Should().BeEmpty();
        Sut.Entities.GetCandidates().Should().BeEmpty("the save already holds the starting entities");
    }

    [Fact]
    public void ConfirmMapReady_ShouldTellTheServer_ThisPlayerFinishedInitializing()
    {
        Sut.ConfirmMapReady();

        _requested.Should().ContainSingle().Which.Should().BeOfType<ClientFinishedInitializingEvent>()
            .Which.PlayerStableId.Should().Be(CoreTestData.Uee.StableId);
    }

    [Fact]
    public void TheTurnFlowsRequests_ShouldBeSent_ThroughTheGame()
    {
        Sut.LocalPlayer!.EndTurn();

        _requested.Should().ContainSingle().Which.Should().BeOfType<PlanningPhaseEndedRequestEvent>();
    }
}
