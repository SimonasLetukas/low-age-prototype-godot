using System.Runtime.CompilerServices;
using Newtonsoft.Json;

namespace LowAgeTests.Core;

/// <summary>
/// The real content (the committed data/data.json) and other files of the repository, for the few tests that need
/// them (<see cref="RealContentTests"/>, the save replay). Every other test builds its own content.
/// </summary>
public static class RealContent
{
    private static readonly Lazy<Blueprint> LazyBlueprint = new(() => JsonConvert.DeserializeObject<Blueprint>(
        File.ReadAllText(Path.Combine(RepositoryRoot(), "data", "data.json")), new JsonSerializerSettings
        {
            SerializationBinder = new KnownTypesBinder(),
            TypeNameHandling = TypeNameHandling.Auto
        })!);

    public static Blueprint Blueprint => LazyBlueprint.Value;

    /// <summary>The repository's root (the test assembly is built outside the repository, so found from here).</summary>
    public static string RepositoryRoot([CallerFilePath] string sourceFile = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(sourceFile)!, "..", "..", ".."));
}
