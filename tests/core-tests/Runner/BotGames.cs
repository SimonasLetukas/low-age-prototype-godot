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
/// machine (~1.2 games/s); override them with the environment variables <c>LOWAGE_BOT_GROUPS</c> and
/// <c>LOWAGE_BOT_GAMES_PER_GROUP</c>. The regular run plays the same games every time; a soak
/// (<c>LOWAGE_BOT_SOAK=1</c>, run by tools/bot-soak/Invoke-BotSoak.ps1) plays games with seeds and weights drawn at
/// random for that run, optionally within <c>LOWAGE_BOT_MINUTES</c>. Either way the report ends with statistical
/// signals (<see cref="BotStatistics"/>) and each problem's reproduction line (<c>LOWAGE_BOT_SEEDS</c>). See
/// docs/claude/bot-verification-plan.md.
/// </summary>
public class BotGames(ITestOutputHelper output)
{
    private const int MaximumTurns = 30;

    private static int Groups => Setting("LOWAGE_BOT_GROUPS", 3);
    private static int GamesPerGroup => Setting("LOWAGE_BOT_GAMES_PER_GROUP", 100);

    /// <summary>
    /// Only these games, comma separated, each <c>seed:weightsSeed</c> (from a report's reproduction line) or just a
    /// seed of the regular run (its weights seed is seed / 10000, its group); each played as in the run it came from
    /// (odd seeds in order, even ones shuffled), and its save is written next to the report.
    /// </summary>
    private static IReadOnlyList<(int Seed, int WeightsSeed)>? Seeds
        => Environment.GetEnvironmentVariable("LOWAGE_BOT_SEEDS") is { Length: > 0 } seeds
            ? seeds.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Select(seed => seed.Split(':') is [var game, var weights]
                    ? (int.Parse(game), int.Parse(weights))
                    : (int.Parse(seed), int.Parse(seed) / 10_000))
                .ToList()
            : null;

    /// <summary>
    /// A soak (<c>LOWAGE_BOT_SOAK=1</c>, see tools/bot-soak): random seeds and weights instead of the regular run's.
    /// </summary>
    private static bool Soak => Environment.GetEnvironmentVariable("LOWAGE_BOT_SOAK") is "1" or "true";

    /// <summary>A time budget in minutes (<c>LOWAGE_BOT_MINUTES</c>): games not started by then are skipped.</summary>
    private static int Minutes => Setting("LOWAGE_BOT_MINUTES", 0);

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
        var games = Games();
        var weightsSeeds = games.ToDictionary(game => game.Seed, game => game.WeightsSeed);
        var statistics = new BotStatistics();
        var report = new BotReport(Soak ? "Bot soak" : "Bot games", $"data.json {hash}, {MaximumTurns} turns at most",
            KnownIssues)
        {
            Reproduction = seed => $"$env:LOWAGE_BOT_SEEDS=\"{seed}:{weightsSeeds[seed]}\"; dotnet test " +
                                   "tests/core-tests/LowAgeCoreTests.csproj --filter \"FullyQualifiedName~BotGames\"",
            Signals = () => statistics.ToMarkdown(RealContent.Blueprint, [Revelators.Faction, Uee.Faction])
        };
        if (Soak)
            report.Notes.Add($"A soak: {games.Count} games with seeds drawn at random for this run, in " +
                             $"{games.Select(game => game.WeightsSeed).Distinct().Count()} groups of bot weights " +
                             "(also drawn at random; the first group plays the default weights)" +
                             (Minutes > 0 ? $", within {Minutes} minutes." : "."));
        var deadline = Minutes > 0 ? DateTime.UtcNow.AddMinutes(Minutes) : DateTime.MaxValue;
        var ended = 0;
        var skipped = 0;

        Parallel.ForEach(games, game =>
        {
            if (DateTime.UtcNow > deadline)
            {
                Interlocked.Increment(ref skipped);
                return;
            }

            ScenarioBuilder Builder()
            {
                var builder = new ScenarioBuilder(RealContent.Blueprint)
                    .WithPlayers(Revelators, Uee)
                    .WithSeed(game.Seed);
                return game.Seed % 2 == 0 ? builder.WithShuffledDelivery(game.Seed) : builder;
            }

            var weights = Weights(game.WeightsSeed);
            var delivery = game.Seed % 2 == 0 ? "shuffled" : "in order";
            var weightsLabel = game.WeightsSeed == 0 ? "default" : weights.ToString();
            var played = new BotGame(Builder().Start(), game.Seed, weights);
            if (played.PlayAndCheck(MaximumTurns, RealContent.Blueprint, report, game.Group, delivery, weightsLabel,
                    hash, saveAlways: Seeds is not null, statistics)) // a reproduced game is to be watched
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

        if (skipped > 0)
            report.Notes.Add($"The time ran out: {games.Count - skipped} of {games.Count} games were played.");
        if (ended == 0 && Seeds is null)
            report.Add(0, "Games: none ended", "all games", "ended", $"no game ended within {MaximumTurns} turns",
                "at the end of the run");
        var path = report.Write();
        output.WriteLine($"Bot games report: {path}");

        report.NewProblems.Should().BeEmpty($"the bot games found new problems, see {path}");
    }

    private static Player Revelators => CoreTestData.Revelators;
    private static Player Uee => CoreTestData.Uee;

    /// <summary>
    /// The games to play: each with its seed and the seed of its bot weights (0: the defaults; see
    /// <see cref="Weights"/>), and the group it is reported in.
    /// </summary>
    private static List<(int Seed, int WeightsSeed, string Group)> Games()
    {
        if (Seeds is { } seeds)
            return seeds.Select(seed => (seed.Seed, seed.WeightsSeed, $"weights {seed.WeightsSeed}")).ToList();

        if (Soak)
        {
            // Fresh seeds every run (never the same games twice), recorded in the report to reproduce them
            return Enumerable.Range(0, Groups)
                .Select(group => group == 0 ? 0 : Random.Shared.Next(1, int.MaxValue))
                .SelectMany(weightsSeed => Enumerable.Range(0, GamesPerGroup)
                    .Select(_ => (Random.Shared.Next(1, int.MaxValue), weightsSeed,
                        weightsSeed == 0 ? "default weights" : $"weights {weightsSeed}")))
                .ToList();
        }

        // The same games every run: group g's seeds are g × 10000 + 1, 2, …, its weights seed is g
        return Enumerable.Range(0, Groups)
            .SelectMany(group => Enumerable.Range(1, GamesPerGroup)
                .Select(game => (group * 10_000 + game, group, $"group {group}")))
            .ToList();
    }

    /// <summary>The bot weights of a weights seed: the defaults for 0, otherwise the defaults varied with it.</summary>
    private static BotWeights Weights(int weightsSeed)
        => weightsSeed == 0 ? BotWeights.Default : BotWeights.Default.Vary(new Random(weightsSeed));

    private static int Setting(string name, int fallback)
        => int.TryParse(Environment.GetEnvironmentVariable(name), out var value) && value > 0 ? value : fallback;
}
