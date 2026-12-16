using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core;

/// <summary>
/// The order every peer applies a game's events in: saved events first (while loading), then live ones; duplicates
/// dropped; waiting for the host after the map was created.
/// </summary>
public class GameEventQueueTests
{
    private readonly GameEventQueue _sut = new();
    private readonly List<IGameEvent> _executed = [];

    private static ActionPhaseStartedEvent Event(int turn) => new() { Turn = turn };

    private void Execute(bool ready = true, int? budget = null)
    {
        var allowed = budget ?? int.MaxValue;
        _sut.ExecutePending(_executed.Add, () => ready, () => allowed-- > 0);
    }

    [Fact]
    public void SavedEvents_ShouldRunFirst_WhileLoading_ThenLiveEvents_OnlyAfterLoadingFinished()
    {
        var saved = new[] { Event(1), Event(2) };
        var live = Event(3);
        var finished = 0;
        _sut.SaveLoadingFinished += () => finished++;

        _sut.Receive(live);
        _sut.Load(saved);
        _sut.LoadingSavedGame.Should().BeTrue();

        Execute();
        _executed.Should().Equal(saved[0], saved[1]);
        _sut.LoadingSavedGame.Should().BeFalse();
        finished.Should().Be(1);

        Execute();
        _executed.Should().Equal(saved[0], saved[1], live);
    }

    [Fact]
    public void ExpectedSavedEvents_ShouldArriveLive_AndTheGameLoad_UntilTheLastOneRan()
    {
        var finished = 0;
        _sut.SaveLoadingFinished += () => finished++;

        _sut.ExpectSavedEvents(2);
        _sut.LoadingSavedGame.Should().BeTrue();
        Execute();
        _sut.LoadingSavedGame.Should().BeTrue("none arrived yet");

        _sut.Receive(Event(1));
        Execute();
        _sut.LoadingSavedGame.Should().BeTrue();

        _sut.Receive(Event(2));
        _sut.Receive(Event(3));
        Execute();
        _executed.Should().HaveCount(2, "live events only after loading has finished");
        _sut.LoadingSavedGame.Should().BeFalse();
        finished.Should().Be(1);

        Execute();
        _executed.Should().HaveCount(3);
    }

    [Fact]
    public void Receive_ShouldRecordAndQueue_EachEventOnce()
    {
        var gameEvent = Event(1);

        _sut.Receive(gameEvent).Should().BeTrue();
        _sut.Receive(gameEvent).Should().BeFalse();
        _sut.Record(gameEvent).Should().BeFalse();

        _sut.Events.Should().Equal(gameEvent);
        _sut.PendingCount.Should().Be(1);
    }

    [Fact]
    public void Execution_ShouldWait_AfterTheMapWasCreated_UntilTheHostIsReady()
    {
        var map = new MapCreatedEvent("", new Vector2Int(1, 1), [], []);
        var next = Event(1);
        _sut.Receive(map);

        Execute(ready: false);
        _executed.Should().Equal(map);

        _sut.Receive(next);
        Execute(ready: false);
        _executed.Should().Equal(map);

        Execute(ready: true);
        _executed.Should().Equal(map, next);
    }

    [Fact]
    public void Execution_ShouldStop_WhenNotAllowedToContinue()
    {
        _sut.Receive(Event(1));
        _sut.Receive(Event(2));

        Execute(budget: 1);

        _executed.Should().HaveCount(1);
        _sut.PendingCount.Should().Be(1);
    }

    [Fact]
    public void ASaveWithoutEvents_ShouldFinishLoading_AtTheNextExecution()
    {
        _sut.Load([]);

        Execute();

        _sut.LoadingSavedGame.Should().BeFalse();
    }
}
