using Newtonsoft.Json.Serialization;

namespace LowAgeVisualData;

/// <summary>The kinds of looks as they are named in visual.json.</summary>
public class LookTypesBinder : ISerializationBinder
{
    private static readonly Type[] KnownTypes = [typeof(Icon), typeof(Sprite), typeof(TileLook)];

    public Type BindToType(string? assemblyName, string typeName)
        => KnownTypes.SingleOrDefault(type => type.Name == typeName)
           ?? throw new UnknownTypeException($"Type '{typeName}' is not a known kind of look.");

    public void BindToName(Type serializedType, out string? assemblyName, out string typeName)
    {
        assemblyName = null;
        typeName = serializedType.Name;
    }
}
