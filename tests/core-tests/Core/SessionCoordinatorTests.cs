using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core;

/// <summary>
/// The server's side of a session: map creation with starting areas, the initialization handshake, coordination, and
/// following a loading save without raising anything; maps read from text grids.
/// </summary>
public class SessionCoordinatorTests
{
    private readonly List<IGameEvent> _raised = [];
    private bool _loading;
    private IList<int> _players = [0, 1];

    private SessionCoordinator Create(int seed = 42)
    {
        var sut = new SessionCoordinator(() => _players, () => _loading, new SharedRandom(seed));
        sut.EventRaised += _raised.Add;
        return sut;
    }

    [Fact]
    public void TextGrid_ShouldGiveTheTiles_AndStartingAreas_ReservedByDigit_OrFree()
    {
        var map = MapDefinition.FromTextGrid("""
            00..**
            00.^**
            .~sc..
            """);

        map.Size.Should().Be(new Vector2Int(6, 3));
        map.Tiles.Should().HaveCount(18);
        map.Tiles.Should().Contain((new Vector2Int(3, 1), TileId.Mountains));
        map.Tiles.Should().Contain((new Vector2Int(1, 2), TileId.Marsh));
        map.Tiles.Should().Contain((new Vector2Int(2, 2), TileId.Scraps));
        map.Tiles.Should().Contain((new Vector2Int(3, 2), TileId.Celestium));
        map.Tiles.Should().Contain((new Vector2Int(0, 0), TileId.Grass), "start tiles are grass");
        map.StartingAreas.Should().BeEquivalentTo([
            new StartingArea(new Area(new Vector2Int(0, 0), new Vector2Int(2, 2)), 0),
            new StartingArea(new Area(new Vector2Int(4, 0), new Vector2Int(2, 2)))
        ]);
    }

    [Fact]
    public void TextGrid_ShouldRefuse_UnknownCharacters_AndRaggedRows()
    {
        FluentActions.Invoking(() => MapDefinition.FromTextGrid("..x")).Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => MapDefinition.FromTextGrid("...\n..")).Should().Throw<ArgumentException>();
    }

    [Fact]
    public void CreateMap_ShouldGiveReservedAreas_ThenShuffleTheFreeOnes_TheSameForTheSameSeed()
    {
        _players = [0, 1, 2];
        var map = MapDefinition.FromTextGrid("""
            1.**.**
            ..**.**
            """);

        Create(seed: 7).CreateMap(map);
        Create(seed: 7).CreateMap(map);

        var created = _raised.OfType<MapCreatedEvent>().ToList();
        created.Should().HaveCount(2);
        created[0].StartingPositions[1].Should().Be(new Area(new Vector2Int(0, 0), new Vector2Int(1, 1)));
        created[0].StartingPositions.Keys.Should().BeEquivalentTo([0, 1, 2]);
        created[1].StartingPositions.Should().BeEquivalentTo(created[0].StartingPositions);
        created[0].Tiles.Should().HaveCount(14);
    }

    [Fact]
    public void Initialization_ShouldComplete_Once_WhenEveryPlayersPeerFinishedInitializing()
    {
        var sut = Create(seed: 42);
        sut.Options = new GameOptions(DeterministicInitiative: true);

        sut.HandleEvent(new ClientFinishedInitializingEvent(0)).Should().BeTrue();
        _raised.Should().BeEmpty();
        sut.HandleEvent(new ClientFinishedInitializingEvent(1));
        sut.HandleEvent(new ClientFinishedInitializingEvent(1));

        var completed = _raised.Should().ContainSingle().Which.Should().BeOfType<InitializationCompletedEvent>().Subject;
        completed.RandomSeed.Should().Be(42);
        completed.Options.Should().Be(new GameOptions(DeterministicInitiative: true), "the starting player's");
        sut.HandleEvent(completed);
        sut.GameId.Should().Be(completed.GameId);
    }

    [Fact]
    public void WhileASaveLoads_ItShouldFollowTheSavedEvents_WithoutRaisingAnything()
    {
        var sut = Create();
        _loading = true;

        sut.HandleEvent(new ClientFinishedInitializingEvent(0));
        sut.HandleEvent(new ClientFinishedInitializingEvent(1));
        sut.HandleEvent(new PlanningPhaseEndedRequestEvent { Turn = 0, PlayerStableId = 0, CandidateEntities = [] });
        sut.HandleEvent(new PlanningPhaseEndedRequestEvent { Turn = 0, PlayerStableId = 1, CandidateEntities = [] });

        _raised.Should().BeEmpty();
    }

    [Fact]
    public void TurnEvents_ShouldBeCoordinated_ByItsTurnCoordinator()
    {
        var sut = Create();

        sut.HandleEvent(new PlanningPhaseEndedRequestEvent { Turn = 0, PlayerStableId = 0, CandidateEntities = [] });
        sut.HandleEvent(new PlanningPhaseEndedRequestEvent { Turn = 0, PlayerStableId = 1, CandidateEntities = [] });

        _raised.Should().ContainSingle().Which.Should().BeOfType<PlanningPhaseEndedResponseEvent>();
        sut.HandleEvent(new GameLostEvent { PlayerStableId = 0 }).Should().BeFalse("nothing to coordinate");
    }
}
