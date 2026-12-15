using FluentAssertions;
using LowAgeRunner;
using LowAgeTests.Core;
using static LowAgeTests.Runner.GameplayTestBlueprint;

namespace LowAgeTests.Runner;

using Actor = LowAgeCore.Actor;
using Unit = LowAgeCore.Unit;

/// <summary>
/// The bot's rule invariant checks (<see cref="BotChecks"/>) find each broken invariant (states broken on purpose),
/// and a correct game has none; the report lists what was found.
/// </summary>
public class BotChecksTests
{
    private static Player A => CoreTestData.Revelators;

    private static LowAgeRunner.Session Start() => Scenario([Leader, Fighter, Builder]).WithMap("""
        000.....
        000.....
        ........
        ........
        .....111
        .....111
        """).Start();

    [Fact]
    public void ACorrectGame_ShouldHaveNoFindings()
    {
        var session = Start();
        Play.Turn(session);

        foreach (var peer in session.Peers)
            BotChecks.Check(peer.Game).Should().BeEmpty();
    }

    [Fact]
    public void BrokenInvariants_ShouldEachBeFound()
    {
        var session = Start();
        var game = session.Peer(A).Game;
        var fighter = Play.EntityOf<Unit>(session.Peer(A), A, Fighter);
        var builder = Play.EntityOf<Unit>(session.Peer(A), A, Builder);

        fighter.ActionEconomy.UsedAbilityAction();
        fighter.ActionEconomy.UsedAbilityAction();
        fighter.Stats.Health!.Apply(Change.SubtractCurrent, 50);
        game.Resources.RequestGain(A, [new Payment(Material, -100)]);
        builder.PrimaryPosition = fighter.PrimaryPosition; // without moving it on the map

        BotChecks.Check(game).Select(finding => finding.Kind).Should().Contain([
            "Action economy: actions below 0",
            "Vitals: a complete entity without health",
            "Resources: stockpile below 0",
            "Occupation: two units on one tile",
            "Occupation: a tile doesn't list its occupant",
            "Occupation: a tile lists an entity that isn't on it"
        ]);
    }

    [Fact]
    public void TheReport_ShouldGroupProblemsByKind_CountRepeats_AndListKnownIssuesApart()
    {
        var report = new BotReport("Bot games", "test content",
            [new BotReport.KnownIssue("a known bug", "the plan", problem => problem.Kind.StartsWith("Occupation"))]);
        report.Add(3, "Vitals: health outside 0..maximum", "fighter", "f1", "health 60 of 10", "turn 2");
        report.Add(3, "Vitals: health outside 0..maximum", "fighter", "f1", "health 61 of 10", "turn 3");
        report.Add(5, "Resources: stockpile below 0", "player 0", "0/scraps", "player 0 has -3 scraps", "turn 4");
        report.Add(7, "Occupation: a unit inside a structure", "leader", "l1", "it stands in the core", "turn 9");
        report.AddGame(new BotReport.GameRow(3, "group 0", "in order", "default", 30, false, "turn limit",
            TimeSpan.FromSeconds(2), ""));

        var markdown = report.ToMarkdown();

        report.Problems.Should().HaveCount(3, "a repeated problem on the same subject is counted");
        report.NewProblems.Should().HaveCount(2, "the known issue isn't new");
        markdown.Should().Contain("2 new problems of 2 kinds")
            .And.Contain("Known issues seen (not counted as new)")
            .And.Contain("### Vitals: health outside 0..maximum")
            .And.Contain("**Game 3**: fighter: health 60 of 10 (seen 2 times)")
            .And.Contain("known: a known bug (the plan)")
            .And.Contain("| group 0 | 1 |");
    }
}
