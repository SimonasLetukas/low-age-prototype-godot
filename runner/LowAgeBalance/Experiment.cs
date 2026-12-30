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

    /// <summary>Another file of the folder whose settings hold unless this one has its own.</summary>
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
            from.Merge(json, new JsonMergeSettings { MergeArrayHandling = MergeArrayHandling.Replace });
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

    /// <summary>The puzzle it is, if any: what the army that isn't played by a simple fighter has to find.</summary>
    public Solution? Solved { get; init; }

    public string Title => Name ?? $"{TitleOf(First)} against {TitleOf(Second)}";

    public static string TitleOf(IReadOnlyDictionary<string, int> army)
        => string.Join(", ", army.Select(unit => unit.Value == 1 ? unit.Key : $"{unit.Value} {unit.Key}"));
}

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

public sealed record Pairs
{
    public IReadOnlyList<IReadOnlyDictionary<string, int>> First { get; init; } = [];
    public IReadOnlyList<IReadOnlyDictionary<string, int>> Second { get; init; } = [];
}
