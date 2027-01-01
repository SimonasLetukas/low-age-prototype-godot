using System.Text.RegularExpressions;

namespace LowAgeBalance;

/// <summary>A unit of the target, with what its row says beside the counters.</summary>
public sealed record TargetUnit(string Name, string Faction, IReadOnlyList<string> Attributes, string AttackBonus, string Notes)
{
    /// <summary>There is only ever one of it (the notes say so), so nobody can count on it as an answer.</summary>
    public bool IsSingle => Regex.IsMatch(Notes, @"\bsingle\b", RegexOptions.IgnoreCase);
}

/// <summary>Who should win between two units.</summary>
/// <param name="Result">1 when the first counters the second, -1 the other way around, 0 for neither, null when the rows leave it
/// open (each says that it is countered by all).</param>
/// <param name="Condition">What it takes for that, as written (e.g. "alone"); empty when it always holds.</param>
public sealed record TargetPair(string First, string Second, int? Result, string Condition = "");

/// <summary>A row of the changes to decide on; rows with the same number belong together.</summary>
public sealed record TargetChange(string Number, string Why, IReadOnlyList<TargetPair> Pairs);

/// <summary>
/// Who should beat whom, read from the designer's table (docs/balance/counter-target.md) with the changes proposed under it.
/// It knows how the tables are written, but no unit and no faction.
/// </summary>
public sealed class CounterTarget
{
    private const string Counters = "Counters, ";
    private const string CounteredBy = "Countered by, ";
    private const string All = "all";

    private readonly Dictionary<string, TargetUnit> _units;
    private readonly Dictionary<string, List<(string Name, string Faction, Word Word)>> _said;

    /// <summary>In the table's order.</summary>
    public IReadOnlyList<TargetUnit> Units { get; }

    /// <summary>Every pair once, whoever has the upper row as its first.</summary>
    public IReadOnlyList<TargetPair> Pairs { get; }

    public IReadOnlyList<TargetChange> Changes { get; }

    /// <param name="factionOf">The faction of each unit there is, both by their names.</param>
    public CounterTarget(string markdown, IReadOnlyDictionary<string, string> factionOf)
    {
        var rows = TableWith(markdown, "Unit", "Attributes", "Attack bonus", "Notes");
        Units = rows.Select(row => new TargetUnit(row["Unit"],
            factionOf.GetValueOrDefault(row["Unit"]) ?? throw new InvalidOperationException($"No unit is called {row["Unit"]}."),
            NamesIn(row["Attributes"]).Select(each => each.Name).ToList(), row["Attack bonus"], row["Notes"])).ToList();
        _units = Units.ToDictionary(unit => unit.Name);
        if (rows.SelectMany(row => row.Keys).Where(head => head.StartsWith(Counters) || head.StartsWith(CounteredBy))
                .Select(head => head[(head.IndexOf(',') + 2)..]).FirstOrDefault(faction => factionOf.Values.Contains(faction) is false) is { } nobodys)
            throw new InvalidOperationException($"No faction is called {nobodys}.");
        _said = rows.ToDictionary(row => row["Unit"], row => row
            .SelectMany(cell => cell.Key.StartsWith(Counters) ? Said(cell.Value, cell.Key[Counters.Length..], 1)
                : cell.Key.StartsWith(CounteredBy) ? Said(cell.Value, cell.Key[CounteredBy.Length..], -1) : []).ToList());
        foreach (var (unit, other) in _said.SelectMany(row => row.Value.Where(each => each.Name != All).Select(each => (row.Key, each.Name))))
            _ = UnitNamed(other, $"{unit}'s row");

        Pairs = Units.SelectMany((first, index) => Units.Skip(index + 1).Select(second => PairOf(first.Name, second.Name))).ToList();
        Changes = TableWith(markdown, "#", "Unit", "Against", "Should be", "Why")
            .Select(row => new TargetChange(row["#"], row["Why"], PairsOf(row).ToList())).ToList();
    }

    /// <summary>What a unit's row says about another one, by its name or by "all" of its faction.</summary>
    private sealed record Word(int Result, string Condition, bool IsNamed);

    private static IEnumerable<(string Name, string Faction, Word Word)> Said(string cell, string faction, int result)
        => NamesIn(cell).Select(each => (each.Name, faction, new Word(result, each.Condition, each.Name != All)));

    private Word? WordOf(string unit, string other) => _said[unit].Where(each => each.Name == other)
        .Concat(_said[unit].Where(each => each.Name == All && each.Faction == _units[other].Faction)).Select(each => each.Word).FirstOrDefault();

    private TargetPair PairOf(string first, string second)
    {
        var (mine, theirs) = (WordOf(first, second), WordOf(second, first));
        var words = new[] { mine, theirs is null ? null : theirs with { Result = -theirs.Result } }.OfType<Word>().ToList();
        var results = words.Select(word => word.Result).Distinct().ToList();
        if (words.Any(word => word.IsNamed) && (words.Count == 1 || results.Count > 1))
            throw new InvalidOperationException($"{first}'s and {second}'s rows don't agree about the two.");

        return new TargetPair(first, second, results.Count == 0 ? 0 : results.Count == 1 ? results[0] : null,
            words.Select(word => word.Condition).FirstOrDefault(condition => condition != "") ?? "");
    }

    /// <summary>The pairs a row of the changes is about: a unit against some others, or against all of a faction.</summary>
    private IEnumerable<TargetPair> PairsOf(IReadOnlyDictionary<string, string> row)
    {
        var unit = UnitNamed(row["Unit"], $"Change {row["#"]}");
        var (should, condition) = NamesIn(row["Should be"]).Single();
        var result = should switch
        {
            "counters" => 1,
            "countered" => -1,
            "even" => 0,
            _ => throw new InvalidOperationException($"Change {row["#"]} should say counters, countered or even, not {should}.")
        };
        return NamesIn(row["Against"]).SelectMany(each => each.Name.StartsWith($"{All} ")
                ? Units.Where(other => other.Faction == each.Name[(All.Length + 1)..] && other != unit)
                : [UnitNamed(each.Name, $"Change {row["#"]}")])
            .Select(other => Units.First(each => each == unit || each == other) == unit
                ? new TargetPair(unit.Name, other.Name, result, condition)
                : new TargetPair(other.Name, unit.Name, -result, condition));
    }

    private TargetUnit UnitNamed(string name, string by)
        => _units.GetValueOrDefault(name) ?? throw new InvalidOperationException($"{by} names {name}, who has no row.");

    /// <summary>The names in a cell, separated by commas, each with what stands in brackets behind it.</summary>
    private static IEnumerable<(string Name, string Condition)> NamesIn(string cell)
        => Regex.Matches(cell.Replace("*", ""), @"([^,()]+)(?:\(([^()]*)\))?")
            .Select(match => (Name: match.Groups[1].Value.Trim(), Condition: match.Groups[2].Value.Trim())).Where(each => each.Name != "");

    /// <summary>The rows of the table with all of these columns, each cell by its column; none when there is no such table.</summary>
    private static IReadOnlyList<IReadOnlyDictionary<string, string>> TableWith(string markdown, params string[] columns)
    {
        var lines = markdown.ReplaceLineEndings("\n").Split('\n').Select(line => line.Trim()).ToList();
        var head = lines.FindIndex(line => line.StartsWith('|') && columns.All(CellsOf(line).Contains));
        return head < 0
            ? []
            : lines.Skip(head + 2).TakeWhile(line => line.StartsWith('|'))
                .Select(line => CellsOf(lines[head]).Zip(CellsOf(line)).ToDictionary(cell => cell.First, cell => cell.Second)).ToList();
    }

    private static List<string> CellsOf(string line) => line[1..^(line.EndsWith('|') ? 1 : 0)].Split('|').Select(cell => cell.Trim()).ToList();
}
