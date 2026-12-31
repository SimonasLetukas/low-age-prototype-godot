using System.Globalization;
using FluentAssertions;
using LowAgeAI;
using LowAgeRunner;
using LowAgeTests.Core;
using Xunit.Abstractions;

namespace LowAgeTests.Runner;

/// <summary>
/// Bots play the current real content (data/data.json), everything a faction has from the start (see
/// <see cref="Setup"/>) on a 30×30 map, to find new bugs: groups of games,
/// each group with its own randomly varied <see cref="BotWeights"/> (the first one with the default ones), half of the
/// games with shuffled delivery, all of them in parallel. Every game is played to its end or the turn limit while its
/// rule invariants are checked; problems go into one report (its path is printed; read it) and the test fails when
/// there are new ones (known issues are listed apart). The report ends with statistical signals
/// (<see cref="BotStatistics"/>) and each problem's reproduction line (<c>LOWAGE_BOT_SEEDS</c>).
/// By default every run draws new seeds and weights at random (never the same games twice) and plays games, in a
/// random order of its <see cref="Groups"/> × <see cref="GamesPerGroup"/>, within <see cref="DefaultMinutes"/> (see
/// <see cref="TimeBudget"/>), one per processor at a time, each up to <see cref="MaximumTurns"/>, on the content without
/// research needs unless research is played (<see cref="ResearchPlayed"/>). Settings (environment variables):
/// <c>LOWAGE_BOT_GROUPS</c>, <c>LOWAGE_BOT_GAMES_PER_GROUP</c>, <c>LOWAGE_BOT_MINUTES</c> (0: every game),
/// <c>LOWAGE_BOT_SEEDS</c> (only those games), <c>LOWAGE_BOT_FIXED</c> (the same games every run),
/// <c>LOWAGE_BOT_TURNS</c> (the turn limit), <c>LOWAGE_BOT_RESEARCH</c> (research played), <c>LOWAGE_BOT_SETUP</c>
/// (the starting setup).
/// tools/bot-soak/Invoke-BotSoak.ps1 runs longer ones. See docs/claude/testing.md, bot games.
/// </summary>
public class BotGames(ITestOutputHelper output)
{
    private const int DefaultMaximumTurns = 30;

    /// <summary>
    /// The turn limit of a game (<c>LOWAGE_BOT_TURNS</c>, by default <see cref="DefaultMaximumTurns"/>).
    /// </summary>
    private static int MaximumTurns => Setting("LOWAGE_BOT_TURNS", DefaultMaximumTurns);

    /// <summary>
    /// Research is played as the content has it (<c>LOWAGE_BOT_RESEARCH=1</c>): the content keeps its research needs
    /// and the games' option <see cref="GameOptions.ResearchEnabled"/> is on, so what needs research is refused until
    /// its player has studied it. By default the games play the content
    /// without research needs (<see cref="RealContent.BlueprintWithoutResearchNeeds"/>), as if every player had all
    /// research, so the bots also reach what research gates (e.g. a new ability needing research).
    /// </summary>
    private static bool ResearchPlayed => Environment.GetEnvironmentVariable("LOWAGE_BOT_RESEARCH") is "1" or "true";

    /// <summary>The content the games are played with (see <see cref="ResearchPlayed"/>).</summary>
    private static Blueprint Content
        => ResearchPlayed ? RealContent.Blueprint : RealContent.BlueprintWithoutResearchNeeds;

    /// <summary>
    /// The starting setup the games are played with (<c>LOWAGE_BOT_SETUP</c>, a setup's id): by default everything a
    /// faction has, so the bots also play what they would hardly ever build.
    /// </summary>
    private static StartingSetupId Setup => Environment.GetEnvironmentVariable("LOWAGE_BOT_SETUP") is { Length: > 0 } id
        ? new StartingSetupId(id)
        : StartingSetupId.Everything;

    private static int Groups => Setting("LOWAGE_BOT_GROUPS", 10);
    private static int GamesPerGroup => Setting("LOWAGE_BOT_GAMES_PER_GROUP", 50);

    /// <summary>The default time for playing the games.</summary>
    private const double DefaultMinutes = 3.5;

    /// <summary>
    /// Only these games, comma separated, each <c>seed:weightsSeed</c> (from a report's reproduction line) or just a
    /// seed of a fixed run (its weights seed is seed / 10000, its group); each played as in the run it came from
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
    /// The same games every run (<c>LOWAGE_BOT_FIXED=1</c>, e.g. to compare a change's signals on equal games): group
    /// g's seeds are g × 10000 + 1, 2, …, its weights seed is g; every game is played unless a time is set.
    /// </summary>
    private static bool Fixed
        => Environment.GetEnvironmentVariable("LOWAGE_BOT_FIXED") is "1" or "true" && Seeds is null;

    /// <summary>
    /// Shrinking (<c>LOWAGE_BOT_SHRINK=1</c>, off by default: it replays games many times): after the run, the problems
    /// found are shrunk to the fewest commands that still show them (see <see cref="ShrinkProblems"/>).
    /// </summary>
    private static bool Shrink => Environment.GetEnvironmentVariable("LOWAGE_BOT_SHRINK") is "1" or "true";

    /// <summary>Only problems whose kind contains this are shrunk (<c>LOWAGE_BOT_SHRINK_KIND</c>; none: all).</summary>
    private static string? ShrinkKind => Environment.GetEnvironmentVariable("LOWAGE_BOT_SHRINK_KIND") is
        { Length: > 0 } kind ? kind : null;

    /// <summary>
    /// The time for playing the games, in minutes (<c>LOWAGE_BOT_MINUTES</c>, 0: no limit): games that would not end
    /// within it are skipped (see <see cref="TimeBudget"/>). By default <see cref="DefaultMinutes"/>, except for fixed or
    /// given games (all of them are played).
    /// </summary>
    private static double Minutes
        => double.TryParse(Environment.GetEnvironmentVariable("LOWAGE_BOT_MINUTES"), NumberStyles.Float,
            CultureInfo.InvariantCulture, out var minutes) && minutes >= 0
            ? minutes
            : Fixed || Seeds is not null ? 0 : DefaultMinutes;

    /// <summary>Of every this many games, two (one in order, one shuffled) are played twice and compared.</summary>
    private const int DeterminismSample = 20;

    /// <summary>Problems already recorded (bugs to fix later): reported, but not counted as new.</summary>
    private static readonly IReadOnlyList<BotReport.KnownIssue> KnownIssues =
    [
        new("Unleash the Rage's damage differs from its preview (seen on a target losing less than previewed; out of "
            + "scope: a preview's accuracy)", "gameplay-systems.md, Known gaps",
            problem => problem.Kind is "Command: an ability's damage isn't what its preview said"
                       && problem.Subject.Contains("ability-big-bad-bull-unleash-the-rage"))
    ];

    [Fact]
    public void Bots_ShouldPlayTheRealContent_WithoutNewProblems()
    {
        // What the game checks when loading a save: without research needs, the game (data.json) tells it apart
        var hash = Blueprint.ComputeHash(ResearchPlayed ? RealContent.Json : RealContent.JsonWithoutResearchNeeds);
        var games = Games();
        var weightsSeeds = games.ToDictionary(game => game.Seed, game => game.WeightsSeed);
        var statistics = new BotStatistics();
        var research = ResearchPlayed ? "research played" : "without research needs";
        var report = new BotReport("Bot games", $"data.json {hash}, {MaximumTurns} turns at most, {research}, {Setup}",
            KnownIssues)
        {
            Reproduction = seed => weightsSeeds.TryGetValue(seed, out var weightsSeed) is false ? null :
                                   $"$env:LOWAGE_BOT_SEEDS=\"{seed}:{weightsSeed}\"; " +
                                   (ResearchPlayed ? "$env:LOWAGE_BOT_RESEARCH=\"1\"; " : "") +
                                   (Setup.Equals(StartingSetupId.Everything)
                                       ? ""
                                       : $"$env:LOWAGE_BOT_SETUP=\"{Setup}\"; ") +
                                   (MaximumTurns != DefaultMaximumTurns
                                       ? $"$env:LOWAGE_BOT_TURNS=\"{MaximumTurns}\"; "
                                       : "") +
                                   "dotnet test tests/core-tests/LowAgeCoreTests.csproj --filter " +
                                   "\"FullyQualifiedName~BotGames\"",
            Signals = () => statistics.ToMarkdown(Content, [Revelators.Faction, Uee.Faction], Setup)
        };
        if (ResearchPlayed is false)
            report.Notes.Add("Played without research needs (as if every player had all research; " +
                             "LOWAGE_BOT_RESEARCH=1 plays research): a save written next to this report is of that " +
                             "content, so the game, loading data.json, takes it for another version.");
        if (Fixed is false && Seeds is null)
            report.Notes.Add($"Seeds drawn at random for this run: {games.Count} games in " +
                             $"{games.Select(game => game.WeightsSeed).Distinct().Count()} groups of bot weights " +
                             "(also drawn at random; the first group plays the default weights)" +
                             (Minutes > 0 ? $", played within {Minutes:0.##} minutes in a random order." : "."));
        Content.Factions.Should().OnlyContain(faction => faction.StartingSetups.Any(setup => setup.Id.Equals(Setup)),
            "a setup nobody has would silently play the first one");
        var budget = new TimeBudget(Minutes);
        var ended = 0;
        var skipped = 0;
        var done = 0;
        var progress = new Progress(games.Count);

        // One game per processor: more at a time only make each game slower and the last ones end later
        var options = new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount };
        Parallel.ForEach(games, options, game =>
        {
            var plays = game.Seed % DeterminismSample is 1 or 2 ? 2 : 1;
            if (budget.Fits(plays) is false)
            {
                Interlocked.Increment(ref skipped);
                return;
            }

            using var timing = budget.Time(plays);
            ScenarioBuilder Builder() => Scenario(game.Seed);
            var weights = Weights(game.WeightsSeed);
            var delivery = game.Seed % 2 == 0 ? "shuffled" : "in order";
            var weightsLabel = game.WeightsSeed == 0 ? "default" : weights.ToString();
            var played = new BotGame(Builder().Start(), game.Seed, weights);
            if (played.PlayAndCheck(MaximumTurns, Content, report, game.Group, delivery, weightsLabel,
                    hash, saveAlways: Seeds is not null, statistics)) // a reproduced game is to be watched
                Interlocked.Increment(ref ended);
            progress.Played(Interlocked.Increment(ref done), report.NewProblems.Count);

            // Determinism: some games (in order and shuffled) are played again and must give the same events
            if (plays == 1)
                return;

            var again = new BotGame(Builder().Start(), game.Seed, weights);
            again.PlayAndCheck(MaximumTurns, Content, new BotReport("again", ""), "again", delivery,
                weightsLabel);
            report.AddChecks(new Dictionary<string, int> { ["games played twice give the same events"] = 1 });
            if (BotGame.FirstDifference(played.Session.Log, again.Session.Log) is { } difference)
                report.Add(game.Seed, "Determinism: the same seed played differently", "the game", "determinism",
                    $"played twice, the games part at {difference}", "comparing the event logs");
        });

        if (skipped > 0)
            report.Notes.Add($"Within the time: {games.Count - skipped} of {games.Count} games were played.");
        if (ended == 0 && Seeds is null)
            report.Add(0, "Games: none ended", "all games", "ended", $"no game ended within {MaximumTurns} turns",
                "at the end of the run");
        if (Shrink)
            ShrinkProblems(report, weightsSeeds, hash, progress);
        var path = report.Write();
        progress.Finished(path);
        output.WriteLine($"Bot games report: {path}");

        report.NewProblems.Should().BeEmpty($"the bot games found new problems, see {path}");
    }

    /// <summary>
    /// Shrinks the problems found (see <see cref="Shrinker"/>): with <c>LOWAGE_BOT_SEEDS</c>, every problem of those
    /// games (known issues too, to focus on one); otherwise the new ones. One game per kind of problem and what it
    /// points to (its smallest seed), only kinds containing <c>LOWAGE_BOT_SHRINK_KIND</c> if set. Each result is a file
    /// next to the report (the fewest commands that still show the problem) with the save of that game.
    /// </summary>
    private static void ShrinkProblems(BotReport report, IReadOnlyDictionary<int, int> weightsSeeds, string hash,
        Progress progress)
    {
        var targets = report.Problems
            .Where(problem => Seeds is not null || problem.Known is null)
            .Where(problem => ShrinkKind is null
                              || problem.Kind.Contains(ShrinkKind, StringComparison.OrdinalIgnoreCase))
            .Where(problem => weightsSeeds.ContainsKey(problem.Seed))
            .GroupBy(problem => (problem.Kind, problem.PointsTo))
            .Select(group => group.MinBy(problem => problem.Seed)!)
            .ToList();
        if (targets.Count == 0)
        {
            report.Notes.Add("Shrinking: no problem to shrink.");
            return;
        }

        foreach (var (target, number) in targets.Select((target, index) => (target, index + 1)))
        {
            var seed = target.Seed;
            var label = $"{target.Kind} ({target.PointsTo}) in game {seed}";
            progress.Shrinking($"{number} of {targets.Count}: {label}", "recording the game");

            // The game again, recording its bots' commands (it plays the same)
            var original = new BotGame(Scenario(seed).Start(), seed, Weights(weightsSeeds[seed]));
            var script = CommandScript.Record(original);
            original.PlayAndCheck(MaximumTurns, Content, new BotReport("recording", "", KnownIssues),
                "", "", "");

            bool IsTheProblem(BotReport.Problem problem)
                => problem.Kind == target.Kind && problem.PointsTo == target.PointsTo;
            var shrinker = new Shrinker(() => Scenario(seed).Start(), seed, Content, IsTheProblem,
                KnownIssues);
            var result = shrinker.Shrink(script, MaximumTurns,
                line => progress.Shrinking($"{number} of {targets.Count}: {label}", line));

            var name = $"shrunk-{seed}-{Slug(target.Kind)}";
            if (result.Reproduced is false)
            {
                report.Notes.Add($"Shrinking {label}: the replay of its recorded commands doesn't show the problem " +
                                 "(the game doesn't replay like it played), so it wasn't shrunk.");
                continue;
            }

            var minimal = shrinker.Play(result.Minimal, result.Turns);
            var shown = minimal.Report.Problems.First(IsTheProblem);
            report.AddFile(seed, $"{name}.save", Save.Of(minimal.Game.Session.Peers[0].Game,
                SaveReplay.Serializer.Serialize, hash, DateTimeOffset.UtcNow).ToJson());
            report.AddFile(seed, $"{name}.md", string.Join("\n",
            [
                $"# Shrunk: {label}",
                "",
                $"The fewest of the game's {script.Commands.Count} commands that still show the problem: " +
                $"{result.Minimal.Commands.Count}, within {result.Turns} turns ({result.Replays} replays). Replayed " +
                $"with the same seed ({seed}, {(seed % 2 == 0 ? "shuffled" : "in order")} delivery); each command is " +
                "given at the same moment as in the game (turn, phase, its actor's action), the others are left out. " +
                $"The save of this game is `{name}.save`.",
                "",
                $"In the shrunk game: {shown.Subject}: {shown.Detail}, first seen {shown.Where}.",
                "",
                "```",
                minimal.Describe(result.Minimal),
                "```",
                ""
            ]));
            report.Notes.Add($"Shrunk {label}: {script.Commands.Count} commands to {result.Minimal.Commands.Count} " +
                             $"within {result.Turns} turns, see `{name}.md`.");
        }
    }

    private static string Slug(string text) => new string(text.ToLowerInvariant()
        .Select(character => char.IsLetterOrDigit(character) ? character : '-').ToArray()).Trim('-')
        .Replace("--", "-");

    /// <summary>
    /// A new session of the game with this seed (odd seeds in order, even ones shuffled), with research played when
    /// <see cref="ResearchPlayed"/> (the session's options, which its saves carry).
    /// </summary>
    private static ScenarioBuilder Scenario(int seed)
    {
        var builder = new ScenarioBuilder(Content).WithPlayers(Revelators, Uee).WithSeed(seed)
            .WithMap(StandardMaps.ThirtyByThirty)
            .WithOptions(new GameOptions(ResearchEnabled: ResearchPlayed, StartingSetup: Setup));
        return seed % 2 == 0 ? builder.WithShuffledDelivery(seed) : builder;
    }

    /// <summary>
    /// The time for playing the games (none: no limit): a game is only started while it is expected to end within it
    /// (see <see cref="Expected"/>, for each time it is played), so the run as a whole keeps to the time and every game
    /// started is played and checked to its end.
    /// </summary>
    private sealed class TimeBudget(double minutes)
    {
        private readonly System.Diagnostics.Stopwatch _elapsed = System.Diagnostics.Stopwatch.StartNew();
        private readonly List<double> _secondsPerPlay = [];
        private readonly object _lock = new();

        /// <summary>
        /// How long a game is expected to take: the median of the last games played, one per processor (the first ones
        /// take longer, before the runtime has optimised the code they run; the last ones end sooner, as the games
        /// around them end).
        /// </summary>
        private double Expected()
        {
            var last = _secondsPerPlay.TakeLast(Environment.ProcessorCount).Order().ToList();
            return last.Count == 0 ? 0 : last[last.Count / 2];
        }

        /// <summary>Whether a game played this many times is expected to end within the time.</summary>
        public bool Fits(int plays)
        {
            if (minutes <= 0)
                return true;

            double expected;
            lock (_lock)
                expected = Expected();
            return _elapsed.Elapsed.TotalSeconds + expected * plays <= minutes * 60;
        }

        /// <summary>Times a game played this many times until it is disposed.</summary>
        public IDisposable Time(int plays) => new Timing(this, plays, _elapsed.Elapsed.TotalSeconds);

        private sealed class Timing(TimeBudget budget, int plays, double started) : IDisposable
        {
            public void Dispose()
            {
                var seconds = (budget._elapsed.Elapsed.TotalSeconds - started) / plays;
                lock (budget._lock)
                    budget._secondsPerPlay.Add(seconds);
            }
        }
    }

    /// <summary>
    /// How far the run got, in a file the soak script shows while the test runs (<c>LOWAGE_BOT_PROGRESS</c>; none:
    /// not written).
    /// </summary>
    private sealed class Progress(int games)
    {
        private readonly string? _path = Environment.GetEnvironmentVariable("LOWAGE_BOT_PROGRESS") is
            { Length: > 0 } path ? path : null;
        private readonly object _lock = new();

        public void Played(int done, int newProblems)
            => Write($"playing: {done} of {games} games, {newProblems} new problems");

        public void Shrinking(string what, string how) => Write($"shrinking {what}: {how}");

        public void Finished(string report) => Write($"done: {report}");

        /// <summary>
        /// Best effort: written in place while the script reads it sharing writes (it skips a partial read), and never
        /// failing the run (an update that can't be written is skipped; the next one comes soon). Replacing the file
        /// instead was refused while the script had it open (access denied), which once ended a soak.
        /// </summary>
        private void Write(string line)
        {
            if (_path is null)
                return;

            lock (_lock)
            {
                try
                {
                    using var file = new FileStream(_path, FileMode.Create, FileAccess.Write,
                        FileShare.ReadWrite | FileShare.Delete);
                    using var writer = new StreamWriter(file);
                    writer.Write(line + "\n"); // the script takes a line without its end as partial
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    // Skipped: progress only
                }
            }
        }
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

        if (Fixed)
            return Enumerable.Range(0, Groups)
                .SelectMany(group => Enumerable.Range(1, GamesPerGroup)
                    .Select(game => (group * 10_000 + game, group, $"group {group}")))
                .ToList();

        // In a random order, so a run that stops starting games plays every group
        return Enumerable.Range(0, Groups)
            .Select(group => group == 0 ? 0 : Random.Shared.Next(1, int.MaxValue))
            .SelectMany(weightsSeed => Enumerable.Range(0, GamesPerGroup)
                .Select(_ => (Random.Shared.Next(1, int.MaxValue), weightsSeed,
                    weightsSeed == 0 ? "default weights" : $"weights {weightsSeed}")))
            .OrderBy(_ => Random.Shared.Next())
            .ToList();
    }

    /// <summary>The bot weights of a weights seed: the defaults for 0, otherwise the defaults varied with it.</summary>
    private static BotWeights Weights(int weightsSeed)
        => (weightsSeed == 0 ? BotWeights.Default : BotWeights.Default.Vary(new Random(weightsSeed))) with { Resign = 0.002 };

    private static int Setting(string name, int fallback)
        => int.TryParse(Environment.GetEnvironmentVariable(name), out var value) && value > 0 ? value : fallback;
}
