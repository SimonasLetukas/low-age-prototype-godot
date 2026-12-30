using LowAgeCommon;
using Newtonsoft.Json;

namespace LowAgeData
{
    [JsonConverter(typeof(StartingSetupIdJsonConverter))]
    public class StartingSetupId : Id
    {
        [JsonConstructor]
        public StartingSetupId(string value, bool addPrefix = false) : base(addPrefix ? $"starting-setup-{value}" : value)
        {
        }

        public static StartingSetupId Standard => new StartingSetupId($"{nameof(Standard)}".ToKebabCase(), true);
        public static StartingSetupId Everything => new StartingSetupId($"{nameof(Everything)}".ToKebabCase(), true);
        
        private class StartingSetupIdJsonConverter : JsonConverter
        {
            public override bool CanConvert(Type objectType)
            {
                return objectType == typeof(StartingSetupId);
            }
            
            public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer)
            {
                var id = (StartingSetupId)value!;
                serializer.Serialize(writer, id.ToString());
            }

            public override object? ReadJson(JsonReader reader, Type objectType, object? existingValue, JsonSerializer serializer)
            {
                if (reader.TokenType == JsonToken.Null) 
                    return null;
                
                var value = serializer.Deserialize<string>(reader);
                return new StartingSetupId(value ?? throw new InvalidOperationException());
            }
        }
    }
}