using System.Runtime.CompilerServices;
using LowAgeData;
using LowAgeData.Domain.Factions;
using MultipurposePathfinding;
using Newtonsoft.Json;

namespace LowAgeTests.Core;

/// <summary>
/// Real content data (the committed data/data.json) and players for engine-independent core tests.
/// </summary>
public static class CoreTestData
{
    private static readonly Lazy<Blueprint> LazyBlueprint = new(LoadBlueprint);

    public static Blueprint Blueprint => LazyBlueprint.Value;

    public static Player Revelators { get; } = CreatePlayer(stableId: 0, FactionId.Revelators);
    public static Player Uee { get; } = CreatePlayer(stableId: 1, FactionId.Uee);

    public static Player CreatePlayer(int stableId, FactionId faction) => new()
    {
        Id = stableId + 1,
        StableId = stableId,
        Name = $"Player {stableId}",
        Faction = faction,
        Team = new Team(stableId + 1),
        Ready = true
    };

    private static Blueprint LoadBlueprint()
    {
        var json = File.ReadAllText(Path.Combine(RepositoryRoot(), "data", "data.json"));
        return JsonConvert.DeserializeObject<Blueprint>(json, new JsonSerializerSettings
        {
            SerializationBinder = new KnownTypesBinder(),
            TypeNameHandling = TypeNameHandling.Auto
        })!;
    }

    // The test assembly is built outside the repository, so locate it from this source file instead.
    private static string RepositoryRoot([CallerFilePath] string sourceFile = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(sourceFile)!, "..", ".."));
}
