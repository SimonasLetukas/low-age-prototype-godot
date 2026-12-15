using System.Security.Cryptography;
using FluentAssertions;
using LowAgeRunner;
using LowAgeTests.Core;
using Xunit.Abstractions;

namespace LowAgeTests.Runner;

/// <summary>
/// Bots play the current real content (data/data.json) on the standard 20×20 map, a group of seeded games per test
/// class (xUnit runs the classes in parallel, and a class plays its games in parallel too), half of them with shuffled
/// delivery, so a data-only change that breaks the game is found. Every game is played to its end or the turn limit
/// while its rule invariants are checked; problems go into the group's report (its path is printed) and the test fails
/// when there are any. More games: more seeds per group, or more groups. See docs/claude/bot-verification-plan.md.
/// </summary>
public abstract class BotGames(ITestOutputHelper output)
{
    private const int MaximumTurns = 30;

    /// <summary>The group's name (in its report).</summary>
    protected abstract string Group { get; }

    protected abstract IEnumerable<int> Seeds { get; }

    /// <summary>The bots' weights in the game of the seed.</summary>
    protected abstract BotWeights WeightsFor(int seed, out string label);

    [Fact]
    public void Bots_ShouldPlayTheRealContent_WithoutProblems()
    {
        var dataPath = Path.Combine(RealContent.RepositoryRoot(), "data", "data.json");
        var hash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(dataPath)))[..12].ToLowerInvariant();
        var report = new BotReport($"Bot games: {Group}", $"data.json {hash}, {MaximumTurns} turns at most");
        var ended = 0;

        Parallel.ForEach(Seeds, seed =>
        {
            var builder = new ScenarioBuilder(RealContent.Blueprint)
                .WithPlayers(CoreTestData.Revelators, CoreTestData.Uee)
                .WithSeed(seed);
            if (seed % 2 == 0)
                builder = builder.WithShuffledDelivery(seed);
            var weights = WeightsFor(seed, out var label);

            var game = new BotGame(builder.Start(), seed, weights);
            if (game.PlayAndCheck(MaximumTurns, RealContent.Blueprint, report,
                    seed % 2 == 0 ? $"shuffled ({seed})" : "in order", label))
                Interlocked.Increment(ref ended);
        });

        if (ended == 0)
            report.Add(0, "Games: none ended", "all games", "ended", $"no game ended within {MaximumTurns} turns",
                "at the end of the run");
        var path = report.Write();
        output.WriteLine($"Bot games report ({Group}): {path}");

        report.Problems.Should().BeEmpty($"the bot games ({Group}) found problems, see {path}");
    }
}

/// <summary>Bot games with the default weights.</summary>
public sealed class BotGamesWithDefaultWeights(ITestOutputHelper output) : BotGames(output)
{
    protected override string Group => "default weights";
    protected override IEnumerable<int> Seeds => Enumerable.Range(1, 4);

    protected override BotWeights WeightsFor(int seed, out string label)
    {
        label = "default";
        return BotWeights.Default;
    }
}

/// <summary>Bot games each with its own randomly varied weights.</summary>
public sealed class BotGamesWithVariedWeights(ITestOutputHelper output) : BotGames(output)
{
    protected override string Group => "varied weights";
    protected override IEnumerable<int> Seeds => Enumerable.Range(5, 4);

    protected override BotWeights WeightsFor(int seed, out string label)
    {
        var weights = BotWeights.Default.Vary(new Random(seed));
        label = $"varied: {weights}";
        return weights;
    }
}
