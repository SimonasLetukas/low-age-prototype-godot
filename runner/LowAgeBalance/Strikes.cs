using System.Text;
using Newtonsoft.Json.Linq;

namespace LowAgeBalance;

/// <summary>
/// The counters the numbers alone make: how many strikes each unit needs to kill each one of the other faction, by the real
/// damage rules (armour, bonuses), with its better attack, both unhurt and alone. It knows no ability, range or speed; the
/// arena does.
/// </summary>
public static class Strikes
{
    /// <summary>For each pair: the strikes the first needs to kill the second / the other way around.</summary>
    /// <param name="experiment">For its changes to the content (what a unit without a base must do without).</param>
    public static IReadOnlyDictionary<(string First, string Second), string> Between(Experiment experiment, string dataJson,
        IReadOnlyList<string> first, IReadOnlyList<string> second)
    {
        var arena = new Arena(experiment, dataJson);
        return first.SelectMany(_ => second, (one, other) => (one, other)).AsParallel()
            .ToDictionary(pair => pair, pair => Duel(arena, pair.one, pair.other));
    }

    /// <summary>All of one faction against all of the other.</summary>
    public static string Table(Experiment experiment, string dataJson)
    {
        var units = JObject.Parse(dataJson)["entities"]!["units"]!.GroupBy(unit => (string)unit["originalFaction"]!,
            unit => ((string)unit["id"]!)["unit-".Length..]).ToList();
        var (first, second) = (units[0].ToList(), units[1].ToList());
        var duels = Between(experiment, dataJson, first, second);

        var text = new StringBuilder();
        text.AppendLine("Strikes the row's unit needs to kill the column's / the column's needs to kill the row's (–: it can't).").AppendLine();
        text.AppendLine($"| | {string.Join(" | ", second)} |").AppendLine($"|---|{string.Concat(second.Select(_ => "---|"))}");
        foreach (var one in first)
            text.AppendLine($"| **{one}** | {string.Join(" | ", second.Select(other => duels[(one, other)]))} |");
        return text.ToString();
    }

    private static string Duel(Arena arena, string one, string other)
    {
        var units = arena.Start(new Fight
        {
            First = arena.WithCompany(one, 1), Second = arena.WithCompany(other, 1)
        }, new Variant(), 1).Peers[^1].Game.Entities.All.OfType<Unit>().ToList();
        return units.FirstOrDefault(unit => IsA(unit, one)) is { } first && units.FirstOrDefault(unit => IsA(unit, other)) is { } second
            ? $"{ToKill(first, second)} / {ToKill(second, first)}"
            : "";
    }

    private static bool IsA(Unit unit, string name) => unit.Blueprint.Id.ToString() == $"unit-{name}";

    private static string ToKill(Unit attacker, Unit target)
    {
        var damage = Side.AttackTypes.Where(type => attacker.Stats.GetAttack(type) is not null)
            .Select(type => attacker.OverrideOf(type) is null
                ? target.Vitals.PreviewAttack(attacker, type).Where(hit => hit.Entity.Equals(target)).Sum(hit => hit.Damage)
                : Side.PlainDamage(attacker, target, type))
            .DefaultIfEmpty(0).Max();
        return damage <= 0 ? "–" : Math.Ceiling(Side.MostVitalsOf(target) / damage).ToString("0");
    }
}
