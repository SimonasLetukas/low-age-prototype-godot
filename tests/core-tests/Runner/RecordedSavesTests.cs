using FluentAssertions;
using LowAgeRunner;
using LowAgeTests.Core;

namespace LowAgeTests.Runner;

/// <summary>
/// The recorded saves of the Godot smoke test (tests/save-replay/saves) replay headlessly with today's rules (from the
/// first player's view; the smoke test replays them in the game): saves recorded before an event type existed still
/// replay to their end.
/// </summary>
public class RecordedSavesTests
{
    public static IEnumerable<object[]> Saves => Directory
        .EnumerateFiles(Path.Combine(RealContent.RepositoryRoot(), "tests", "save-replay", "saves"), "*.save")
        .Order()
        .Select(path => new object[] { Path.GetFileName(path) });

    [Theory]
    [MemberData(nameof(Saves))]
    public void ARecordedSave_ShouldReplayToItsEnd(string name)
    {
        var save = Save.FromJson(File.ReadAllText(
            Path.Combine(RealContent.RepositoryRoot(), "tests", "save-replay", "saves", name)));
        var events = save.Events.Select(SaveReplay.Serializer.Deserialize).ToList();
        var actionPhases = events.OfType<ActionPhaseStartedEvent>().Count(started => started.Turn > 0);

        var game = SaveReplay.Replay(RealContent.Blueprint, save, save.Players.Keys.Min());

        game.Events.LoadingSavedGame.Should().BeFalse("the replay reaches the save's end");
        game.Turns.CurrentTurn.Should().BeGreaterThanOrEqualTo(actionPhases, "every saved action phase started");
    }
}
