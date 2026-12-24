using LowAgeCommon;
using Newtonsoft.Json;

namespace LowAgeData
{
    /// <summary>
    /// How a <see cref="Tether"/> sharing damage shares a hit of an area (<see cref="Damage.AreaOfEffect"/>, a fall) and
    /// what an area leaves (<see cref="ApplyBehaviour.AreaOfEffect"/>) between the two it ties.
    /// </summary>
    [JsonConverter(typeof(AreaOfEffectSharingJsonConverter))]
    public class AreaOfEffectSharing : EnumValueObject<AreaOfEffectSharing, AreaOfEffectSharing.AreaOfEffectSharings>
    {
        /// <summary>An area hurts only those it reaches (single hits are still shared).</summary>
        public static AreaOfEffectSharing Never => new(AreaOfEffectSharings.Never);

        /// <summary>
        /// An area reaching both hurts each once and shares nothing; one reaching only one of them (by its filters or
        /// its shape) is shared with the other, as if it reached it too.
        /// </summary>
        public static AreaOfEffectSharing WhenMissed => new(AreaOfEffectSharings.WhenMissed);

        /// <summary>Every area hit is shared, so an area reaching both hurts each twice.</summary>
        public static AreaOfEffectSharing Always => new(AreaOfEffectSharings.Always);

        private AreaOfEffectSharing(AreaOfEffectSharings @enum) : base(@enum) { }

        private AreaOfEffectSharing(string? from) : base(from) { }

        public enum AreaOfEffectSharings
        {
            Never,
            WhenMissed,
            Always
        }

        private class AreaOfEffectSharingJsonConverter : JsonConverter
        {
            public override bool CanConvert(Type objectType)
            {
                return objectType == typeof(AreaOfEffectSharing);
            }

            public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer)
            {
                var id = (AreaOfEffectSharing)value!;
                serializer.Serialize(writer, id.ToString());
            }

            public override object? ReadJson(JsonReader reader, Type objectType, object? existingValue,
                JsonSerializer serializer)
            {
                if (reader.TokenType == JsonToken.Null)
                    return null;

                var value = serializer.Deserialize<string>(reader);
                return new AreaOfEffectSharing(value);
            }
        }
    }
}
