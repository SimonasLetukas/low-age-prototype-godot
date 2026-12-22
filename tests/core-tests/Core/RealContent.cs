using System.Runtime.CompilerServices;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace LowAgeTests.Core;

/// <summary>
/// The real content (the committed data/data.json) and other files of the repository, for the few tests that need
/// them (<see cref="RealContentTests"/>, the save replay). Every other test builds its own content.
/// </summary>
public static class RealContent
{
    private static readonly JsonSerializerSettings Settings = new()
    {
        SerializationBinder = new KnownTypesBinder(),
        TypeNameHandling = TypeNameHandling.Auto
    };

    private static readonly Lazy<string> LazyJson = new(() =>
        File.ReadAllText(Path.Combine(RepositoryRoot(), "data", "data.json")));

    private static readonly Lazy<Blueprint> LazyBlueprint = new(() =>
        JsonConvert.DeserializeObject<Blueprint>(LazyJson.Value, Settings)!);

    private static readonly Lazy<string> LazyJsonWithoutResearchNeeds = new(() =>
    {
        var content = JObject.Parse(LazyJson.Value);
        var needs = content.Descendants().OfType<JProperty>()
            .Where(property => property.Name == "researchNeeded")
            .ToList();
        foreach (var needed in needs)
            needed.Value = new JArray();
        return content.ToString(Formatting.None);
    });

    private static readonly Lazy<Blueprint> LazyBlueprintWithoutResearchNeeds = new(() =>
        JsonConvert.DeserializeObject<Blueprint>(LazyJsonWithoutResearchNeeds.Value, Settings)!);

    public static Blueprint Blueprint => LazyBlueprint.Value;

    /// <summary>The real content as data.json has it (for its hash).</summary>
    public static string Json => LazyJson.Value;

    /// <summary>
    /// The real content without any research needs (abilities, passives, selections), as if every player had all
    /// research from the start: lets the bot games reach what research gates.
    /// </summary>
    public static Blueprint BlueprintWithoutResearchNeeds => LazyBlueprintWithoutResearchNeeds.Value;

    /// <summary>The JSON of <see cref="BlueprintWithoutResearchNeeds"/> (for its hash).</summary>
    public static string JsonWithoutResearchNeeds => LazyJsonWithoutResearchNeeds.Value;

    /// <summary>The repository's root (the test assembly is built outside the repository, so found from here).</summary>
    public static string RepositoryRoot([CallerFilePath] string sourceFile = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(sourceFile)!, "..", "..", ".."));
}
