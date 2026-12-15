using System.Text.RegularExpressions;

namespace LowAgeRunner;

/// <summary>
/// <para>
/// Shrinks a bot game with a problem down to the fewest commands that still show it. The game is event-sourced: its
/// events follow from its seed, its delivery and the commands its players gave, so the shrinker leaves out commands
/// (never events) and replays the whole game from the start each time, with the same seed and the remaining commands
/// given at the same moments (<see cref="ScriptedBot"/>), checked like a bot game. A cut is kept when the problem still
/// shows; it ends when no single command can be left out (delta debugging, with the cuts of one round tried in
/// parallel). Replays stop at the turn after the problem first showed, which moves earlier as commands go.
/// </para>
/// <para>
/// The result reproduces the problem; it doesn't explain it (leaving out a command also changes what the game's
/// random rolls decide later). Turned into a handwritten scenario on the gameplay test blueprint once understood.
/// </para>
/// See docs/claude/bot-verification-plan.md.
/// </summary>
/// <param name="start">A new session of the game (same content, players, map, seed and delivery).</param>
/// <param name="isTheProblem">Whether a problem of a replay's report is the one shrunk for.</param>
/// <param name="extraChecks">Checks to add to each replay besides the bot games' (e.g. in tests).</param>
public sealed class Shrinker(Func<Session> start, int seed, Data.Blueprint content,
    Func<BotReport.Problem, bool> isTheProblem, IReadOnlyList<BotReport.KnownIssue>? knownIssues = null,
    Action<BotGame, BotReport>? extraChecks = null)
{
    /// <summary>
    /// What a shrink found: the commands left, how many turns the replay needs, how many replays it took.
    /// </summary>
    public sealed record Result(CommandScript Minimal, int Turns, int Replays, bool Reproduced);

    /// <summary>What happened in a replay: whether it showed the problem, and in which turn it first did.</summary>
    public sealed record Replay(bool ShowsProblem, int FirstTurn, BotReport Report, BotGame Game)
    {
        /// <summary>
        /// The script's commands with what became of each in this replay (accepted, refused, skipped).
        /// </summary>
        public string Describe(CommandScript script)
        {
            var outcomes = Game.Controllers.Select(controller => controller.Bot).OfType<ScriptedBot>()
                .SelectMany(bot => bot.Outcomes).ToDictionary(pair => pair.Key, pair => pair.Value);
            return string.Join("\n", script.Commands.Select(command =>
                $"{command} ({outcomes.GetValueOrDefault(command.Index, "not given: its moment didn't come")})"));
        }
    }

    private int _replays;

    /// <summary>Plays the game with the script's commands (for at most the turns) and checks it.</summary>
    public Replay Play(CommandScript script, int turns, bool keepSave = false)
    {
        Interlocked.Increment(ref _replays);
        var game = new BotGame(start(), seed, peer => new ScriptedBot(peer.Game, script.Commands
            .Where(command => command.Player == peer.Player.StableId).ToList()));
        var report = new BotReport("shrinking", "", knownIssues);
        extraChecks?.Invoke(game, report);
        game.PlayAndCheck(turns, content, report, "replay", "", "", saveAlways: keepSave);
        var matching = report.Problems.Where(isTheProblem).ToList();
        var first = matching.Select(problem => TurnOf(problem.Where)).DefaultIfEmpty(turns).Min();
        return new Replay(matching.Count > 0, Math.Min(first, turns), report, game);
    }

    /// <summary>Leaves out every command it can while the problem still shows.</summary>
    /// <param name="log">Where to tell how it goes (e.g. the console).</param>
    public Result Shrink(CommandScript script, int turns, Action<string>? log = null)
    {
        var first = Play(script, turns);
        if (first.ShowsProblem is false)
        {
            log?.Invoke("the replay of every recorded command doesn't show the problem: nothing to shrink");
            return new Result(script, turns, _replays, false);
        }

        turns = Math.Min(turns, first.FirstTurn + 1);
        var current = script.Commands.Where(command => command.Turn <= turns).ToList();
        log?.Invoke($"{script.Commands.Count} commands; the problem shows in turn {first.FirstTurn}, " +
                    $"{current.Count} commands up to then");

        var granularity = 2;
        while (current.Count > 0)
        {
            granularity = Math.Min(granularity, current.Count);
            var chunks = Split(current, granularity);
            var candidates = chunks.Select(chunk => current.Except(chunk).ToList()).ToList();
            var results = new Replay?[candidates.Count];
            var playTurns = turns;
            Parallel.For(0, candidates.Count, i => results[i] = Play(script.With(candidates[i]), playTurns));

            var kept = Array.FindIndex(results, result => result!.ShowsProblem);
            if (kept >= 0)
            {
                current = candidates[kept];
                turns = Math.Min(turns, results[kept]!.FirstTurn + 1);
                current = current.Where(command => command.Turn <= turns).ToList();
                granularity = Math.Max(granularity - 1, 2);
                log?.Invoke($"{current.Count} commands left (turn {turns}, {_replays} replays)");
                continue;
            }

            if (granularity >= current.Count)
                break;
            granularity = Math.Min(granularity * 2, current.Count);
        }

        log?.Invoke($"done: {current.Count} commands, {turns} turns, {_replays} replays");
        return new Result(script.With(current), turns, _replays, true);
    }

    /// <summary>The turn in a problem's "where" ("turn 12 (action phase), …").</summary>
    private static int TurnOf(string where) => TurnPattern.Match(where) is { Success: true } match
        ? int.Parse(match.Groups[1].Value)
        : int.MaxValue;

    private static readonly Regex TurnPattern = new(@"^turn (\d+)");

    private static List<List<T>> Split<T>(IReadOnlyList<T> items, int parts)
    {
        var chunks = new List<List<T>>();
        var start = 0;
        for (var part = 0; part < parts; part++)
        {
            var size = (items.Count - start) / (parts - part);
            chunks.Add(items.Skip(start).Take(size).ToList());
            start += size;
        }

        return chunks.Where(chunk => chunk.Count > 0).ToList();
    }
}
