using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace LowAgeBalance;

/// <summary>
/// What to measure, read from a file (fights/): which fights, with which changes of the content, how thoroughly. A new
/// question is a new file, not new code. See docs/claude/balance.md, "The arena".
/// </summary>
public sealed record Experiment
{
    /// <summary>What it asks, for the report.</summary>
    public string Question { get; init; } = "";

    /// <summary>Another file of the folder whose settings hold unless this one has its own; both change the content.</summary>
    public string? Extends { get; init; }

    /// <summary>Changes to the content for every fight (e.g. abilities that need a base, taken off).</summary>
    public IReadOnlyList<ContentChange> Content { get; init; } = [];

    /// <summary>Whether everybody has all research; otherwise nobody has any.</summary>
    public bool Researched { get; init; }

    /// <summary>The same fights are fought with each variant's changes; the first is what the others are compared with.
    /// </summary>
    public IReadOnlyList<Variant> Variants { get; init; } = [new Variant { Name = "today" }];

    public IReadOnlyList<Fight> Fights { get; init; } = [];

    /// <summary>Every army of the first list against every one of the second, besides the <see cref="Fights"/>.</summary>
    public Pairs? Pairs { get; init; }

    /// <summary>Every kind of unit of one list against every one of the other, for about the same Scraps, besides those.
    /// </summary>
    public Matchups? Matchups { get; init; }

    /// <summary>How often each fight is fought with each variant, every other time from swapped places.</summary>
    public int Times { get; init; } = 8;

    /// <summary>A fight ends undecided after this many turns.</summary>
    public int Turns { get; init; } = 20;

    public Thoroughness Thoroughness { get; init; } = new();

    /// <summary>Whether to fit what each kind of unit is worth to the results (<see cref="Worth"/>).</summary>
    public bool Worth { get; init; }

    public static Experiment Read(string path)
    {
        var json = JObject.Parse(File.ReadAllText(path));
        while (json["extends"]?.Value<string>() is { } other)
        {
            json.Remove("extends");
            var from = JObject.Parse(File.ReadAllText(Path.Combine(Path.GetDirectoryName(path)!, other)));
            // Its own changes to the content come after those it extends; everything else replaces theirs
            if (from["content"] is JArray before && json["content"] is JArray own)
                json["content"] = new JArray(before.Concat(own));
            from.Merge(json, new JsonMergeSettings { MergeArrayHandling = MergeArrayHandling.Replace, MergeNullValueHandling = MergeNullValueHandling.Merge });
            json = from;
        }

        return json.ToObject<Experiment>(JsonSerializer.Create(new JsonSerializerSettings
        {
            MissingMemberHandling = MissingMemberHandling.Error,
            ObjectCreationHandling = ObjectCreationHandling.Replace // else a default list may stay as it is
        })) ?? throw new InvalidOperationException($"{path} is empty.");
    }
}

public sealed record Variant
{
    public string Name { get; init; } = "";
    public IReadOnlyList<ContentChange> Content { get; init; } = [];
}

/// <summary>A change of the content (data.json) where the path leads, to every place it matches.</summary>
public sealed record ContentChange
{
    /// <summary>A JSON path, e.g. <c>$.entities.units[?(@.id=='unit-hawk')].statistics[0].maxAmount</c>.</summary>
    public string Path { get; init; } = "";

    /// <summary>The value it gets.</summary>
    public JToken? Set { get; init; }

    /// <summary>What is added to the number there.</summary>
    public double? Add { get; init; }

    /// <summary>Items taken out of the list there.</summary>
    public IReadOnlyList<string> Without { get; init; } = [];
}

/// <summary>Armies fighting each other: how many of each unit, by its id without "unit-".</summary>
public sealed record Fight
{
    public string? Name { get; init; }
    public IReadOnlyDictionary<string, int> First { get; init; } = new Dictionary<string, int>();
    public IReadOnlyDictionary<string, int> Second { get; init; } = new Dictionary<string, int>();

    /// <summary>"together" (in one group), or "apart" (in three, from three sides).</summary>
    public string FirstStarts { get; init; } = "together";

    public string SecondStarts { get; init; } = "together";

    /// <summary>The steps between the two armies' middles at the start.</summary>
    public int Distance { get; init; } = 12;

    /// <summary>
    /// Whether the army is played by a charging or a careful simple fighter ("charging", "careful",
    /// "evasive"), whoever plays
    /// otherwise.
    /// </summary>
    public string? FirstPlays { get; init; }

    /// <inheritdoc cref="FirstPlays"/>
    public string? SecondPlays { get; init; }

    /// <summary>
    /// What the second army holds, besides <see cref="Second"/>: structures and units exactly where they stand, by their
    /// whole ids, e.g. a gate, a tower beside it and a machine on that.
    /// </summary>
    public IReadOnlyList<Placed> SecondFort { get; init; } = [];

    /// <summary>
    /// The side (0 or 1) that has to come at the other: when it stayed away, the fight is fought again with that side
    /// charging.
    /// </summary>
    public int? StormedBy { get; init; }

    /// <summary>How many times dearer the loser's army was made, to see how much dearer it may be (1: about the same).</summary>
    public double Scale { get; init; } = 1;

    /// <summary>The puzzle it is, if any: what the army that isn't played by a simple fighter has to find.</summary>
    public Solution? Solved { get; init; }

    public string Title => Name ?? $"{TitleOf(First)} against {TitleOf(Second)}";

    public static string TitleOf(IReadOnlyDictionary<string, int> army)
        => string.Join(", ", army.Select(unit => unit.Value == 1 ? unit.Key : $"{unit.Value} {unit.Key}"));
}

/// <param name="X">From where the army starts, away from the enemy or towards it by the side it is on.</param>
/// <param name="Turns">Quarter turns clockwise.</param>
public sealed record Placed(string Entity, int X, int Y, int Turns = 0);

/// <summary>
/// When a puzzle counts as solved: its army's value is at least this, it used the ability, and the enemy lost at least so
/// many times the Scraps it lost itself (whichever are given).
/// </summary>
public sealed record Solution
{
    public double? Value { get; init; }
    public string? Uses { get; init; }
    public double? Trade { get; init; }
}

/// <summary>
/// One kind of unit against another: the smallest armies that cost about the same (the most nearly so, when none do). The
/// report has them as a table, too.
/// </summary>
public sealed record Matchups
{
    public IReadOnlyList<string> First { get; init; } = [];
    public IReadOnlyList<string> Second { get; init; } = [];

    /// <summary>What a side may cost at most, in Scraps.</summary>
    public int Scraps { get; init; } = 60;

    /// <summary>By how much the dearer side's cost may be higher and still count as the same.</summary>
    public double Tolerance { get; init; } = 0.15;

    /// <summary>What each of a unit can't do without, by whole ids, e.g. what it stands on.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> With { get; init; } = new Dictionary<string, IReadOnlyList<string>>();

    /// <summary>
    /// Units there is only one of and nobody can buy: one of each fights, against what costs so many Scraps.
    /// </summary>
    public IReadOnlyDictionary<string, int> Single { get; init; } = new Dictionary<string, int>();

    /// <summary>
    /// How far apart fights start against a unit that holds a place, as it can move a step at most
    /// (<see cref="Practice.HoldsAPlace"/>). Whoever faces one may stay away; if they do, they are made to storm it
    /// (<see cref="Fight.StormedBy"/>).
    /// </summary>
    public int StormedFrom { get; init; } = 10;

    /// <summary>
    /// How many times dearer the loser's army is made in turn, as long as the winner still wins (<see cref="Efficiency"/>).
    /// </summary>
    public IReadOnlyList<double> Scales { get; init; } = [];

    /// <summary>
    /// The smallest armies of which the loser's costs about so many times as much, whatever is nearest when the units
    /// don't come so small.
    /// </summary>
    public Fight Dearer(Fight fight, string first, string second, bool firstWins, double scale, IReadOnlyDictionary<string, int> cost)
    {
        var (own, enemy) = (from one in Enumerable.Range(1, MostUnits)
            from other in Enumerable.Range(1, MostUnits)
            let ratio = firstWins ? (double)other * cost[second] / (one * cost[first]) : (double)one * cost[first] / (other * cost[second])
            orderby Math.Max(Math.Abs(Math.Log(ratio / scale)), Math.Log(1.25)), one + other
            select (one, other)).First();
        return fight with
        {
            First = Army(first, Single.ContainsKey(first) ? 1 : own), Second = Army(second, enemy), Scale = scale
        };
    }

    private const int MostUnits = 10;

    /// <param name="cost">What one of each costs in Scraps, with all it takes.</param>
    /// <param name="holding">The units that hold a place.</param>
    public IEnumerable<Fight> Fights(IReadOnlyDictionary<string, int> cost, IReadOnlySet<string> holding)
        => from first in First from second in Second select Between(first, second, cost, holding);

    public IReadOnlyDictionary<string, int> Army(string unit, int count) => With.GetValueOrDefault(unit, [])
        .GroupBy(company => company).ToDictionary(company => company.Key, company => company.Count() * count)
        .Append(new KeyValuePair<string, int>(unit, count)).ToDictionary(each => each.Key, each => each.Value);

    private Fight Between(string first, string second, IReadOnlyDictionary<string, int> cost, IReadOnlySet<string> holding)
    {
        int MostOf(string unit) => Single.ContainsKey(unit) ? 1 : Math.Max(1, Scraps / cost[unit]);

        var (own, enemy) = (from one in Enumerable.Range(1, MostOf(first))
            from other in Enumerable.Range(1, MostOf(second))
            let costs = (Own: one * cost[first], Enemy: other * cost[second])
            let dearer = (double)Math.Max(costs.Own, costs.Enemy) / Math.Min(costs.Own, costs.Enemy) - 1
            orderby Math.Max(dearer, Tolerance), costs.Own + costs.Enemy
            select (one, other)).First();
        var fight = new Fight { First = Army(first, own), Second = Army(second, enemy) };
        if (holding.Contains(first) || holding.Contains(second))
            return fight with { Distance = StormedFrom, StormedBy = holding.Contains(second) ? 0 : 1 };
        return fight;
    }
}

public sealed record Pairs
{
    public IReadOnlyList<IReadOnlyDictionary<string, int>> First { get; init; } = [];
    public IReadOnlyList<IReadOnlyDictionary<string, int>> Second { get; init; } = [];
}
