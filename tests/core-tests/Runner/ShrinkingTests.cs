using FluentAssertions;
using LowAgeRunner;
using LowAgeTests.Core;
using static LowAgeTests.Runner.GameplayTestBlueprint;

namespace LowAgeTests.Runner;

/// <summary>
/// Shrinking a bot game: its commands are recorded (<see cref="CommandScript"/>) and replayed
/// (<see cref="ScriptedBot"/>), and the <see cref="Shrinker"/> leaves out as many as it can while a problem still
/// shows.
/// </summary>
public class ShrinkingTests
{
    private const int Turns = 6;

    private static Session Start(int seed) => Scenario([Leader, Fighter, Builder]).WithSeed(seed).WithMap("""
        000.....
        000.....
        ........
        ........
        .....111
        .....111
        """).Start();

    private static Blueprint TestContent => Content([Leader, Fighter, Builder]);

    [Fact]
    public void ReplayingEveryRecordedCommand_ShouldPlayTheSameGame()
    {
        var original = new BotGame(Start(5), 5);
        var script = CommandScript.Record(original);
        original.Play(Turns);

        var replay = new BotGame(Start(5), 5, peer => new ScriptedBot(peer.Game, script.Commands
            .Where(command => command.Player == peer.Player.StableId).ToList()));
        replay.Play(Turns);

        script.Commands.Should().NotBeEmpty();
        BotGame.FirstDifference(original.Session.Log, replay.Session.Log).Should().BeNull();
    }

    [Fact]
    public void AProblemNeedingTwoCommands_ShouldShrinkToThem()
    {
        // A made-up problem that needs a build and a move: player 0 has built something and has moved its fighter
        const string kind = "Test: built and moved";
        static void Check(BotGame game, BotReport report)
        {
            var peer = game.Session.Peers[0];
            peer.EventApplied += (applying, _, count) =>
            {
                var own = applying.Game.Entities.All.Where(entity => entity.Player.Equals(applying.Player)).ToList();
                var built = own.Any(entity => entity.CreationToken > 0 && new[] { Mine, Hall, Tower, Shrine, Marker }
                    .Contains(entity.Blueprint.Id));
                var fighter = own.FirstOrDefault(entity => entity.Blueprint.Id.Equals(Fighter));
                var moved = fighter is not null && applying.Game.Events.Events.OfType<UnitMovedAlongPathEvent>()
                    .Any(move => move.EntityInstanceId == fighter.InstanceId);
                if (built && moved)
                    report.Add(game.Seed, kind, "the game", "test", "built and moved",
                        $"turn {applying.Game.Turns.CurrentTurn} (after event {count})");
            };
        }

        var (seed, script) = Enumerable.Range(1, 40).Select(seed =>
        {
            var game = new BotGame(Start(seed), seed);
            var recorded = CommandScript.Record(game);
            var report = new BotReport("original", "");
            Check(game, report);
            game.PlayAndCheck(Turns, TestContent, report, "original", "", "");
            return (Seed: seed, Script: recorded, Shows: report.Problems.Any(problem => problem.Kind == kind));
        }).First(game => game.Shows) is var found ? (found.Seed, found.Script) : default;

        var shrinker = new Shrinker(() => Start(seed), seed, TestContent, problem => problem.Kind == kind,
            extraChecks: Check);
        var result = shrinker.Shrink(script, Turns);

        result.Reproduced.Should().BeTrue();
        result.Minimal.Commands.Count.Should().BeLessThan(script.Commands.Count);
        result.Minimal.Commands.Select(command => command.Kind).Should()
            .Contain(kind => kind.StartsWith("build")).And.Contain("move");
        result.Minimal.Commands.Count.Should().BeLessThanOrEqualTo(3, "a build and a move are enough:\n" +
                                                                       result.Minimal);
        shrinker.Play(result.Minimal, result.Turns).ShowsProblem.Should().BeTrue("the minimal script still shows it");
    }
}
