using LowAgeCommon;
using Newtonsoft.Json;

namespace LowAgeData
{
    [JsonConverter(typeof(ConditionFlagJsonConverter))]
    public class ConditionFlag : EnumValueObject<ConditionFlag, ConditionFlag.ConditionFlags>
    {
        /// <summary>
        /// Used in <see cref="MaskCondition"/>, <see cref="TileCondition"/>, <see cref="ResourceCondition"/>,
        /// <see cref="EntityCondition"/> or <see cref="BehaviourCondition"/>.
        /// </summary>
        public static ConditionFlag Exists => new ConditionFlag(ConditionFlags.Exists);
        
        /// <summary>
        /// Used in <see cref="MaskCondition"/>, <see cref="TileCondition"/>, <see cref="ResourceCondition"/>,
        /// <see cref="EntityCondition"/> or <see cref="BehaviourCondition"/>.
        /// </summary>
        public static ConditionFlag DoesNotExist => new ConditionFlag(ConditionFlags.DoesNotExist);

        public static ConditionFlag TargetIsCompleted => new ConditionFlag(ConditionFlags.TargetIsCompleted);
        public static ConditionFlag TargetDoesNotHaveFullHealth => new ConditionFlag(ConditionFlags.TargetDoesNotHaveFullHealth);
        /// <summary>
        /// No target is an actor, nor stands for one (an entity aimed at as an actor, e.g. Pyre's cargo, counts as that
        /// actor, as filters judge it).
        /// </summary>
        public static ConditionFlag NoActorTargetsFound => new ConditionFlag(ConditionFlags.NoActorTargetsFound);
        public static ConditionFlag TargetIsLowGround => new ConditionFlag(ConditionFlags.TargetIsLowGround);
        public static ConditionFlag TargetIsHighGround => new ConditionFlag(ConditionFlags.TargetIsHighGround);
        public static ConditionFlag TargetIsUnoccupied => new ConditionFlag(ConditionFlags.TargetIsUnoccupied);
        /// <summary>
        /// Every target is an entity of another blueprint than the effect chain's origin (each judged as what it stands
        /// for, see <see cref="Behaviours.Tether"/>), e.g. an attacker that isn't of the origin's kind.
        /// </summary>
        public static ConditionFlag TargetIsDifferentTypeThanOrigin => new ConditionFlag(ConditionFlags.TargetIsDifferentTypeThanOrigin);

        private ConditionFlag(ConditionFlags @enum) : base(@enum) { }
        
        private ConditionFlag(string? from) : base(from) { }
        
        public enum ConditionFlags
        {
            Exists,
            DoesNotExist,
            TargetIsCompleted,
            TargetDoesNotHaveFullHealth,
            NoActorTargetsFound,
            TargetIsLowGround,
            TargetIsHighGround,
            TargetIsUnoccupied,
            TargetIsDifferentTypeThanOrigin
        }

        private class ConditionFlagJsonConverter : JsonConverter
        {
            public override bool CanConvert(Type objectType)
            {
                return objectType == typeof(ConditionFlag);
            }
            
            public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer)
            {
                var id = (ConditionFlag)value!;
                serializer.Serialize(writer, id.ToString());
            }

            public override object? ReadJson(JsonReader reader, Type objectType, object? existingValue, JsonSerializer serializer)
            {
                if (reader.TokenType == JsonToken.Null) 
                    return null;
                
                var value = serializer.Deserialize<string>(reader);
                return new ConditionFlag(value);
            }
        }
    }
}