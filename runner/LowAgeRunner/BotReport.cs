using System.Text;
using System.Text.RegularExpressions;

namespace LowAgeRunner;

/// <summary>
/// Collects what bot games found (thread-safe, so games can run in parallel) and writes it as one markdown report:
/// a summary by severity, the groups of games, the checks run, the problems grouped across games (by kind and what
/// they point to), the games with problems and the problems by kind, each with its first occurrence in detail (what
/// led there, and how to reproduce it). A problem repeated on the same subject in a game is counted, not listed again.
/// Problems that match a <see cref="KnownIssue"/> are listed apart and don't count as new. Files (e.g. a game's save)
/// are written next to the report. See docs/claude/testing.md, bot games.
/// </summary>
public sealed class BotReport(string title, string content, IReadOnlyList<BotReport.KnownIssue>? knownIssues = null)
{
    private readonly object _lock = new();
    private readonly List<GameRow> _games = [];
    private readonly Dictionary<(int Seed, string Kind, string SubjectId), Problem> _problems = [];
    private readonly Dictionary<string, int> _checks = [];
    private readonly List<(int Seed, Liveness.TurnMeasure Turn)> _turns = [];
    private readonly Dictionary<string, string> _files = [];
    private readonly HashSet<KnownIssue> _knownWithContext = [];
    private readonly Dictionary<int, List<string>> _filesBySeed = [];

    /// <summary>
    /// How to play a game again on its own, by its seed (a command line), if known; none for a problem of the whole run
    /// (no such game).
    /// </summary>
    public Func<int, string?>? Reproduction { get; init; }

    /// <summary>A section of statistical signals over the games (see <see cref="BotStatistics"/>), if any.</summary>
    public Func<string>? Signals { get; init; }

    /// <summary>Notes about the run itself (e.g. how its seeds were chosen), listed under the header.</summary>
    public List<string> Notes { get; } = [];

    /// <summary>How bad a kind of problem is, worst first.</summary>
    public enum Severity { Crash, Desync, ReplayMismatch, Stall, RuleViolation, Suspicious }

    /// <summary>The severity of a kind of problem (by its kind's prefix).</summary>
    public static Severity SeverityOf(string kind) => kind switch
    {
        _ when kind.StartsWith("Exception") => Severity.Crash,
        _ when kind.StartsWith("Peers diverged") => Severity.Desync,
        _ when kind.StartsWith("Save replay") || kind.StartsWith("Determinism") || kind.StartsWith("Serialization")
            => Severity.ReplayMismatch,
        _ when kind.StartsWith("Liveness") || kind.StartsWith("Runaway") => Severity.Stall,
        _ when kind.StartsWith("Game: ") || kind.StartsWith("Games: ") => Severity.Suspicious,
        _ => Severity.RuleViolation
    };

    private static string Name(Severity severity) => severity switch
    {
        Severity.ReplayMismatch => "replay mismatch",
        Severity.RuleViolation => "rule violation",
        _ => severity.ToString().ToLowerInvariant()
    };
    /// <summary>
    /// A problem already recorded (e.g. a bug to fix later): problems it matches are reported as known, not as new.
    /// </summary>
    /// <param name="Reference">Where it is recorded, e.g. "testing.md, Known issues".</param>
    public sealed record KnownIssue(string Description, string Reference, Func<Problem, bool> Matches);

    /// <summary>One problem, where it first appeared and how often.</summary>
    public sealed record Problem(int Seed, string Kind, string Subject, string Detail, string Where)
    {
        public int Count { get; set; } = 1;

        public Severity Severity => SeverityOf(Kind);

        /// <summary>What led there, when it was first seen (e.g. the last events and commands).</summary>
        public string? Context { get; set; }

        /// <summary>
        /// The content item or code it points to: the subject's blueprint, or an exception's first frame in the game.
        /// </summary>
        public string PointsTo => Subject.Length > 0 && BlueprintOfSubject.Match(Subject) is { Success: true } match
            ? match.Groups[1].Value
            : Kind.StartsWith("Exception") && Detail.Split(" — ") is [_, var frames, ..]
                ? frames.Split(" < ")[0].Split(" in ")[0].Replace("at ", "")
                : Subject.Contains(' ') ? "—" : Subject; // e.g. an event type

        private static readonly Regex BlueprintOfSubject = new(@"^([a-z0-9-]+) \(player \d");

        /// <summary>The known issue it matches (none: a new problem).</summary>
        public KnownIssue? Known { get; set; }
    }

    /// <param name="Group">The group of games it belongs to (e.g. its weights).</param>
    public sealed record GameRow(int Seed, string Group, string Delivery, string Weights, int Turns, bool Ended,
        string Result, TimeSpan Duration, string Accepted);

    public IReadOnlyList<Problem> Problems
    {
        get
        {
            lock (_lock)
                return _problems.Values.ToList();
        }
    }

    /// <summary>The problems no known issue matches.</summary>
    public IReadOnlyList<Problem> NewProblems => Problems.Where(problem => problem.Known is null).ToList();

    /// <param name="context">What led there (e.g. the last events), only asked for when first seen.</param>
    /// <returns>Whether it was seen for the first time (on this subject in this game).</returns>
    public bool Add(int seed, string kind, string subject, string subjectId, string detail, string where,
        Func<string>? context = null)
    {
        lock (_lock)
        {
            if (_problems.TryGetValue((seed, kind, subjectId), out var existing))
            {
                existing.Count++;
                return false;
            }

            var problem = new Problem(seed, kind, subject, detail, where);
            problem.Known = knownIssues?.FirstOrDefault(issue => issue.Matches(problem));
            _problems[(seed, kind, subjectId)] = problem;
            // What led there: for every new problem, and for one example of each known issue (they are many)
            if (problem.Known is null || _knownWithContext.Add(problem.Known))
                problem.Context = context?.Invoke();
            return true;
        }
    }

    /// <summary>Whether the game had problems no known issue matches.</summary>
    public bool HasNewProblems(int seed)
    {
        lock (_lock)
            return _problems.Values.Any(problem => problem.Seed == seed && problem.Known is null);
    }

    /// <summary>A file to write next to the report (e.g. a game's save, or snapshots that differ).</summary>
    public void AddFile(int seed, string name, string contents)
    {
        lock (_lock)
        {
            _files[name] = contents;
            (_filesBySeed.TryGetValue(seed, out var names) ? names : _filesBySeed[seed] = []).Add(name);
        }
    }

    /// <summary>Adds how often each check ran in a game (summed over the games, listed in the report).</summary>
    public void AddChecks(IReadOnlyDictionary<string, int> checks)
    {
        lock (_lock)
        {
            foreach (var (check, count) in checks)
                _checks[check] = _checks.GetValueOrDefault(check) + count;
        }
    }

    /// <summary>Adds a game's turns (the report lists the slowest and the busiest).</summary>
    public void AddTurns(int seed, IEnumerable<Liveness.TurnMeasure> turns)
    {
        lock (_lock)
            _turns.AddRange(turns.Select(turn => (seed, turn)));
    }

    public void AddGame(GameRow game)
    {
        lock (_lock)
            _games.Add(game);
    }

    public string ToMarkdown()
    {
        lock (_lock)
        {
            var problems = _problems.Values.OrderBy(problem => problem.Kind).ThenBy(problem => problem.Seed).ToList();
            var fresh = problems.Where(problem => problem.Known is null).ToList();
            var known = problems.Where(problem => problem.Known is not null).ToList();
            var text = new StringBuilder();
            text.AppendLine($"# {title}");
            text.AppendLine();
            text.AppendLine($"{DateTime.Now:yyyy-MM-dd HH:mm}, {content}, {_games.Count} games in " +
                            $"{_games.Select(game => game.Group).Distinct().Count()} groups, " +
                            $"{_games.Count(game => game.Ended)} ended.");
            text.AppendLine();
            foreach (var note in Notes)
            {
                text.AppendLine(note);
                text.AppendLine();
            }

            text.AppendLine("## Summary");
            text.AppendLine();
            text.AppendLine(fresh.Count == 0
                ? "No new problems found."
                : $"{fresh.Count} new problems of {fresh.Select(p => p.Kind).Distinct().Count()} kinds in " +
                  $"{fresh.Select(p => p.Seed).Distinct().Count()} of {_games.Count} games:");
            foreach (var kind in fresh.GroupBy(problem => problem.Kind)
                         .OrderBy(kind => SeverityOf(kind.Key)).ThenBy(kind => kind.Key))
                text.AppendLine($"- {Name(SeverityOf(kind.Key))}: **{kind.Key}**: {kind.Count()} (games " +
                                $"{string.Join(", ", kind.Select(p => p.Seed).Distinct().Take(20))}" +
                                $"{(kind.Select(p => p.Seed).Distinct().Count() > 20 ? ", …" : "")}), " +
                                $"{kind.Sum(problem => problem.Count)} occurrences");
            if (known.Count > 0)
            {
                text.AppendLine();
                text.AppendLine("Known issues seen (not counted as new):");
                foreach (var issue in known.GroupBy(problem => problem.Known!))
                    text.AppendLine($"- {issue.Key.Description} ({issue.Key.Reference}): " +
                                    $"{issue.Select(p => p.Seed).Distinct().Count()} games");
            }

            text.AppendLine();

            text.AppendLine("## Groups");
            text.AppendLine();
            text.AppendLine("| Group | Games | Ended | Average turns | Games with new problems | Time (sum) | Weights |");
            text.AppendLine("|---|---|---|---|---|---|---|");
            foreach (var group in _games.GroupBy(game => game.Group).OrderBy(group => group.Key))
                text.AppendLine($"| {group.Key} | {group.Count()} | {group.Count(game => game.Ended)} | " +
                                $"{group.Average(game => game.Turns):0.0} | " +
                                $"{group.Count(game => fresh.Any(problem => problem.Seed == game.Seed))} | " +
                                $"{group.Sum(game => game.Duration.TotalSeconds):0} s | {group.First().Weights} |");
            text.AppendLine();

            if (Signals is not null)
                text.Append(Signals());

            if (_checks.Count > 0)
            {
                text.AppendLine("## Checks run");
                text.AppendLine();
                text.AppendLine("How often each check ran, over all games (a check that never runs checks " +
                                "nothing):");
                text.AppendLine();
                foreach (var (check, count) in _checks.OrderBy(pair => pair.Key))
                    text.AppendLine($"- {check}: {count}");
                text.AppendLine();
            }

            if (problems.Count > 0)
            {
                text.AppendLine("## Problems across games");
                text.AppendLine();
                text.AppendLine("Grouped by kind and what they point to (the subject's blueprint, or an exception's " +
                                "first frame), worst first; the smallest seed is the one to look at first.");
                text.AppendLine();
                text.AppendLine("| Severity | Kind | Points to | Games | Smallest seed | Known issue |");
                text.AppendLine("|---|---|---|---|---|---|");
                foreach (var group in problems.GroupBy(problem => (problem.Kind, problem.PointsTo))
                             .OrderBy(group => SeverityOf(group.Key.Kind))
                             .ThenBy(group => group.First().Known is not null)
                             .ThenByDescending(group => group.Select(problem => problem.Seed).Distinct().Count()))
                    text.AppendLine($"| {Name(SeverityOf(group.Key.Kind))} | {group.Key.Kind} | " +
                                    $"{group.Key.PointsTo} | " +
                                    $"{group.Select(problem => problem.Seed).Distinct().Count()} | " +
                                    $"{group.Min(problem => problem.Seed)} | " +
                                    $"{(group.First().Known is { } issue ? "yes" : "")} |");
                text.AppendLine();
            }

            if (_turns.Count > 0)
            {
                text.AppendLine("## Slowest and busiest turns");
                text.AppendLine();
                text.AppendLine("Reported, not checked (games run in parallel, so times vary); a turn with more than " +
                                $"{Liveness.DefaultMaximumEventsPerTurn} events is a runaway and is stopped.");
                foreach (var (title, order) in new (string, Func<(int Seed, Liveness.TurnMeasure Turn), double>)[]
                         {
                             ("Slowest", entry => entry.Turn.Duration.TotalMilliseconds),
                             ("Busiest", entry => entry.Turn.Events)
                         })
                {
                    text.AppendLine();
                    text.AppendLine($"| {title} | Game | Turn | Events | Time | Mostly |");
                    text.AppendLine("|---|---|---|---|---|---|");
                    foreach (var ((seed, turn), rank) in _turns.OrderByDescending(order).Take(5)
                                 .Select((entry, index) => (entry, index + 1)))
                        text.AppendLine($"| {rank} | {seed} | {turn.Turn} | {turn.Events} | " +
                                        $"{turn.Duration.TotalMilliseconds:0} ms | {turn.DominantEvents} |");
                }

                text.AppendLine();
            }

            var troubled = _games.Where(game => problems.Any(problem => problem.Seed == game.Seed))
                .OrderBy(game => game.Seed).ToList();
            if (troubled.Count > 0)
            {
                text.AppendLine("## Games with problems");
                text.AppendLine();
                text.AppendLine("| Seed | Group | Delivery | Turns | Result | Problems | Files | Accepted commands |");
                text.AppendLine("|---|---|---|---|---|---|---|---|");
                foreach (var game in troubled)
                    text.AppendLine($"| {game.Seed} | {game.Group} | {game.Delivery} | {game.Turns} | {game.Result} | " +
                                    $"{problems.Count(problem => problem.Seed == game.Seed)} | " +
                                    $"{string.Join(", ", _filesBySeed.GetValueOrDefault(game.Seed) ?? [])} | " +
                                    $"{game.Accepted} |");
                text.AppendLine();
            }

            if (problems.Count == 0)
                return text.ToString();

            text.AppendLine("## Problems");
            foreach (var kind in problems.GroupBy(problem => problem.Kind))
            {
                text.AppendLine();
                text.AppendLine($"### {kind.Key}");
                foreach (var problem in kind)
                {
                    text.AppendLine();
                    text.AppendLine($"- **Game {problem.Seed}**: {problem.Subject}: {problem.Detail}" +
                                    (problem.Count > 1 ? $" (seen {problem.Count} times)" : "") +
                                    (problem.Known is { } issue ? $" — known: {issue.Description} ({issue.Reference})" : ""));
                    text.AppendLine($"  - first seen {problem.Where}");
                    if (Reproduction?.Invoke(problem.Seed) is { } reproduction)
                        text.AppendLine($"  - reproduce: `{reproduction}`");
                    if (problem.Context is { } context)
                    {
                        text.AppendLine("  - what led there:");
                        text.AppendLine();
                        text.AppendLine("    ```");
                        foreach (var line in context.Split('\n'))
                            text.AppendLine($"    {line}");
                        text.AppendLine("    ```");
                    }
                }
            }

            return text.ToString();
        }
    }

    /// <summary>
    /// Every game in seed order with its result and the commands its bots got accepted (no durations): two runs of
    /// the same games played alike have the same list, so it can be compared after a change meant to keep them.
    /// </summary>
    public string GamesToMarkdown()
    {
        lock (_lock)
        {
            var text = new StringBuilder();
            text.AppendLine($"# {title}: games");
            text.AppendLine();
            text.AppendLine($"{content}.");
            text.AppendLine();
            text.AppendLine("| Seed | Group | Delivery | Turns | Result | Accepted commands |");
            text.AppendLine("|---|---|---|---|---|---|");
            foreach (var game in _games.OrderBy(game => game.Seed))
                text.AppendLine($"| {game.Seed} | {game.Group} | {game.Delivery} | {game.Turns} | {game.Result} | " +
                                $"{game.Accepted} |");
            return text.ToString();
        }
    }

    /// <summary>
    /// Writes the report (<c>report.md</c>), the list of games (<c>games.md</c>) and the added files to a new folder
    /// under the temp folder.
    /// </summary>
    /// <returns>The report's path.</returns>
    public string Write()
    {
        var folder = Path.Combine(Path.GetTempPath(), "lowage-bot", $"{DateTime.Now:yyyyMMdd-HHmmss-fff}");
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, "report.md");
        File.WriteAllText(path, ToMarkdown());
        File.WriteAllText(Path.Combine(folder, "games.md"), GamesToMarkdown());
        lock (_lock)
        {
            foreach (var (name, contents) in _files)
                File.WriteAllText(Path.Combine(folder, name), contents);
        }

        return path;
    }
}
