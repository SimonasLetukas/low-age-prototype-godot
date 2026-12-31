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
                return played.Count == 0 ? "" : $"{played.Count(game => game.Record.Winner == 0)}:{played.Count(game => game.Record.Winner == 1)} " +
                    $"({played.Count(game => game.Record.Winner is null)}), {Signed(played.Average(game => game.Record.LeadAt(game.Record.LastTurn)))}";
            })) + " |");

        text.AppendLine("\n## The lead\n");
        var decided = games.Where(game => game.Record.Winner is not null).ToList();
        text.AppendLine($"- Swings a game: {Number(games.Average(game => game.Record.Swings.Count))} (the target: 5 or more).");
        text.AppendLine($"- Last swing: {(games.Where(game => game.Record.Swings.Count > 0).ToList() is { Count: > 0 } swung
            ? $"{Number(swung.Average(game => (double)game.Record.Swings[^1] / game.Record.LastTurn) * 100)}% into the game" : "none")} (the target: the last third).");
        text.AppendLine($"- Decided: {decided.Count} of {games.Count}{(decided.Count > 0 ? $", on turn {Number(decided.Average(game => game.Record.LastTurn))} on average" : "")}.");

        text.AppendLine("\n## Growth\n\nWhat both have when a turn starts, in the games that got there: the army in Scraps, the Scraps gained a turn, and the lead.\n");
        text.AppendLine($"| Turn | {first}: army | {second}: army | {first}: Scraps a turn | {second}: Scraps a turn | Lead | Games |\n|---|---|---|---|---|---|---|");
        foreach (var turn in At)
        {
            var there = games.Where(game => game.Record.LastTurn >= turn).ToList();
            if (there.Count > 0)
            {
                string Army(int side) => Number(there.Average(game => (double)game.Record.At(side, turn).ArmyScraps));
                string Gain(int side) => Number(there.Average(game => (double)game.Record.GainedAt(side, turn).ResourcesScrapsGained));
                text.AppendLine($"| {turn} | {Army(0)} | {Army(1)} | " +
                    $"{Gain(0)} | {Gain(1)} | " +
                    $"{Signed(there.Average(game => game.Record.LeadAt(turn)))} | {there.Count} |");
            }
        }

        text.AppendLine("\n## Units\n\nHow many of each a side trained in a game, on average.\n");
        foreach (var (name, side) in new[] { (first, 0), (second, 1) })
            text.AppendLine($"- {name}: " + string.Join(", ", games.SelectMany(game => game.Record.Of(side, MetricsHappeningKind.Placed))
                .Where(each => each.Turn > 0 && GameRecord.IsStructure(each.Id) is false).GroupBy(each => each.Id).OrderByDescending(each => each.Count())
                .Select(each => $"{Number((double)each.Count() / games.Count)} {each.Key.Split('-', 2)[1]}")) + ".");
        return text.ToString();
    }

    /// <summary>The same games with each variant of the content, next to the first one's.</summary>
    /// <param name="variants">Each with its games, in the same order of seeds and plans.</param>
    public static string Compare(string question, IReadOnlyList<(string Name, IReadOnlyList<PlayedGame> Games)> variants, string how)
    {
        var text = new StringBuilder();
        var (first, second) = (FactionOf(variants[0].Games[0].First), FactionOf(variants[0].Games[0].Second));
        text.AppendLine($"# {question}\n\n{how}\n\nThe lead: +1 {first}, -1 {second}. The change is to the same games with the first variant; its " +
                        "range holds 95 times of 100.\n");
        text.AppendLine($"| | {string.Join(" | ", variants.Select(variant => variant.Name))} |\n|---|{string.Concat(variants.Select(_ => "---|"))}");
        void Row(string name, Func<IReadOnlyList<PlayedGame>, string> of)
            => text.AppendLine($"| {name} | {string.Join(" | ", variants.Select(variant => of(variant.Games)))} |");

        Row($"Won by {first} : by {second} (undecided)", games => $"{games.Count(game => game.Record.Winner == 0)}:{games.Count(game => game.Record.Winner == 1)} " +
                                                               $"({games.Count(game => game.Record.Winner is null)})");
        Row("Decided on turn", games => games.Where(game => game.Record.Winner is not null).ToList() is { Count: > 0 } decided
            ? Number(decided.Average(game => game.Record.LastTurn)) : "-");
        Row("Lead changes a game", games => Number(games.Average(game => game.Record.Swings.Count)));
        foreach (var turn in At.Where(turn => variants.All(variant => variant.Games.Count(game => game.Record.LastTurn >= turn) * 2 >= variant.Games.Count)))
        {
            IReadOnlyList<PlayedGame> There(IReadOnlyList<PlayedGame> games) => games.Where(game => game.Record.LastTurn >= turn).ToList();
            Row($"Turn {turn}: army {first} / {second}", games => $"{Number(There(games).Average(game => (double)game.Record.At(0, turn).ArmyScraps))} / " +
                $"{Number(There(games).Average(game => (double)game.Record.At(1, turn).ArmyScraps))}");
            Row($"Turn {turn}: lead", games =>
            {
                var changes = variants[0].Games.Zip(games).Where(pair => pair.First.Record.LastTurn >= turn && pair.Second.Record.LastTurn >= turn)
                    .Select(pair => pair.Second.Record.LeadAt(turn) - pair.First.Record.LeadAt(turn)).ToList();
                var lead = Signed(There(games).Average(game => game.Record.LeadAt(turn)));
                return ReferenceEquals(games, variants[0].Games) || changes.Count < 2 ? lead : $"{lead} ({Signed(changes.Average())} ±{Range(changes).ToString("0.00", CultureInfo.InvariantCulture)})";
            });
        }

        return text.ToString();
    }

    /// <summary>How far the mean may be off, 95 times of 100.</summary>
    private static double Range(IReadOnlyList<double> values)
    {
        var mean = values.Average();
        return 1.96 * Math.Sqrt(values.Sum(value => (value - mean) * (value - mean)) / (values.Count - 1) / values.Count);
    }

    private static string FactionOf(Plan plan) => plan.Faction.Split('-', 2)[1] is var name && name.Length <= 3
        ? name.ToUpperInvariant() : char.ToUpperInvariant(name[0]) + name[1..];

    private static string Number(double value) => value.ToString(Math.Abs(value) < 10 ? "0.0" : "0", CultureInfo.InvariantCulture);

    private static string Signed(double value) => value.ToString("+0.00;-0.00;0.00", CultureInfo.InvariantCulture);
}
