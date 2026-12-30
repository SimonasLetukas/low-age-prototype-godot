using Newtonsoft.Json.Serialization;

namespace LowAgeVisualData;

/// <summary>
/// The kinds of looks and of preview areas as they are named in visual.json; the rules data's types (e.g. the shapes of
/// a <see cref="ShapeArea"/>) as the rules data names them.
/// </summary>
public class LookTypesBinder : ISerializationBinder
{
    private static readonly Type[] KnownTypes =
    [
        typeof(Icon), typeof(Sprite), typeof(TileLook), typeof(Patch), typeof(Likeness),
        typeof(ShapeArea), typeof(EntityArea), typeof(SearchArea)
    ];

    private static readonly KnownTypesBinder RulesTypes = new();

    public Type BindToType(string? assemblyName, string typeName)
        => KnownTypes.SingleOrDefault(type => type.Name == typeName) ?? RulesTypes.BindToType(assemblyName, typeName);

    public void BindToName(Type serializedType, out string? assemblyName, out string typeName)
    {
        assemblyName = null;
        typeName = serializedType.Name;
    }
}
