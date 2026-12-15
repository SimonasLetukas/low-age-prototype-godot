using System.Security.Cryptography;
using FluentAssertions;
using LowAgeRunner;
using LowAgeTests.Core;
using Xunit.Abstractions;

namespace LowAgeTests.Runner;

/// <summary>
/// Bots play the current real content (data/data.json) on the standard 20×20 map, for a fixed set of seeds (half of
/// them with shuffled delivery; the first half with the default <see cref="BotWeights"/>, the second half each with
/// its own randomly varied weights), in parallel, so a data-only change that breaks the game is found. Every game is
/// played to its end or the turn limit while its rule invariants are checked; problems go into a report (its path is
/// printed) and the test fails when there are any. See docs/claude/bot-verification-plan.md.
/// </summary>
public class BotGames(ITestOutputHelper output)
{
    private const int Games = 8;
    private const int MaximumTurns = 30;

    [Fact]
    public void Bots_ShouldPlayTheRealContent_WithoutProblems()
    {
        var dataPath = Path.Combine(RealContent.RepositoryRoot(), "data", "data.json");
        var hash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(dataPath)))[..12].ToLowerInvariant();
        var report = new BotReport("Bot games", $"data.json {hash}, {MaximumTurns} turns at most");
        var ended = 0;

        Parallel.For(1, Games + 1, seed =>
        {
            var builder = new ScenarioBuilder(RealContent.Blueprint)
                .WithPlayers(CoreTestData.Revelators, CoreTestData.Uee)
                .WithSeed(seed);
            if (seed % 2 == 0)
                builder = builder.WithShuffledDelivery(seed);
            var varied = seed > Games / 2;
            var weights = varied ? BotWeights.Default.Vary(new Random(seed)) : BotWeights.Default;

            var game = new BotGame(builder.Start(), seed, weights);
            if (game.PlayAndCheck(MaximumTurns, RealContent.Blueprint, report,
                    seed % 2 == 0 ? $"shuffled ({seed})" : "in order", varied ? $"varied: {weights}" : "default"))
                Interlocked.Increment(ref ended);
        });

        if (ended == 0)
            report.Add(0, "Games: none ended", "all games", "ended", $"no game ended within {MaximumTurns} turns",
                "at the end of the run");
        var path = report.Write();
        output.WriteLine($"Bot games report: {path}");

        report.Problems.Should().BeEmpty($"the bot games found problems, see {path}");
    }
}
