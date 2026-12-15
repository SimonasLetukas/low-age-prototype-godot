using System.Text;

namespace LowAgeRunner;

/// <summary>
/// Collects what bot games found (thread-safe, so games can run in parallel) and writes it as one markdown report:
/// a summary, the groups of games, the games with problems and the problems grouped by kind, each with its first
/// occurrence in detail. A problem repeated on the same subject in a game is counted, not listed again. Problems that
/// match a <see cref="KnownIssue"/> are listed apart and don't count as new. See docs/claude/bot-verification-plan.md.
/// </summary>
public sealed class BotReport(string title, string content, IReadOnlyList<BotReport.KnownIssue>? knownIssues = null)
{
    private readonly object _lock = new();
    private readonly List<GameRow> _games = [];
    private readonly Dictionary<(int Seed, string Kind, string SubjectId), Problem> _problems = [];
    private readonly Dictionary<string, int> _checks = [];
    private readonly List<(int Seed, Liveness.TurnMeasure Turn)> _turns = [];

    /// <summary>
    /// A problem already recorded (e.g. a bug to fix later): problems it matches are reported as known, not as new.
    /// </summary>
    /// <param name="Reference">Where it is recorded, e.g. "bot-verification-plan.md, Found so far".</param>
    public sealed record KnownIssue(string Description, string Reference, Func<Problem, bool> Matches);

    /// <summary>One problem, where it first appeared and how often.</summary>
    public sealed record Problem(int Seed, string Kind, string Subject, string Detail, string Where)
    {
        public int Count { get; set; } = 1;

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

    public void Add(int seed, string kind, string subject, string subjectId, string detail, string where)
    {
        lock (_lock)
        {
            if (_problems.TryGetValue((seed, kind, subjectId), out var existing))
            {
                existing.Count++;
                return;
            }

            var problem = new Problem(seed, kind, subject, detail, where);
            problem.Known = knownIssues?.FirstOrDefault(issue => issue.Matches(problem));
            _problems[(seed, kind, subjectId)] = problem;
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

            text.AppendLine("## Summary");
            text.AppendLine();
            text.AppendLine(fresh.Count == 0
                ? "No new problems found."
                : $"{fresh.Count} new problems of {fresh.Select(p => p.Kind).Distinct().Count()} kinds in " +
                  $"{fresh.Select(p => p.Seed).Distinct().Count()} of {_games.Count} games:");
            foreach (var kind in fresh.GroupBy(problem => problem.Kind))
                text.AppendLine($"- **{kind.Key}**: {kind.Count()} (games " +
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

            if (_checks.Count > 0)
            {
                text.AppendLine("## Checks run");
                text.AppendLine();
                text.AppendLine("How often each command contract was checked, over all games (a check that never runs " +
                                "checks nothing):");
                text.AppendLine();
                foreach (var (check, count) in _checks.OrderBy(pair => pair.Key))
                    text.AppendLine($"- {check}: {count}");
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
                text.AppendLine("| Seed | Group | Delivery | Turns | Result | Problems | Accepted commands |");
                text.AppendLine("|---|---|---|---|---|---|---|");
                foreach (var game in troubled)
                    text.AppendLine($"| {game.Seed} | {game.Group} | {game.Delivery} | {game.Turns} | {game.Result} | " +
                                    $"{problems.Count(problem => problem.Seed == game.Seed)} | {game.Accepted} |");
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
    /// Writes the report (<c>report.md</c>) and the list of games (<c>games.md</c>) to a new folder under the temp
    /// folder.
    /// </summary>
    /// <returns>The report's path.</returns>
    public string Write()
    {
        var folder = Path.Combine(Path.GetTempPath(), "lowage-bot", $"{DateTime.Now:yyyyMMdd-HHmmss-fff}");
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, "report.md");
        File.WriteAllText(path, ToMarkdown());
        File.WriteAllText(Path.Combine(folder, "games.md"), GamesToMarkdown());
        return path;
    }
}
