using System.Text;

namespace LowAgeRunner;

/// <summary>
/// Collects what bot games found (thread-safe, so games can run in parallel) and writes it as one markdown report:
/// a summary, the games and the problems grouped by kind, each with its first occurrence in detail. A problem repeated
/// on the same subject in a game is counted, not listed again. See docs/claude/bot-verification-plan.md.
/// </summary>
public sealed class BotReport(string title, string content)
{
    private readonly object _lock = new();
    private readonly List<GameRow> _games = [];
    private readonly Dictionary<(int Seed, string Kind, string SubjectId), Problem> _problems = [];

    /// <summary>One problem, where it first appeared and how often.</summary>
    public sealed record Problem(int Seed, string Kind, string Subject, string Detail, string Where)
    {
        public int Count { get; set; } = 1;
    }

    public sealed record GameRow(int Seed, string Delivery, string Weights, int Turns, string Result, TimeSpan Duration,
        string Accepted);

    public IReadOnlyList<Problem> Problems
    {
        get
        {
            lock (_lock)
                return _problems.Values.ToList();
        }
    }

    public void Add(int seed, string kind, string subject, string subjectId, string detail, string where)
    {
        lock (_lock)
        {
            if (_problems.TryGetValue((seed, kind, subjectId), out var existing))
                existing.Count++;
            else
                _problems[(seed, kind, subjectId)] = new Problem(seed, kind, subject, detail, where);
        }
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
            var kinds = problems.GroupBy(problem => problem.Kind).ToList();
            var text = new StringBuilder();
            text.AppendLine($"# {title}");
            text.AppendLine();
            text.AppendLine($"{DateTime.Now:yyyy-MM-dd HH:mm}, {content}, {_games.Count} games.");
            text.AppendLine();
            text.AppendLine("## Summary");
            text.AppendLine();
            text.AppendLine(problems.Count == 0
                ? "No problems found."
                : $"{problems.Count} problems of {kinds.Count} kinds in " +
                  $"{problems.Select(problem => problem.Seed).Distinct().Count()} of {_games.Count} games:");
            foreach (var kind in kinds)
                text.AppendLine($"- **{kind.Key}**: {kind.Count()} (games {string.Join(", ", kind.Select(p => p.Seed).Distinct())}), " +
                                $"{kind.Sum(problem => problem.Count)} occurrences");
            text.AppendLine();

            text.AppendLine("## Games");
            text.AppendLine();
            text.AppendLine("| Seed | Delivery | Weights | Turns | Result | Problems | Time | Accepted commands |");
            text.AppendLine("|---|---|---|---|---|---|---|---|");
            foreach (var game in _games.OrderBy(game => game.Seed))
                text.AppendLine($"| {game.Seed} | {game.Delivery} | {game.Weights} | {game.Turns} | {game.Result} | " +
                                $"{problems.Count(problem => problem.Seed == game.Seed)} | " +
                                $"{game.Duration.TotalSeconds:0.0} s | {game.Accepted} |");
            text.AppendLine();

            if (problems.Count == 0)
                return text.ToString();

            text.AppendLine("## Problems");
            foreach (var kind in kinds)
            {
                text.AppendLine();
                text.AppendLine($"### {kind.Key}");
                foreach (var problem in kind)
                {
                    text.AppendLine();
                    text.AppendLine($"- **Game {problem.Seed}**: {problem.Subject}: {problem.Detail}" +
                                    (problem.Count > 1 ? $" (seen {problem.Count} times)" : ""));
                    text.AppendLine($"  - first seen {problem.Where}");
                }
            }

            return text.ToString();
        }
    }

    /// <summary>Writes the report to a new folder under the temp folder.</summary>
    /// <returns>The report's path.</returns>
    public string Write()
    {
        var folder = Path.Combine(Path.GetTempPath(), "lowage-bot", $"{DateTime.Now:yyyyMMdd-HHmmss-fff}");
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, "report.md");
        File.WriteAllText(path, ToMarkdown());
        return path;
    }
}
