using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core.Rules;

/// <summary>
/// When a game is saved (each planning phase's start, not while loading) and what its save holds.
/// </summary>
public class SavingTests : GameTestBed
{
    [Fact]
    public void ASave_ShouldBeDue_AtEachPlanningPhasesStart_ButNotWhileASaveLoads()
    {
        var due = 0;
        Sut.SaveDue += () => due++;

        Sut.Apply(new ActionPhaseStartedEvent { Turn = 1 }, Host);
        due.Should().Be(1, "the empty action phase ended into the next planning phase");

        Sut.Events.Load([new ActionPhaseStartedEvent { Turn = 2 }]);
        Sut.Apply(new ActionPhaseStartedEvent { Turn = 2 }, Host);
        due.Should().Be(1);
    }

    [Fact]
    public void ASave_ShouldHold_ThePlayers_EveryEventInOrder_TheMapAndTheVersions()
    {
        var events = new IGameEvent[]
        {
            new MapCreatedEvent("res://maps/test.png", new Vector2Int(MapSize, MapSize), [], GrassTiles(MapSize)),
            new InitializationCompletedEvent { RandomSeed = 1, GameId = Guid.NewGuid() }
        };
        foreach (var gameEvent in events)
        {
            Sut.Events.Receive(gameEvent);
            Sut.Apply(gameEvent, Host);
        }

        var save = Save.Of(Sut, gameEvent => gameEvent.GetType().Name, "hash", DateTimeOffset.UnixEpoch);

        save.GameId.Should().Be(Sut.GameId);
        save.MapLocation.Should().Be("res://maps/test.png");
        save.Events.Should().Equal(nameof(MapCreatedEvent), nameof(InitializationCompletedEvent));
        save.Players.Keys.Should().BeEquivalentTo([CoreTestData.Uee.StableId, CoreTestData.Revelators.StableId]);
        save.Players[CoreTestData.Uee.StableId].FactionId.Should().Be(FactionId.Uee);
        save.GameVersion.Should().Be(Save.CurrentGameVersion);
        save.DataHash.Should().Be("hash");
        Save.FromJson(save.ToJson()).Events.Should().Equal(save.Events);
    }
}
