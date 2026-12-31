using System.Globalization;
using Newtonsoft.Json;

namespace LowAgeBalance;

/// <summary>
/// Reads a <see cref="Plan"/> out of a game somebody played: what they bought in which order, and when and how their
/// army went at the enemy. What they thought isn't in a game, so it is a start to work on, not a copy of the player.
/// </summary>
public static class PlanReader
{
    /// <summary>So many units in an attack, on average, are an army that marches as one.</summary>
    private const int Together = 3;

    /// <summary>An army nobody ever has, for whoever never attacked.</summary>
    private const int Never = 9999;

    public static Plan Of(GameRecord game, int side, string name, Data.Blueprint content)
    {
        var makers = content.Abilities.OfType<Data.Build>().Select(build => build.Id).ToHashSet();
        var workers = content.Entities.Units.Where(unit => unit.Abilities.Any(makers.Contains)).Select(unit => unit.Id.ToString()).ToHashSet();
        bool IsFighter(string id) => GameRecord.IsStructure(id) is false && workers.Contains(id) is false;

        var placed = game.Of(side, MetricsHappeningKind.Placed).ToList();
        var attacks = game.Fights.Where(fight => fight.Place is { Side: var owner } && owner != side).ToList();
        IReadOnlyList<string> Own(FightReport fight) => side == 0 ? fight.First : fight.Second;
        var first = attacks.FirstOrDefault();
        var (own, foe) = first is null ? (0, 0) : (game.At(side, first.From).ArmyScraps, game.At(1 - side, first.From).ArmyScraps);
        return new Plan
        {
            Name = name,
            Faction = game.About(side).FactionId,
            Steps = StepsOf(game.Of(side, MetricsHappeningKind.Placed, MetricsHappeningKind.Upgraded, MetricsHappeningKind.Researched), IsFighter),
            Army = placed.Where(each => each.Turn > 0 && IsFighter(each.Id)).GroupBy(each => each.Id).OrderByDescending(each => each.Count())
                .ThenBy(each => each.Min(one => one.Turn)).Select(each => each.Key).ToList(),
            // Nobody sells them, and they never went to the enemy: the ones to be careful with
            KeepsHome = placed.Where(each => each.Turn == 0 && each.Amount == 0 && IsFighter(each.Id)).Select(each => each.Id).Distinct()
                .Where(id => attacks.All(fight => Own(fight).Contains(id) is false)).ToList(),
            AttacksWith = first is null ? Never : own,
            AttacksWhenAhead = first is null || foe == 0 ? 1 : Math.Round((double)own / foe, 1),
            AttacksFrom = first?.From ?? int.MaxValue,
            Together = attacks.Count > 0 && attacks.Average(fight => Own(fight).Count(id => GameRecord.IsStructure(id) is false)) >= Together
        };
    }

    /// <summary>In the order it was bought: so many of a thing in all, the army by its price.</summary>
    private static IReadOnlyList<string> StepsOf(IEnumerable<MetricsHappening> bought, Func<string, bool> isFighter)
    {
        var (steps, counts, army) = (new List<string>(), new Dictionary<string, int>(), 0);
        foreach (var each in bought)
        {
            var (id, step) = (each.Id, each.Id);
            if (each.Kind is MetricsHappeningKind.Placed)
            {
                if (isFighter(id))
                    (id, step) = ("army", $"army {army += each.Amount}");
                else
                    step = $"{id} {counts[id] = counts.GetValueOrDefault(id) + 1}";
                if (each.Turn == 0)
                    continue;
            }

            // One after the other of the same is one step
            if (steps.Count > 0 && steps[^1].Split(' ') is [var last, _] && last == id)
                steps[^1] = step;
            else
                steps.Add(step);
        }

        return steps;
    }

    /// <summary>As a file in <c>plans</c>, its steps several to a line.</summary>
    public static string ToJson(Plan plan)
    {
        string Value(object value) => value is IEnumerable<string> list
            ? $"[{string.Join(", ", list.Select(each => $"\"{each}\""))}]"
            : JsonConvert.SerializeObject(value, new JsonSerializerSettings { Culture = CultureInfo.InvariantCulture });
        var steps = plan.Steps.Chunk(4).Select(chunk => "    " + string.Join(", ", chunk.Select(step => $"\"{step}\"")));
        var lines = new List<string>
        {
            $"  \"name\": {Value(plan.Name)}", $"  \"faction\": {Value(plan.Faction)}", $"  \"steps\": [\n{string.Join(",\n", steps)}\n  ]",
            $"  \"army\": {Value(plan.Army)}"
        };
        if (plan.KeepsHome.Count > 0)
            lines.Add($"  \"keepsHome\": {Value(plan.KeepsHome)}");
        lines.Add($"  \"attacksWith\": {Value(plan.AttacksWith)}");
        lines.Add($"  \"attacksWhenAhead\": {Value(plan.AttacksWhenAhead)}");
        if (plan.AttacksFrom < int.MaxValue)
            lines.Add($"  \"attacksFrom\": {Value(plan.AttacksFrom)}");
        lines.Add($"  \"together\": {Value(plan.Together)}");
        return $"{{\n{string.Join(",\n", lines)}\n}}\n";
    }
}
