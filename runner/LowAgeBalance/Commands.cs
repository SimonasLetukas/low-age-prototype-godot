using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Newtonsoft.Json;

namespace LowAgeBalance;

/// <summary>What the console tool does (see <see cref="Help"/>).</summary>
public static class Commands
{
    private const string Help = """
        The arena: fights in the real rules, to measure balance. Files are in runner/LowAgeBalance/fights.

          run <file> [--times <n>] [--minutes <m>] [--only <text>]   fights a file's fights and writes a report
          puzzles [--only <text>]                                    whether the trying fighter finds the designer's tricks
          page <fights.json>                                         the counters page, from a run of counters.json
          strikes                                                    how many strikes each unit needs to kill each other one
          log [--port <n>]                                           writes an entry of the balance log in the browser
          watch <file> <part of a fight's title> [--seed <n>]        one fight, choice by choice
        """;

    private static string Folder([CallerFilePath] string source = "") => Path.Combine(Path.GetDirectoryName(source)!, "fights");

    private static string DataJson([CallerFilePath] string source = "")
        => File.ReadAllText(Path.Combine(Path.GetDirectoryName(source)!, "..", "..", "data", "data.json"));

    public static int Run(string[] args)
    {
        switch (args.FirstOrDefault())
        {
            case "run":
                Fight(args[1], Option(args, "--times"), Option(args, "--minutes"), Option(args, "--only"));
                return 0;
            case "watch":
                Watch(args[1], args[2], int.Parse(Option(args, "--seed") ?? "1"));
                return 0;
            case "page":
                WritePage(args[1]);
                return 0;
            case "log":
                Log(int.Parse(Option(args, "--port") ?? "5270"), args.Contains("--no-browser") is false);
                return 0;
            case "strikes":
                Console.WriteLine(Strikes.Table(Experiment.Read(Path.Combine(Folder(), "counters.json")), DataJson()));
                return 0;
            case "puzzles":
                return Puzzles(Option(args, "--only"));
            default:
                Console.WriteLine(Help);
                return args.Length == 0 ? 0 : 1;
        }
    }

    private static string Root([CallerFilePath] string source = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(source)!, "..", ".."));

    private static void WritePage(string fightsPath, [CallerFilePath] string source = "")
    {
        var fights = JsonConvert.DeserializeObject<List<Fought>>(File.ReadAllText(fightsPath))!;
        var to = Path.Combine(Root(), "docs", "balance", "counters.html");
        File.WriteAllText(to, CountersPage.Of(File.ReadAllText(Path.Combine(Path.GetDirectoryName(source)!, "counters.html")),
            Experiment.Read(Path.Combine(Folder(), "counters.json")), fights, DataJson(),
            File.ReadAllText(Path.Combine(Root(), "data", "visual.json")), asset => File.ReadAllBytes(Path.Combine(Root(), asset)),
            $"{File.GetLastWriteTime(fightsPath):yyyy-MM-dd}, {Save.CurrentGameVersion}, data {Data.Blueprint.ComputeHash(DataJson())}"));
        Console.WriteLine($"Written {to}");
    }

    private static string? Option(string[] args, string name)
        => Array.IndexOf(args, name) is var at and >= 0 && at + 1 < args.Length ? args[at + 1] : null;

    private static IFighter FighterOf(Experiment experiment, Fight fight, int side, int seed)
        => (side == 0 ? fight.FirstPlays : fight.SecondPlays) is { } manner
            ? new SimpleFighter(new Random(seed * 2 + side), Enum.Parse<Manner>(manner, true))
            : new TryingFighter(new Random(seed * 2 + side), experiment.Thoroughness);

    /// <summary>Fights it; when nobody was lost because those who have to come stayed away, once more with them charging.</summary>
    private static Outcome FightOut(Arena arena, Experiment experiment, Fight fight, Variant variant, int seed)
    {
        var outcome = arena.Fight(fight, variant, seed, side => FighterOf(experiment, fight, side, seed));
        if (fight.StormedBy is not { } comes || outcome.IsDecided || (comes == 0 ? outcome.Lost.Second : outcome.Lost.First) > 0)
            return outcome;

        return arena.Fight(fight, variant, seed, side => side == comes
            ? new SimpleFighter(new Random(seed * 2 + side), Manner.Charging)
            : FighterOf(experiment, fight, side, seed)) with { WasMadeToCome = true };
    }

    /// <summary>
    /// Whoever won a matchup clearly fights an ever dearer army of the loser, until it doesn't; with the first variant.
    /// </summary>
    private static void FightDearer(Arena arena, Experiment experiment, Matchups matchups, IReadOnlyDictionary<string, int> cost,
        int rounds, List<Fight> fights, ConcurrentBag<Outcome> outcomes, Stopwatch watch)
    {
        var variant = experiment.Variants[0];
        var last = (from first in matchups.First from second in matchups.Second
            let fight = fights.FirstOrDefault(each => each.First.ContainsKey(first) && each.Second.ContainsKey(second))
            where fight is not null
            select (first, second, fight, firstWins: (bool?)null)).ToList();
        foreach (var scale in matchups.Scales)
        {
            last = last.Select(each => (each, value: Report.Mean(outcomes.Where(outcome => outcome.Fight == each.fight && outcome.Variant == variant)
                    .Select(outcome => outcome.Value).ToList())))
                .Where(each => Report.IsClear(each.value) && (each.each.firstWins is not { } won || won == each.value.Mean > 0))
                .Select(each => (each.each.first, each.each.second, fight: matchups.Dearer(each.each.fight, each.each.first, each.each.second,
                    each.value.Mean > 0, scale, cost), firstWins: (bool?)(each.value.Mean > 0))).ToList();
            fights.AddRange(last.Select(each => each.fight));
            Parallel.ForEach(Partitioner.Create((from seed in Enumerable.Range(1, rounds) from each in last select (each.fight, seed)).ToList(),
                EnumerablePartitionerOptions.NoBuffering), Limits, each =>
            {
                var outcome = FightOut(arena, experiment, each.fight, variant, each.seed);
                outcomes.Add(outcome);
                Console.WriteLine($"x{scale} {watch.Elapsed.TotalSeconds,4:0} s: {each.fight.Title}, {each.seed}: {outcome.Value:+0.00;-0.00}");
            });
        }
    }

    private static void Fight(string file, string? times, string? minutes, string? only)
    {
        var experiment = Experiment.Read(Path.Combine(Folder(), file));
        var json = DataJson();
        var arena = new Arena(experiment, json);
        var fights = experiment.Fights.Concat(
                from first in experiment.Pairs?.First ?? []
                from second in experiment.Pairs?.Second ?? []
                select new Fight { First = first, Second = second })
            .Concat(experiment.Matchups?.Fights(new Practices(json).ScrapsOf(experiment.Matchups), new Practices(json).Holding()) ?? [])
            .Where(fight => only is null || fight.Title.Contains(only, StringComparison.OrdinalIgnoreCase)).ToList();

        // Every fight once before any is fought again, so that a run that has to stop knows as much about each
        var rounds = int.Parse(times ?? experiment.Times.ToString());
        var limit = TimeSpan.FromMinutes(double.Parse(minutes ?? "0"));
        var all = (from seed in Enumerable.Range(1, rounds) from fight in fights from variant in experiment.Variants
            select (fight, variant, seed)).ToList();
        var (watch, outcomes) = (Stopwatch.StartNew(), new ConcurrentBag<Outcome>());
        Parallel.ForEach(Partitioner.Create(all, EnumerablePartitionerOptions.NoBuffering), Limits, each =>
        {
            if (limit > TimeSpan.Zero && watch.Elapsed > limit)
                return;
            var since = watch.Elapsed;
            var outcome = FightOut(arena, experiment, each.fight, each.variant, each.seed);
            outcomes.Add(outcome);
            Console.WriteLine($"{outcomes.Count,4} of {all.Count}, {watch.Elapsed.TotalSeconds,4:0} s: {each.fight.Title}, {each.variant.Name}, " +
                              $"{each.seed}: {outcome.Value:+0.00;-0.00}, {outcome.Turns} turns, {(watch.Elapsed - since).TotalSeconds:0} s");
        });

        if (experiment.Matchups is { Scales.Count: > 0 } matchups)
            FightDearer(arena, experiment, matchups, new Practices(json).ScrapsOf(matchups), rounds, fights, outcomes, watch);

        var ordered = outcomes.OrderBy(each => fights.IndexOf(each.Fight)).ThenBy(each => each.Seed).ToList();
        var name = Path.GetFileNameWithoutExtension(file);
        var report = Report.Of(experiment, name, ordered,
            $"{DateTime.Now:yyyy-MM-dd HH:mm}, {Save.CurrentGameVersion}, data {Data.Blueprint.ComputeHash(json)}, " +
            $"{ordered.Count(each => each.Fight.Scale == 1)} of {all.Count} fights and {ordered.Count(each => each.Fight.Scale != 1)} at other prices " +
            $"in {watch.Elapsed.TotalMinutes:0.0} minutes; each order tried out over " +
            $"{experiment.Thoroughness.Turns} turns.");
        var folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "lowage-arena", $"{DateTime.Now:yyyyMMdd-HHmmss}-{name}"));
        File.WriteAllText(Path.Combine(folder.FullName, "report.md"), report);
        File.WriteAllLines(Path.Combine(folder.FullName, "fights.csv"), ordered.Select(each => string.Join(";",
            each.Fight.Title, each.Variant.Name, each.Seed, each.Value.ToString("0.000"), each.Turns, each.IsDecided, each.Lost.First, each.Lost.Second)));
        File.WriteAllText(Path.Combine(folder.FullName, "fights.json"), JsonConvert.SerializeObject(ordered.Select(each => new Fought(
            each.Fight.First, each.Fight.Second, each.Variant.Name, each.Seed, Math.Round(each.Value, 3), each.Turns, each.IsDecided,
            each.Lost.First, each.Lost.Second, each.WasMadeToCome) { Scale = each.Fight.Scale }), Formatting.Indented));
        Console.WriteLine(report);
        Console.WriteLine($"Report: {Path.Combine(folder.FullName, "report.md")}");
    }

    private static void Log(int port, bool openBrowser, [CallerFilePath] string source = "")
    {
        var page = File.ReadAllText(Path.Combine(Path.GetDirectoryName(source)!, "log.html"));
        try
        {
            new LogTool(Root(), page, Save.CurrentGameVersion).Serve(port, address =>
            {
                Console.WriteLine($"The balance log is at {address}, until this is stopped (Ctrl+C).");
                if (openBrowser)
                    Process.Start(new ProcessStartInfo(address) { UseShellExecute = true });
            });
        }
        catch (InvalidOperationException exception)
        {
            Console.WriteLine(exception.Message);
        }
    }

    private static int Puzzles(string? only)
    {
        var experiment = Experiment.Read(Path.Combine(Folder(), "puzzles.json"));
        var arena = new Arena(experiment, DataJson());
        var puzzles = experiment.Fights.Where(each => only is null || each.Title.Contains(only, StringComparison.OrdinalIgnoreCase)).ToList();
        var watch = Stopwatch.StartNew();
        var fought = new System.Collections.Concurrent.ConcurrentBag<Outcome>();
        var fights = puzzles.SelectMany(_ => Enumerable.Range(1, experiment.Times), (puzzle, seed) => (puzzle, seed)).ToList();
        Parallel.ForEach(Partitioner.Create(fights, EnumerablePartitionerOptions.NoBuffering), Limits, fight => fought.Add(
            arena.Fight(fight.puzzle, experiment.Variants[0], fight.seed, side => FighterOf(experiment, fight.puzzle, side, fight.seed))));

        var solved = 0;
        foreach (var puzzle in puzzles)
        {
            var tries = fought.Where(each => each.Fight == puzzle).OrderBy(each => each.Seed).ToList();
            var sign = puzzle.FirstPlays is null ? 1 : -1;
            var times = tries.Count(each => (puzzle.Solved?.Value is not { } value || each.Value * sign >= value)
                                            && (puzzle.Solved?.Uses is not { } ability || each.Choices.Any(choice => choice.Order.Ability?.ToString() == ability))
                                            && (puzzle.Solved?.Trade is not { } trade || Traded(each, sign) >= trade));
            solved += times * 2 > tries.Count ? 1 : 0;
            Console.WriteLine($"{(times * 2 > tries.Count ? "solved  " : "unsolved")} {times} of {tries.Count}  {puzzle.Title}");
            Console.WriteLine($"           values {string.Join(" ", tries.Select(each => $"{each.Value * sign:+0.00;-0.00}"))}; used " +
                              string.Join(", ", tries.SelectMany(each => each.Choices).Where(choice => choice.Order.Ability is not null)
                                  .GroupBy(choice => choice.Order.Ability!.ToString()).OrderByDescending(uses => uses.Count())
                                  .Select(uses => $"{uses.Key} {uses.Count()} (gain {uses.Average(use => use.Gain):+0.00;-0.00})").DefaultIfEmpty("no ability")));
        }

        Console.WriteLine($"{solved} of {puzzles.Count} solved, {watch.Elapsed.TotalSeconds:0} s");
        return 0;
    }

    /// <summary>What the enemy of the puzzle's army lost for each Scrap that army did.</summary>
    private static double Traded(Outcome outcome, int sign)
    {
        var (own, enemy) = sign > 0 ? outcome.Lost : (outcome.Lost.Second, outcome.Lost.First);
        return own > 0 ? enemy / own : enemy > 0 ? double.PositiveInfinity : 0;
    }

    /// <summary>A fight on every core but two.</summary>
    private static ParallelOptions Limits => new() { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 2) };

    private static void Watch(string file, string title, int seed)
    {
        var experiment = Experiment.Read(Path.Combine(Folder(), file));
        var arena = new Arena(experiment, DataJson());
        var fight = experiment.Fights.First(each => each.Title.Contains(title, StringComparison.OrdinalIgnoreCase));
        Console.WriteLine($"{fight.Title}, seed {seed}");
        var watch = Stopwatch.StartNew();
        foreach (var variant in experiment.Variants)
        {
            var outcome = arena.Fight(fight, variant, seed, side =>
            {
                var fighter = FighterOf(experiment, fight, side, seed);
                if (fighter is not TryingFighter trying)
                    return fighter;
                trying.Chosen += choice => Console.WriteLine($"  turn {choice.Turn,2} {choice.Actor.Blueprint.Id,-20} " +
                    $"{choice.Order.Name,-45} {choice.Value,6:+0.00;-0.00} (gain {choice.Gain:+0.00;-0.00}) of {choice.Orders}, " +
                    $"at {choice.Actor.PrimaryPosition} with {Side.VitalsOf(choice.Actor):0}");
                return trying;
            });
            Console.WriteLine($"{variant.Name}: {outcome.Value:+0.00;-0.00} after {outcome.Turns} turns, " +
                              $"{watch.Elapsed.TotalSeconds:0.0} s");
        }
    }
}
