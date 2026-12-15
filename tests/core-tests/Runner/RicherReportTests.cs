using FluentAssertions;
using LowAgeRunner;
using LowAgeTests.Core;
using static LowAgeTests.Runner.GameplayTestBlueprint;

namespace LowAgeTests.Runner;

using Actor = LowAgeCore.Actor;

/// <summary>
/// What the bot games' report tells about a problem: snapshot differences as entity fields
/// (<see cref="SnapshotDiff"/>), the severity and grouping of problems, what led there, how to reproduce it and the
/// files written next to the report.
/// </summary>
public class RicherReportTests
{
    private static Player A => CoreTestData.Revelators;

    private static Session Start() => Scenario([Leader, Fighter, Builder]).WithMap("""
        000.....
        000.....
        ........
        ........
        .....111
        .....111
        """).Start();

    [Fact]
    public void SnapshotDifferences_ShouldNameTheEntityAndField()
    {
        var game = Start().Peer(A).Game;
        var before = GameSnapshot.Capture(game, sharedOnly: true);
        var leader = game.Entities.All.OfType<Actor>().First(actor => actor.Blueprint.Id.Equals(Leader));
        leader.Stats.Health!.Apply(Change.SubtractCurrent, 2);
        var after = GameSnapshot.Capture(game, sharedOnly: true);

        var differences = SnapshotDiff.Differences(before, after);

        differences.Should().ContainSingle().Which.Should()
            .Be($"test-leader {leader.InstanceId.ToString()[..8]} / Stats[StatType.Health].Current: 15.0 ≠ 13.0");
        SnapshotDiff.Differences(before, before).Should().BeEmpty();
    }

    [Fact]
    public void TheReport_ShouldOrderBySeverity_GroupAcrossGames_AndTellWhatLedThereAndHowToReproduce()
    {
        var report = new BotReport("Bot games", "test content") { Reproduction = seed => $"replay {seed}" };
        report.Add(7, "Occupation: two units on one tile", "unit-leader (player 0, 1a2b3c4d, at (1, 1), completed)",
            "a", "it shares (1, 1)", "turn 2", () => "last events: …").Should().BeTrue();
        report.Add(7, "Occupation: two units on one tile", "unit-leader (player 0, 1a2b3c4d, at (1, 1), completed)",
            "a", "again", "turn 3", () => throw new InvalidOperationException("only asked for when first seen"))
            .Should().BeFalse();
        report.Add(3, "Occupation: two units on one tile", "unit-leader (player 1, 5e6f7a8b, at (2, 2), completed)",
            "b", "it shares (2, 2)", "turn 4");
        report.Add(9, "Exception: NullReferenceException", "the game", "exception",
            "Object reference not set (the game stopped here) — at LowAgeCore.Combat.Apply(EntityAttackedEvent) in " +
            "C:/core/Combat.cs:line 60", "turn 5");
        report.AddFile(9, "game-9.save", "{}");
        report.AddGame(new BotReport.GameRow(9, "group 0", "in order", "default", 5, false, "stopped",
            TimeSpan.FromSeconds(1), ""));

        var markdown = report.ToMarkdown();

        markdown.Should().Contain("- crash: **Exception: NullReferenceException**")
            .And.Contain("- rule violation: **Occupation: two units on one tile**: 2 (games 3, 7)")
            .And.Contain("| crash | Exception: NullReferenceException | LowAgeCore.Combat.Apply(EntityAttackedEvent) " +
                         "| 1 | 9 |")
            .And.Contain("| rule violation | Occupation: two units on one tile | unit-leader | 2 | 3 |")
            .And.Contain("reproduce: `replay 7`")
            .And.Contain("last events: …")
            .And.Contain("game-9.save");
        markdown.IndexOf("crash:", StringComparison.Ordinal).Should()
            .BeLessThan(markdown.IndexOf("rule violation:", StringComparison.Ordinal), "the worst comes first");
        report.HasNewProblems(9).Should().BeTrue();
        report.HasNewProblems(1).Should().BeFalse();
    }

    [Fact]
    public void ABotGame_ShouldTellWhatLedToAProblem_AndWriteItsSave()
    {
        var game = new BotGame(Start(), 3);
        var report = new BotReport("Bot games", "test content");
        var leader = game.Session.Peer(A).Game.Entities.All.OfType<Actor>()
            .First(actor => actor.Blueprint.Id.Equals(Leader));

        // A broken state the checks find after each event: the leader used more ability actions than it has
        game.Session.Peer(A).EventApplied += (_, _, _) =>
        {
            leader.ActionEconomy.UsedAbilityAction();
            leader.ActionEconomy.UsedAbilityAction();
        };
        game.PlayAndCheck(3, Content([Leader, Fighter, Builder]), report, "group 0", "in order", "default", "hash");

        var problem = report.NewProblems.First(problem => problem.Kind == "Action economy: actions below 0");
        problem.Context.Should().Contain("last events on player 0's game:")
            .And.Contain("last commands of player 0's bot:")
            .And.Contain($"events about test-leader {leader.InstanceId.ToString()[..8]}");
        report.ToMarkdown().Should().Contain($"game-{game.Seed}.save");
    }
}
