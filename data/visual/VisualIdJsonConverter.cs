using LowAgeCommon;
using Newtonsoft.Json;

namespace LowAgeVisualData;

/// <summary>Writes an id of the visual data as its plain text and reads it back.</summary>
/// <typeparam name="TId">An id with a constructor taking its value and whether to add its prefix.</typeparam>
public class VisualIdJsonConverter<TId> : JsonConverter<TId> where TId : Id
{
    public override void WriteJson(JsonWriter writer, TId? value, JsonSerializer serializer)
        => writer.WriteValue(value?.ToString());

    public override TId? ReadJson(JsonReader reader, Type objectType, TId? existingValue, bool hasExistingValue,
        JsonSerializer serializer)
        => reader.Value is string value ? (TId)Activator.CreateInstance(typeof(TId), value, false)! : null;
}
