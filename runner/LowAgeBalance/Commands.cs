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
          page <fights.json>                                         the counters page and what the plans' bots go by, from a run of counters.json
          target                                                     the page to check the counter target for gaps, from docs/balance/counter-target.md
          games <map> [--times <n>] [--turns <n>] [--with <file>]    whole games, each side's plans against each other's; with
                                                                     each variant of the content in a file of fights
          game <map> <plan> <plan> [--seed <n>] [--turns <n>] [--save <file>]   one whole game between two plans, turn by turn
          dashboard [--of <folder>]                                  a page over the metrics of games, by default those played here
          metrics <save>... [--of <folder>] [--content <data.json>]  the metrics of saved games, by replaying them
          plan <game's id> [--of <folder>]                           each side's plan, read out of a game's metrics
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
            case "target":
                WriteTarget();
                return 0;
            case "games":
                Games(args[1], int.Parse(Option(args, "--times") ?? "4"), int.Parse(Option(args, "--turns") ?? "40"), Option(args, "--with"));
                return 0;
            case "game":
                Game(args[1], args[2], args[3], int.Parse(Option(args, "--seed") ?? "1"), int.Parse(Option(args, "--turns") ?? "40"),
                    Option(args, "--save"));
                return 0;
            case "dashboard":
                ShowDashboard(MetricsFolder(args), args.Contains("--no-browser") is false);
                return 0;
            case "metrics":
                MakeMetrics(args.Skip(1).TakeWhile(arg => arg.StartsWith("--") is false).ToList(), MetricsFolder(args), Option(args, "--content"));
                return 0;
            case "plan":
                ReadPlans(Guid.Parse(args[1]), MetricsFolder(args));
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

        var matchups = Experiment.Read(Path.Combine(Folder(), "counters.json")).Matchups!;
        var lines = matchups.First.Select(first => $"  \"{first}\": {{ " + string.Join(", ", matchups.Second
            .Select(second => (second, values: fights.Where(fight => fight.Scale == 1 && fight.First.ContainsKey(first) && fight.Second.ContainsKey(second))
                .Select(fight => fight.Value).ToList())).Where(each => each.values.Count > 0)
            .Select(each => $"\"{each.second}\": {each.values.Average():0.##}")) + " }");
        File.WriteAllText(MatchupsFile, $"{{\n{string.Join(",\n", lines)}\n}}\n");
        Console.WriteLine($"Written {Path.GetFullPath(MatchupsFile)}");
    }

    private static void WriteTarget()
    {
        File.WriteAllText(TargetPage, TargetPageOf(File.ReadAllText(Path.ChangeExtension(TargetPage, "md"))));
        Console.WriteLine($"Written {TargetPage}");
    }

    /// <summary>The page over the counter target, next to the file it is made from.</summary>
    public static string TargetPage => Path.Combine(Root(), "docs", "balance", "counter-target.html");

    /// <param name="markdown">The file with the target.</param>
    public static string TargetPageOf(string markdown)
    {
        var content = ArenaContent.Read(DataJson());
        var factionOf = content.Entities.Units.ToDictionary(unit => unit.DisplayName,
            unit => content.Factions.Single(faction => faction.Id.Equals(unit.OriginalFaction)).DisplayName);
        return PageTemplate.Fill(File.ReadAllText(Path.Combine(Root(), "runner", "LowAgeBalance", "target.html")), new CounterTarget(markdown, factionOf));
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

    private static string MatchupsFile => Path.Combine(Folder(), "..", "matchups.json");

    /// <summary>One of the game's maps (assets/maps), by its name, as a text grid.</summary>
    public static string MapOf(string name) => MapImage.ToTextGrid(File.ReadAllBytes(Path.Combine(Root(), "assets", "maps", $"{name}.png")));

    /// <summary>Whole games on one of the game's maps, by its name.</summary>
    /// <param name="changes">What of the content is changed.</param>
    public static WholeGames GamesOn(string map, IReadOnlyList<ContentChange>? changes = null) => new(ArenaContent.Changed(DataJson(), changes ?? []),
        MapOf(map), map,
        JsonConvert.DeserializeObject<Dictionary<string, Dictionary<string, double>>>(File.ReadAllText(MatchupsFile))!
            .SelectMany(first => first.Value.SelectMany(second => new[]
                { ((first.Key, second.Key), second.Value), ((second.Key, first.Key), -second.Value) }))
            .ToDictionary(each => each.Item1, each => each.Item2));

    /// <summary>Every plan there is, by its file's name.</summary>
    public static IReadOnlyDictionary<string, Plan> Plans => Directory.GetFiles(Path.Combine(Folder(), "..", "plans"), "*.json").Order(StringComparer.Ordinal)
        .ToDictionary(path => Path.GetFileNameWithoutExtension(path), path => Plan.Read(File.ReadAllText(path)));

    private static string RunFolder(string what)
        => Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "lowage-arena", $"{DateTime.Now:yyyyMMdd-HHmmss}-{what}")).FullName;

    private static void Games(string map, int times, int turns, string? with)
    {
        var experiment = with is null ? null : Experiment.Read(Path.Combine(Folder(), with));
        var variants = experiment?.Variants ?? [new Variant()];
        var plans = Plans.Values.GroupBy(plan => plan.Faction).ToList();
        if (plans.Count != 2)
            throw new InvalidOperationException("The plans have to be of two factions.");
        var (watch, played) = (Stopwatch.StartNew(), new ConcurrentBag<(Variant Variant, PlayedGame Game)>());
        var folder = RunFolder("games");
        var games = variants.ToDictionary(variant => variant, variant => GamesOn(map, [..experiment?.Content ?? [], ..variant.Content]));
        var all = (from seed in Enumerable.Range(1, times) from first in plans[0] from second in plans[1] from variant in variants
            select (first, second, seed, variant)).ToList();
        Parallel.ForEach(Partitioner.Create(all, EnumerablePartitionerOptions.NoBuffering), Limits, each =>
        {
            var game = games[each.variant].Play(each.first, each.second, each.seed, turns, new MetricsFiles(FolderOf(each.variant)));
            played.Add((each.variant, game));
            var record = game.Record;
            Console.WriteLine($"{played.Count,3} of {all.Count}, {watch.Elapsed.TotalSeconds,4:0} s: {each.variant.Name} {each.first.Name} against " +
                $"{each.second.Name}, {each.seed}: {(record.Winner is { } winner ? $"won by {(winner == 0 ? "the first" : "the second")}" : "undecided")} " +
                $"after turn {record.LastTurn}, lead {record.LeadAt(record.LastTurn):+0.00;-0.00}, {game.Seconds:0} s");
        });

        var hash = Data.Blueprint.ComputeHash(DataJson());
        var how = $"{DateTime.Now:yyyy-MM-dd HH:mm}, {Save.CurrentGameVersion}, data {hash}, on {map}: {played.Count} games of {turns} turns at most, " +
                  $"in {watch.Elapsed.TotalMinutes:0.0} minutes.";
        var perVariant = variants.Select(variant => (variant, games: played.Where(each => each.Variant == variant).Select(each => each.Game)
            .OrderBy(game => game.Seed).ThenBy(game => game.First.Name).ThenBy(game => game.Second.Name).ToList())).ToList();
        var report = variants.Count == 1 ? GamesReport.Of(perVariant[0].games, how)
            : GamesReport.Compare(experiment!.Question, perVariant.Select(each => (each.variant.Name, (IReadOnlyList<PlayedGame>)each.games)).ToList(), how);
        var path = Path.Combine(folder, "report.md");
        File.WriteAllText(path, report);
        Console.WriteLine($"{report}\nReport: {path}");
        foreach (var variant in variants)
            ShowDashboard(FolderOf(variant), openBrowser: false);

        string FolderOf(Variant variant) => variants.Count == 1 ? folder
            : Directory.CreateDirectory(Path.Combine(folder, string.Concat(variant.Name.Select(letter => char.IsLetterOrDigit(letter) ? letter : '-')))).FullName;
    }

    private static void Game(string map, string first, string second, int seed, int turns, string? saveTo)
    {
        var folder = RunFolder("game");
        var played = GamesOn(map).Play(Plans[first], Plans[second], seed, turns, new MetricsFiles(folder), Console.WriteLine, save =>
        {
            if (saveTo is not null)
                File.WriteAllText(saveTo, save.ToJson());
        });
        var record = played.Record;
        Console.WriteLine($"{(record.Winner is { } winner ? $"won by {(winner == 0 ? first : second)}{(record.IsResigned ? ", the other resigned," : "")}" : "undecided")} after turn {record.LastTurn}, " +
                          $"lead {record.LeadAt(record.LastTurn):+0.00;-0.00}, swings {string.Join(", ", record.Swings)}, {played.Seconds:0.0} s\n{played.Commands}");
        ShowDashboard(folder, openBrowser: false);
    }

    /// <summary>Where metrics are: given, or where the game writes them for its players (user://metrics).</summary>
    private static string MetricsFolder(string[] args) => Option(args, "--of") ?? Path.Combine(Environment.GetFolderPath(
        OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() ? Environment.SpecialFolder.ApplicationData : Environment.SpecialFolder.LocalApplicationData),
        OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() ? "Godot" : "godot", "app_userdata", "LowAge", "metrics");

    private static void MakeMetrics(IReadOnlyList<string> saves, string folder, string? content)
    {
        foreach (var path in saves)
        {
            var save = Save.FromJson(File.ReadAllText(path));
            var doubts = SaveMetrics.Write(save, new ContentHistory(Root(), content is null ? null : [File.ReadAllText(content)]),
                new MetricsFiles(folder));
            Console.WriteLine($"{Path.GetFileName(path)}: written as {save.GameId} in {folder}");
            foreach (var doubt in doubts)
                Console.WriteLine($"  Careful: {doubt}");
        }
    }

    private static void ReadPlans(Guid id, string folder)
    {
        var game = GameRecord.Read(new MetricsFiles(folder), id) ?? throw new InvalidOperationException(
            $"The metrics of {id} in {folder} don't tell a whole game: make them from its save (metrics <save>).");
        foreach (var side in new[] { 0, 1 })
            Console.WriteLine($"{game.About(side).PlayerName}, {game.About(side).FactionId}:\n{PlanReader.ToJson(PlanReader.Of(game, side, "recorded", ArenaContent.Read(DataJson())))}");
    }

    /// <summary>Writes the dashboard next to the metrics it shows.</summary>
    private static void ShowDashboard(string folder, bool openBrowser, [CallerFilePath] string source = "")
    {
        var files = new MetricsFiles(folder);
        var games = files.Games.Select(id => GameRecord.Read(files, id)).ToList();
        var path = Path.Combine(folder, "dashboard.html");
        File.WriteAllText(path, Dashboard.Of(File.ReadAllText(Path.Combine(Path.GetDirectoryName(source)!, "dashboard.html")),
            games.OfType<GameRecord>(), ArenaContent.Read(DataJson()), games.Count(game => game is null)));
        Console.WriteLine($"Written {path}: {games.Count(game => game is not null)} games, {games.Count(game => game is null)} left out (from before the metrics told enough)");
        if (openBrowser)
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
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
