using System.Security.Cryptography;
using FluentAssertions;
using LowAgeAI;
using LowAgeRunner;
using LowAgeTests.Core;
using Xunit.Abstractions;

namespace LowAgeTests.Runner;

/// <summary>
/// Bots play the current real content (data/data.json) on the standard 20×20 map: groups of seeded games, each group
/// with its own randomly varied <see cref="BotWeights"/> (group 0 with the default ones), half of each group's games
/// with shuffled delivery, all of them in parallel, so a data-only change that breaks the game is found. Every game is
/// played to its end or the turn limit while its rule invariants are checked; problems go into one report (its path
/// is printed; read it) and the test fails when there are new ones (known issues are listed apart).
/// Size: <see cref="Groups"/> × <see cref="GamesPerGroup"/>, chosen to stay within about 5 minutes on a 12-thread
/// machine (~1.2 games/s); override them for a longer local soak with the environment variables
/// <c>LOWAGE_BOT_GROUPS</c> and <c>LOWAGE_BOT_GAMES_PER_GROUP</c>. See docs/claude/bot-verification-plan.md.
/// </summary>
public class BotGames(ITestOutputHelper output)
{
    private const int MaximumTurns = 30;

    private static int Groups => Setting("LOWAGE_BOT_GROUPS", 3);
    private static int GamesPerGroup => Setting("LOWAGE_BOT_GAMES_PER_GROUP", 100);

    /// <summary>Problems already recorded (bugs to fix later): reported, but not counted as new.</summary>
    private static readonly IReadOnlyList<BotReport.KnownIssue> KnownIssues =
    [
        // Both come from Movement.CanStandOn: remove this entry once it is fixed
        new("a larger unit moving onto or off high ground overlaps a structure or a unit (Movement.CanStandOn)",
            "bot-verification-plan.md, Found so far",
            problem => problem.Kind is "Occupation: a unit inside a structure" or "Occupation: two units on one tile"),
        // Remove this entry once a looping targeted ability stops when its target is gone
        new("a looping targeted ability (Slave's Repair, Manual Labour) stays queued on a target that is gone",
            "bot-verification-plan.md, Found so far",
            problem => problem.Kind is "References: a queued focus on an entity that is gone"
                       && LoopingTargetAbilities.Value.Any(id => problem.Detail.StartsWith($"{id} is queued")))
    ];

    /// <summary>The real content's targeted abilities that loop (see the known issue above).</summary>
    private static readonly Lazy<IReadOnlyList<string>> LoopingTargetAbilities = new(() => RealContent.Blueprint
        .Abilities.OfType<Data.Target>().Where(ability => ability.Loops).Select(ability => ability.Id.ToString())
        .ToList());

    [Fact]
    public void Bots_ShouldPlayTheRealContent_WithoutNewProblems()
    {
        var dataPath = Path.Combine(RealContent.RepositoryRoot(), "data", "data.json");
        var hash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(dataPath)))[..12].ToLowerInvariant();
        var report = new BotReport("Bot games", $"data.json {hash}, {MaximumTurns} turns at most", KnownIssues);
        var games = Enumerable.Range(0, Groups)
            .SelectMany(group => Enumerable.Range(1, GamesPerGroup).Select(game => (Group: group, Seed: group * 10_000 + game)))
            .ToList();
        var ended = 0;

        Parallel.ForEach(games, game =>
        {
            var builder = new ScenarioBuilder(RealContent.Blueprint)
                .WithPlayers(CoreTestData.Revelators, CoreTestData.Uee)
                .WithSeed(game.Seed);
            if (game.Seed % 2 == 0)
                builder = builder.WithShuffledDelivery(game.Seed);
            var weights = game.Group == 0 ? BotWeights.Default : BotWeights.Default.Vary(new Random(game.Group));

            if (new BotGame(builder.Start(), game.Seed, weights).PlayAndCheck(MaximumTurns, RealContent.Blueprint,
                    report, $"group {game.Group}", game.Seed % 2 == 0 ? "shuffled" : "in order",
                    game.Group == 0 ? "default" : weights.ToString()))
                Interlocked.Increment(ref ended);
        });

        if (ended == 0)
            report.Add(0, "Games: none ended", "all games", "ended", $"no game ended within {MaximumTurns} turns",
                "at the end of the run");
        var path = report.Write();
        output.WriteLine($"Bot games report: {path}");

        report.NewProblems.Should().BeEmpty($"the bot games found new problems, see {path}");
    }

    private static int Setting(string name, int fallback)
        => int.TryParse(Environment.GetEnvironmentVariable(name), out var value) && value > 0 ? value : fallback;
}
