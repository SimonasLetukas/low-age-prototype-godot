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

    /// <summary>
    /// Only these games (seeds, comma separated, e.g. from a report's reproduction line), each played as in a full run
    /// (its group is seed / 10000, odd seeds in order, even ones shuffled).
    /// </summary>
    private static IReadOnlyList<int>? Seeds
        => Environment.GetEnvironmentVariable("LOWAGE_BOT_SEEDS") is { Length: > 0 } seeds
            ? seeds.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Select(int.Parse).ToList()
            : null;

    /// <summary>Of every this many games, two (one in order, one shuffled) are played twice and compared.</summary>
    private const int DeterminismSample = 20;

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
                       && LoopingTargetAbilities.Value.Any(id => problem.Detail.StartsWith($"{id} is queued"))),
        // Remove this entry once a targeted tile's point travels without losing its terrain
        new("a targeted tile's pathfinding point loses its terrain index when serialized (Point.OriginalTerrainIndex)",
            "bot-verification-plan.md, Found so far",
            problem => problem.Kind is "Serialization: an event changes in a round trip"
                       && problem.Detail.Contains("OriginalTerrainIndex"))
    ];

    /// <summary>The real content's targeted abilities that loop (see the known issue above).</summary>
    private static readonly Lazy<IReadOnlyList<string>> LoopingTargetAbilities = new(() => RealContent.Blueprint
        .Abilities.OfType<Data.Target>().Where(ability => ability.Loops).Select(ability => ability.Id.ToString())
        .ToList());

    [Fact]
    public void Bots_ShouldPlayTheRealContent_WithoutNewProblems()
    {
        var dataPath = Path.Combine(RealContent.RepositoryRoot(), "data", "data.json");
        var hash = Blueprint.ComputeHash(File.ReadAllText(dataPath)); // what the game checks when loading a save
        var report = new BotReport("Bot games", $"data.json {hash}, {MaximumTurns} turns at most", KnownIssues)
        {
            Reproduction = seed => $"$env:LOWAGE_BOT_SEEDS=\"{seed}\"; dotnet test " +
                                   "tests/core-tests/LowAgeCoreTests.csproj --filter \"FullyQualifiedName~BotGames\""
        };
        var games = Seeds is { } seeds
            ? seeds.Select(seed => (Group: seed / 10_000, Seed: seed)).ToList()
            : Enumerable.Range(0, Groups)
                .SelectMany(group => Enumerable.Range(1, GamesPerGroup)
                    .Select(game => (Group: group, Seed: group * 10_000 + game)))
                .ToList();
        var ended = 0;

        Parallel.ForEach(games, game =>
        {
            ScenarioBuilder Builder()
            {
                var builder = new ScenarioBuilder(RealContent.Blueprint)
                    .WithPlayers(CoreTestData.Revelators, CoreTestData.Uee)
                    .WithSeed(game.Seed);
                return game.Seed % 2 == 0 ? builder.WithShuffledDelivery(game.Seed) : builder;
            }

            var weights = game.Group == 0 ? BotWeights.Default : BotWeights.Default.Vary(new Random(game.Group));
            var delivery = game.Seed % 2 == 0 ? "shuffled" : "in order";
            var weightsLabel = game.Group == 0 ? "default" : weights.ToString();
            var played = new BotGame(Builder().Start(), game.Seed, weights);
            if (played.PlayAndCheck(MaximumTurns, RealContent.Blueprint, report, $"group {game.Group}", delivery,
                    weightsLabel, hash, saveAlways: Seeds is not null)) // a reproduced game is to be watched
                Interlocked.Increment(ref ended);

            // Determinism: some games (in order and shuffled) are played again and must give the same events
            if (game.Seed % DeterminismSample is not (1 or 2))
                return;

            var again = new BotGame(Builder().Start(), game.Seed, weights);
            again.PlayAndCheck(MaximumTurns, RealContent.Blueprint, new BotReport("again", ""), "again", delivery,
                weightsLabel);
            report.AddChecks(new Dictionary<string, int> { ["games played twice give the same events"] = 1 });
            if (BotGame.FirstDifference(played.Session.Log, again.Session.Log) is { } difference)
                report.Add(game.Seed, "Determinism: the same seed played differently", "the game", "determinism",
                    $"played twice, the games part at {difference}", "comparing the event logs");
        });

        if (ended == 0 && Seeds is null)
            report.Add(0, "Games: none ended", "all games", "ended", $"no game ended within {MaximumTurns} turns",
                "at the end of the run");
        var path = report.Write();
        output.WriteLine($"Bot games report: {path}");

        report.NewProblems.Should().BeEmpty($"the bot games found new problems, see {path}");
    }

    private static int Setting(string name, int fallback)
        => int.TryParse(Environment.GetEnvironmentVariable(name), out var value) && value > 0 ? value : fallback;
}
