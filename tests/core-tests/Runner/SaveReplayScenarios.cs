using FluentAssertions;
using LowAgeRunner;
using LowAgeTests.Core;

namespace LowAgeTests.Runner;

/// <summary>
/// The curated saves (tests/save-replay/saves) replayed headlessly by the core: they end in the committed baseline
/// state (tests/save-replay/baselines, the same snapshots the Godot replay tool writes), and every player's replay
/// ends in the same shared state. The Godot replay tool stays the check for the engine layer.
/// </summary>
public class SaveReplayScenarios
{
    private static string SavesDirectory => Path.Combine(RealContent.RepositoryRoot(), "tests", "save-replay", "saves");
    private static string BaselinesDirectory =>
        Path.Combine(RealContent.RepositoryRoot(), "tests", "save-replay", "baselines");

    public static TheoryData<string> Saves()
    {
        var saves = new TheoryData<string>();
        foreach (var path in Directory.GetFiles(SavesDirectory, "*.save").Order())
            saves.Add(Path.GetFileNameWithoutExtension(path));
        return saves;
    }

    [Theory]
    [MemberData(nameof(Saves))]
    public void Replay_ShouldEndInItsBaselineState(string name)
    {
        var save = Load(name);

        var game = SaveReplay.Replay(RealContent.Blueprint, save, save.Players.Keys.Min());

        GameSnapshot.Capture(game).Should().Be(File.ReadAllText(Path.Combine(BaselinesDirectory, $"{name}.json"))
            .Replace("\r\n", "\n"));
    }

    [Theory]
    [MemberData(nameof(Saves))]
    public void Replay_ShouldEndInTheSameSharedState_FromEveryPlayersPerspective(string name)
    {
        var save = Load(name);

        var snapshots = save.Players.Keys
            .Select(stableId => GameSnapshot.Capture(SaveReplay.Replay(RealContent.Blueprint, save, stableId),
                sharedOnly: true))
            .ToList();

        snapshots.Should().AllBe(snapshots[0]);
    }

    private static Save Load(string name)
        => Save.FromJson(File.ReadAllText(Path.Combine(SavesDirectory, $"{name}.save")));
}
