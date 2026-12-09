using System.Reflection;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

namespace LowAgeCore.Events;

/// <summary>
/// Restricts and stabilizes the <c>$type</c> names used when (de)serializing game events (network messages and saves).
/// <list type="bullet">
/// <item><b>Allowlist:</b> only game events (<see cref="IGameEvent"/>), ability focuses (<see cref="IAbilityFocus"/>) from
/// the given assemblies and a few framework types are accepted. Events arrive from other peers, and an unrestricted
/// <c>TypeNameHandling</c> would let a peer make the receiver instantiate arbitrary .NET types.</item>
/// <item><b>Stable names:</b> types are written by name only (namespace and assembly omitted, nested types as
/// <c>Outer+Inner</c>, e.g. an ability's nested <c>Focus</c>), and read by name ignoring the assembly — so moving an event to
/// another project or namespace keeps saves loadable. Saves from before this binder (<c>"Name, LowAge"</c>) load too.
/// Renamed types must be listed in <c>legacyNames</c>.</item>
/// </list>
/// </summary>
public sealed class GameEventTypeBinder : ISerializationBinder
{
    /// <summary>
    /// Framework types that appear in serialized events (e.g. an <c>IEnumerable&lt;int&gt;</c> property holding an
    /// array). Add here only when a new event needs it — serializing anything else fails fast.
    /// </summary>
    private static readonly IReadOnlyDictionary<string, Type> AllowedFrameworkTypes = new Dictionary<string, Type>
    {
        [typeof(int[]).FullName!] = typeof(int[]),
    };

    private readonly Dictionary<string, Type> _typesByName = [];
    private readonly Dictionary<Type, string> _namesByType = [];

    public GameEventTypeBinder(IEnumerable<Assembly> assemblies, IReadOnlyDictionary<string, Type>? legacyNames = null)
    {
        foreach (var type in assemblies.Distinct().SelectMany(GetLoadableTypes).Where(IsSerializableGameType))
        {
            var name = GetStableName(type);
            if (_typesByName.TryGetValue(name, out var existing))
                throw new InvalidOperationException(
                    $"Game event types '{existing.AssemblyQualifiedName}' and '{type.AssemblyQualifiedName}' have " +
                    $"the same serialized name '{name}'.");

            _typesByName[name] = type;
            _namesByType[type] = name;
        }

        foreach (var (legacyName, type) in legacyNames ?? new Dictionary<string, Type>())
            _typesByName.TryAdd(legacyName, type);
    }

    public IReadOnlyCollection<Type> AllowedTypes => _namesByType.Keys;

    public Type BindToType(string? assemblyName, string typeName)
    {
        if (_typesByName.TryGetValue(typeName, out var type))
            return type;

        if (AllowedFrameworkTypes.TryGetValue(typeName, out var frameworkType))
            return frameworkType;

        throw new JsonSerializationException($"Type '{typeName}' is not an allowed game event type.");
    }

    public void BindToName(Type serializedType, out string? assemblyName, out string? typeName)
    {
        if (_namesByType.TryGetValue(serializedType, out var name))
        {
            assemblyName = null;
            typeName = name;
            return;
        }

        if (AllowedFrameworkTypes.TryGetValue(serializedType.FullName ?? string.Empty, out _))
        {
            assemblyName = serializedType.Assembly.GetName().Name;
            typeName = serializedType.FullName;
            return;
        }

        throw new JsonSerializationException(
            $"Type '{serializedType.FullName}' is not an allowed game event type. Game events may only contain " +
            $"{nameof(IGameEvent)}/{nameof(IAbilityFocus)} types and the framework types allowed in " +
            $"{nameof(GameEventTypeBinder)}.");
    }

    private static bool IsSerializableGameType(Type type) => type is { IsAbstract: false, IsInterface: false }
        && (typeof(IGameEvent).IsAssignableFrom(type) || typeof(IAbilityFocus).IsAssignableFrom(type));

    private static string GetStableName(Type type)
    {
        var fullName = type.FullName ?? type.Name;
        return string.IsNullOrEmpty(type.Namespace) ? fullName : fullName[(type.Namespace.Length + 1)..];
    }

    private static IEnumerable<Type> GetLoadableTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException e)
        {
            return e.Types.Where(t => t is not null)!;
        }
    }
}
