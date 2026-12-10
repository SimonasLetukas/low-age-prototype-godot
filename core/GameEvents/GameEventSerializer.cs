using System.Reflection;
using Newtonsoft.Json;

namespace LowAgeCore;

/// <summary>
/// Serializes game events for the network and saves, with polymorphic types restricted and named by
/// <see cref="GameEventTypeBinder"/>.
/// </summary>
public sealed class GameEventSerializer(IEnumerable<Assembly> assemblies)
{
    private readonly JsonSerializerSettings _settings = new()
    {
        TypeNameHandling = TypeNameHandling.Auto,
        SerializationBinder = new GameEventTypeBinder(assemblies, LegacyNames)
    };

    /// <summary>
    /// Names of renamed types in older saves.
    /// </summary>
    private static readonly IReadOnlyDictionary<string, Type> LegacyNames = new Dictionary<string, Type>
    {
        ["BuildNode+Focus"] = typeof(BuildFocus),
        ["InstantNode+Focus"] = typeof(InstantFocus),
        ["PassiveNode+Focus"] = typeof(PassiveFocus),
        ["ResearchNode+Focus"] = typeof(ResearchFocus),
        ["TargetNode+Focus"] = typeof(TargetFocus),
        ["ToggleNode+Focus"] = typeof(ToggleFocus),
    };

    public GameEventTypeBinder Binder => (GameEventTypeBinder)_settings.SerializationBinder!;

    public string Serialize(IGameEvent gameEvent) => JsonConvert.SerializeObject(gameEvent, typeof(IGameEvent), _settings);

    public IGameEvent Deserialize(string gameEvent) => JsonConvert.DeserializeObject<IGameEvent>(gameEvent, _settings)
        ?? throw new JsonSerializationException("Game event deserialized to null.");
}
