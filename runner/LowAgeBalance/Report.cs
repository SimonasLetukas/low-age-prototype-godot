using System.Text;

namespace LowAgeBalance;

/// <summary>What an experiment's fights showed, for reading (Markdown).</summary>
public static class Report
{
    public static string Of(Experiment experiment, string title, IReadOnlyList<Outcome> outcomes, string about)
    {
        var text = new StringBuilder();
        text.AppendLine($"# {title}").AppendLine();
        if (experiment.Question.Length > 0)
            text.AppendLine($"**{experiment.Question}**").AppendLine();
        text.AppendLine(about).AppendLine();
        text.AppendLine("A value is what is left of the first army minus what is left of the second, each as a share of its " +
                        "vitals: +1 is the first winning unhurt. The range after ± holds 95 times of 100. Lost: Scraps, first " +
                        "and second army.").AppendLine();

        Fights(text, experiment, outcomes);
        if (experiment.Matchups is { } matchups)
            foreach (var variant in experiment.Variants)
                Table(text, matchups, variant, outcomes.Where(outcome => outcome.Variant == variant && outcome.Fight.Scale == 1).ToList());
        Abilities(text, experiment, outcomes);
        if (experiment.Worth)
            foreach (var variant in experiment.Variants)
                Worths(text, variant, outcomes.Where(outcome => outcome.Variant == variant).ToList());
        Health(text, outcomes);
        return text.ToString();
    }

    private static void Fights(StringBuilder text, Experiment experiment, IReadOnlyList<Outcome> outcomes)
    {
        text.AppendLine("## Fights").AppendLine();
        text.Append("| First against second | ");
        foreach (var variant in experiment.Variants)
            text.Append($"{variant.Name} | Lost | ").Append(variant == experiment.Variants[0] ? "" : "Change | ");
        text.AppendLine();
        text.Append("|---|");
        foreach (var variant in experiment.Variants)
            text.Append("---|---|").Append(variant == experiment.Variants[0] ? "" : "---|");
        text.AppendLine();

        foreach (var fight in outcomes.GroupBy(outcome => outcome.Fight))
        {
            text.Append($"| {fight.Key.Title} | ");
            var before = fight.Where(outcome => outcome.Variant == experiment.Variants[0]).ToList();
            foreach (var variant in experiment.Variants)
            {
                var all = fight.Where(outcome => outcome.Variant == variant).ToList();
                text.Append(all.Count == 0
                    ? "– | – | "
                    : $"{MeanOf(all.Select(each => each.Value))}{UndecidedOf(all)} | {all.Average(each => each.Lost.First):0} / " +
                      $"{all.Average(each => each.Lost.Second):0} | ");
                if (variant != experiment.Variants[0])
                    text.Append($"{MeanOf(Changes(before, all))} | ");
            }

            text.AppendLine();
        }

        text.AppendLine();
        var today = outcomes.Where(outcome => outcome.Variant == experiment.Variants[0]).ToList();
        foreach (var variant in experiment.Variants.Skip(1))
            text.AppendLine($"All fights, {variant.Name}: a change of " +
                            $"{MeanOf(Changes(today, outcomes.Where(outcome => outcome.Variant == variant)))}.").AppendLine();
    }

    /// <summary>The differences the variant made, fight by fight with the same seed.</summary>
    private static IEnumerable<double> Changes(IEnumerable<Outcome> before, IEnumerable<Outcome> after)
        => from now in after
            join earlier in before on (now.Fight, now.Seed) equals (earlier.Fight, earlier.Seed)
            select now.Value - earlier.Value;

    /// <summary>
    /// The matchups as a table: the value for the row's unit, in bold where it is clearly better or worse than even, with
    /// how many of each fought.
    /// </summary>
    private static void Table(StringBuilder text, Matchups matchups, Variant variant, IReadOnlyList<Outcome> outcomes)
    {
        text.AppendLine($"## Counters ({variant.Name})").AppendLine();
        text.AppendLine("Above 0 the row's unit wins, for about the same Scraps; in brackets how many of each. Bold: clearly not " +
                        "even.").AppendLine();
        text.AppendLine($"| | {string.Join(" | ", matchups.Second)} |");
        text.AppendLine($"|---|{string.Concat(matchups.Second.Select(_ => "---|"))}");
        foreach (var first in matchups.First)
        {
            text.Append($"| **{first}** |");
            foreach (var second in matchups.Second)
            {
                var all = outcomes.Where(each => each.Fight.First.ContainsKey(first) && each.Fight.Second.ContainsKey(second)).ToList();
                if (all.Count == 0)
                {
                    text.Append(" – |");
                    continue;
                }

                var (mean, off) = Mean(all.Select(each => each.Value).ToList());
                var value = IsClear((mean, off)) ? $"**{Signed(mean)}**" : Signed(mean);
                text.Append($" {value} ({all[0].Fight.First[first]}:{all[0].Fight.Second[second]}) |");
            }

            text.AppendLine();
        }

        text.AppendLine();
    }

    private static void Abilities(StringBuilder text, Experiment experiment, IReadOnlyList<Outcome> outcomes)
    {
        var uses = outcomes.SelectMany(outcome => outcome.Choices.Select(choice => (outcome, choice)))
            .Where(each => each.choice.Order.Ability is not null).ToList();
        if (uses.Count == 0)
            return;

        text.AppendLine("## Abilities").AppendLine();
        text.AppendLine("Used when it was the best thing to do; its gain is how much better that ended than the best order without " +
                        "it (1: as much as a side has left on average).").AppendLine();
        text.AppendLine("| Unit: ability | Variant | Uses in a fight it is in | Gain |").AppendLine("|---|---|---|---|");
        foreach (var ability in uses.GroupBy(use => (Unit: use.choice.Actor.Blueprint.Id.ToString()["unit-".Length..],
                     Ability: use.choice.Order.Ability!.ToString(), Variant: use.outcome.Variant))
                     .OrderBy(each => each.Key.Unit).ThenBy(each => each.Key.Ability))
        {
            var fights = outcomes.Count(outcome => outcome.Variant == ability.Key.Variant
                                                   && (outcome.Fight.First.ContainsKey(ability.Key.Unit)
                                                       || outcome.Fight.Second.ContainsKey(ability.Key.Unit)
                                                       // or came into it later, as what others create
                                                       || outcome.Choices.Any(choice => choice.Actor.Blueprint.Id.ToString() == $"unit-{ability.Key.Unit}")));
            text.AppendLine($"| {ability.Key.Unit}: {ability.Key.Ability["ability-".Length..]} | {ability.Key.Variant.Name} | " +
                            $"{(double)ability.Count() / Math.Max(1, fights):0.0} | {Signed(ability.Average(use => use.choice.Gain))} |");
        }

        text.AppendLine();
    }

    private static void Worths(StringBuilder text, Variant variant, IReadOnlyList<Outcome> outcomes)
    {
        var results = outcomes.GroupBy(outcome => outcome.Fight)
            .Select(fight => (fight.Key, Value: fight.Average(outcome => outcome.Value))).ToList();
        if (results.Count < 8)
            return;

        var worth = Worth.Fit(results);
        // Ranges from fits to as many fights drawn at random, some of them twice
        var random = new Random(1);
        var others = Enumerable.Range(0, 24).AsParallel().Select(seed => new Random(seed)).Select(dice => Worth.Fit(
            Enumerable.Range(0, results.Count).Select(_ => results[dice.Next(results.Count)]).ToList())).ToList();
        // How well it says who wins fights it hasn't seen: four fits, each without a quarter of them
        var shuffled = results.OrderBy(_ => random.Next()).ToList();
        var unseen = Enumerable.Range(0, 4).AsParallel().SelectMany(part =>
        {
            var fit = Worth.Fit(shuffled.Where((_, i) => i % 4 != part).ToList());
            return shuffled.Where((result, i) => i % 4 == part && result.Key.First.Keys.Concat(result.Key.Second.Keys).All(fit.Units.Contains))
                .Select(result => (result.Value, Expected: fit.Expected(result.Key))).ToList();
        }).Where(each => Math.Abs(each.Value) > 0.1).ToList();

        text.AppendLine($"## Worth in fights ({variant.Name})").AppendLine();
        text.AppendLine($"Whatever it costs; the average unit is 1. On fights it hadn't seen it named the winner of " +
                        $"{unseen.Count(each => each.Value * each.Expected > 0)} of {unseen.Count}.").AppendLine();
        text.AppendLine("| Unit | Worth | Range |").AppendLine("|---|---|---|");
        foreach (var unit in worth.Units.OrderByDescending(worth.Of))
        {
            var range = others.Where(other => other.Units.Contains(unit)).Select(other => other.Of(unit)).Order().ToList();
            text.AppendLine($"| {unit} | {worth.Of(unit):0.00} | {range[range.Count / 20]:0.00} to {range[^(1 + range.Count / 20)]:0.00} |");
        }

        text.AppendLine().AppendLine("**Counters:** the fights that ended most differently from what the worths say.").AppendLine();
        text.AppendLine("| First against second | Value | Expected | Better for the first by |").AppendLine("|---|---|---|---|");
        foreach (var (fight, value) in results.OrderByDescending(result => Math.Abs(result.Value - worth.Expected(result.Key))).Take(14))
            text.AppendLine($"| {fight.Title} | {Signed(value)} | {Signed(worth.Expected(fight))} | {Signed(value - worth.Expected(fight))} |");
        text.AppendLine();
    }

    private static void Health(StringBuilder text, IReadOnlyList<Outcome> outcomes)
    {
        text.AppendLine("## Can it be believed?").AppendLine();
        text.AppendLine($"- {outcomes.Count} fights, {outcomes.Count(outcome => outcome.IsDecided is false)} undecided, " +
                        $"{outcomes.Average(outcome => outcome.Turns):0.0} turns on average.");
        var places = (from one in outcomes.Where(outcome => outcome.Seed % 2 == 1)
            join other in outcomes.Where(outcome => outcome.Seed % 2 == 0)
                on (one.Fight, one.Variant, one.Seed + 1) equals (other.Fight, other.Variant, other.Seed)
            select one.Value - other.Value).ToList();
        if (places.Count > 1)
            text.AppendLine($"- Swapping the armies' places changes the value by {MeanOf(places)} (near 0 is right).");
        var mirrors = outcomes.Where(outcome => outcome.Fight.First.OrderBy(unit => unit.Key)
            .SequenceEqual(outcome.Fight.Second.OrderBy(unit => unit.Key))).ToList();
        if (mirrors.Count > 0)
            text.AppendLine($"- The same army on both sides: {MeanOf(mirrors.Select(outcome => outcome.Value))} (near 0 is right).");
    }

    private static string UndecidedOf(IReadOnlyList<Outcome> outcomes)
        => outcomes.Count(outcome => outcome.IsDecided is false) is var undecided and > 0
            ? $" ({undecided} of {outcomes.Count} undecided)"
            : "";

    /// <summary>The mean with how far off it can be (95 of 100 times).</summary>
    private static string MeanOf(IEnumerable<double> values)
    {
        var all = values.ToList();
        if (all.Count == 0)
            return "–";

        var (mean, off) = Mean(all);
        return $"{Signed(mean)} ±{off:0.00}";
    }

    /// <summary>Whether it is neither even nor within what chance does.</summary>
    public static bool IsClear((double Mean, double Off) value) => Math.Abs(value.Mean) > Math.Max(value.Off, 0.15);

    /// <summary>The mean, and how far off it can be 95 of 100 times.</summary>
    public static (double Mean, double Off) Mean(IReadOnlyList<double> all)
    {
        var mean = all.Average();
        var spread = all.Count < 2 ? 1 : Math.Sqrt(all.Sum(value => (value - mean) * (value - mean)) / (all.Count - 1));
        return (mean, 2 * spread / Math.Sqrt(all.Count));
    }

    private static string Signed(double value) => value.ToString("+0.00;−0.00;0.00");
}
