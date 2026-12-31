using System.Globalization;
using System.Text;

namespace LowAgeBalance;

/// <summary>What whole games between plans say, in Markdown.</summary>
public static class GamesReport
{
    /// <summary>The turns at which both sides are told side by side.</summary>
    private static readonly int[] At = [5, 10, 15, 20, 25, 30, 40, 50];

    /// <param name="games">All with the same faction's plans first.</param>
    public static string Of(IReadOnlyList<PlayedGame> games, string how)
    {
        var text = new StringBuilder();
        var firsts = games.Select(game => game.First.Name).Distinct().ToList();
        var seconds = games.Select(game => game.Second.Name).Distinct().ToList();
        var (first, second) = (FactionOf(games[0].First), FactionOf(games[0].Second));
        text.AppendLine($"# {first} against {second}, whole games\n\n{how}\n");

        text.AppendLine($"## Plan against plan\n\nGames won by {first} : by {second} (undecided), and the lead when they stopped: +1 {first}, -1 {second}.\n");
        text.AppendLine($"| {first} \\ {second} | {string.Join(" | ", seconds)} |\n|---|{string.Concat(seconds.Select(_ => "---|"))}");
        foreach (var row in firsts)
            text.AppendLine($"| **{row}** | " + string.Join(" | ", seconds.Select(column =>
            {
                var played = games.Where(game => game.First.Name == row && game.Second.Name == column).ToList();
                return played.Count == 0 ? "" : $"{played.Count(game => game.Winner == 0)}:{played.Count(game => game.Winner == 1)} " +
                    $"({played.Count(game => game.Winner is null)}), {Signed(played.Average(game => game.LeadAt(game.LastTurn)))}";
            })) + " |");

        text.AppendLine("\n## The lead\n");
        var decided = games.Where(game => game.Winner is not null).ToList();
        text.AppendLine($"- Swings a game: {Number(games.Average(game => game.Swings.Count))} (the target: 5 or more).");
        text.AppendLine($"- Last swing: {(games.Where(game => game.Swings.Count > 0).ToList() is { Count: > 0 } swung
            ? $"{Number(swung.Average(game => (double)game.Swings[^1] / game.LastTurn) * 100)}% into the game" : "none")} (the target: the last third).");
        text.AppendLine($"- Decided: {decided.Count} of {games.Count}{(decided.Count > 0 ? $", on turn {Number(decided.Average(game => game.LastTurn))} on average" : "")}.");

        text.AppendLine("\n## Growth\n\nWhat both have when a turn starts, in the games that got there: the army in Scraps, the Scraps gained a turn, and the lead.\n");
        text.AppendLine($"| Turn | {first}: army | {second}: army | {first}: Scraps a turn | {second}: Scraps a turn | Lead | Games |\n|---|---|---|---|---|---|---|");
        foreach (var turn in At)
        {
            var there = games.Where(game => game.Turns.Count >= turn).ToList();
            if (there.Count > 0)
            {
                string Mean(Func<(Standings First, Standings Second), double> of) => Number(there.Average(game => of(game.Turns[turn - 1])));
                text.AppendLine($"| {turn} | {Mean(each => each.First.Army)} | {Mean(each => each.Second.Army)} | " +
                    $"{Mean(each => each.First.Income.GetValueOrDefault("scraps"))} | {Mean(each => each.Second.Income.GetValueOrDefault("scraps"))} | " +
                    $"{Signed(there.Average(game => game.LeadAt(turn)))} | {there.Count} |");
            }
        }

        text.AppendLine("\n## Units\n\nHow many of each a side had at most at a time, on average.\n");
        foreach (var (name, side) in new (string, Func<(Standings First, Standings Second), Standings>)[] { (first, each => each.First), (second, each => each.Second) })
            text.AppendLine($"- {name}: " + string.Join(", ", games.SelectMany(game => game.Turns.SelectMany(turn => side(turn).Units.Keys)).Distinct()
                .Select(unit => (unit, Most: games.Average(game => game.Turns.Max(turn => side(turn).Units.GetValueOrDefault(unit)))))
                .OrderByDescending(each => each.Most).Select(each => $"{Number(each.Most)} {each.unit}")) + ".");
        return text.ToString();
    }

    private static string FactionOf(Plan plan) => plan.Faction.Split('-', 2)[1] is var name && name.Length <= 3
        ? name.ToUpperInvariant() : char.ToUpperInvariant(name[0]) + name[1..];

    private static string Number(double value) => value.ToString(Math.Abs(value) < 10 ? "0.0" : "0", CultureInfo.InvariantCulture);

    private static string Signed(double value) => value.ToString("+0.00;-0.00;0.00", CultureInfo.InvariantCulture);
}
