using LowAgeCommon;
using Newtonsoft.Json;

namespace LowAgeData
{
    [JsonConverter(typeof(ModificationFlagJsonConverter))]
    public class EntityModificationFlag : EnumValueObject<EntityModificationFlag, EntityModificationFlag.EntityModificationFlags>
    {
        public static EntityModificationFlag CannotBeHealed => new(EntityModificationFlags.CannotBeHealed);
        /// <summary>Every ability of the actor is disabled, its passives included.</summary>
        public static EntityModificationFlag AbilitiesDisabled => new(EntityModificationFlags.AbilitiesDisabled);
        /// <summary>The actor's planning-phase abilities are disabled; its other abilities and passives keep working.</summary>
        public static EntityModificationFlag PlanningAbilitiesDisabled => new(EntityModificationFlags.PlanningAbilitiesDisabled);
        /// <summary>The actor's action-phase abilities are disabled; its other abilities and passives keep working.</summary>
        public static EntityModificationFlag ActionAbilitiesDisabled => new(EntityModificationFlags.ActionAbilitiesDisabled);
        /// <summary>
        /// The unit moves through units of every team (and what stands for one), never stopping on them; structures
        /// still block it as they block its team.
        /// </summary>
        public static EntityModificationFlag MovesThroughEnemyUnits => new(EntityModificationFlags.MovesThroughEnemyUnits);
        /// <summary>
        /// The actor's action may hold only attacks and moves: its action-phase abilities are disabled.
        /// </summary>
        public static EntityModificationFlag MustExecuteAttack => new(EntityModificationFlags.MustExecuteAttack);
        /// <summary>The actor makes no attack.</summary>
        public static EntityModificationFlag CannotAttack => new(EntityModificationFlags.CannotAttack);
        /// <summary>The actor doesn't move on its own (it may still be moved, pushed or dragged).</summary>
        public static EntityModificationFlag MovementDisabled => new(EntityModificationFlags.MovementDisabled);
        /// <summary>
        /// The actor's attacks may target a unit of any team, its own player's included (never one standing as one
        /// with it).
        /// </summary>
        public static EntityModificationFlag CanAttackAnyTeam => new(EntityModificationFlags.CanAttackAnyTeam);
        /// <summary>
        /// No unit passes through the unit, its allies included (a unit passing units still does); nobody stops on it
        /// either way. Wins over <see cref="BlocksNobody"/>.
        /// </summary>
        public static EntityModificationFlag BlocksEveryone => new(EntityModificationFlags.BlocksEveryone);
        /// <summary>
        /// Every unit passes through the unit, its enemies included; nobody stops on it either way.
        /// <see cref="BlocksEveryone"/> wins over it.
        /// </summary>
        public static EntityModificationFlag BlocksNobody => new(EntityModificationFlags.BlocksNobody);
        /// <summary>
        /// The player who started the chain that applied it sees what the entity sees (as far as its own vision, if it has
        /// any), besides the entity's own player (a doodad's own sees nothing with it otherwise).
        /// </summary>
        public static EntityModificationFlag ProvidesVisionToOriginPlayer => new(EntityModificationFlags.ProvidesVisionToOriginPlayer);
        /// <summary>
        /// As <see cref="ProvidesVisionToOriginPlayer"/>, for that player's allies too.
        /// </summary>
        public static EntityModificationFlag ProvidesVisionToOriginAllies => new(EntityModificationFlags.ProvidesVisionToOriginAllies);
        /// <summary>
        /// Only the entity's player and their allies ever see it; they see it as they would without the flag.
        /// </summary>
        public static EntityModificationFlag OnlyVisibleToAllies => new(EntityModificationFlags.OnlyVisibleToAllies);
        /// <summary>
        /// A player sees the entity only while one of its tiles is in the fog of war for them (its own player too),
        /// instead of while they see one of its tiles.
        /// </summary>
        public static EntityModificationFlag OnlyVisibleInFogOfWar => new(EntityModificationFlags.OnlyVisibleInFogOfWar);
            
        /// <summary>
        /// The actor can't act: <see cref="AbilitiesDisabled"/> (passives too), <see cref="CannotAttack"/> and
        /// <see cref="MovementDisabled"/>, and it sits out the action phase (skipped in its initiative order; disabled
        /// during it, its action ends as soon as it starts).
        /// </summary>
        public static EntityModificationFlag FullyDisabled => new(EntityModificationFlags.FullyDisabled);

        private EntityModificationFlag(EntityModificationFlags @enum) : base(@enum) { }
        
        private EntityModificationFlag(string? from) : base(from) { }
        
        public enum EntityModificationFlags
        {
            CannotBeHealed,
            AbilitiesDisabled,
            MovesThroughEnemyUnits,
            MustExecuteAttack,
            CannotAttack,
            MovementDisabled,
            CanAttackAnyTeam,
            IgnoreArmour,
            ProvidesVisionToOriginPlayer,
            OnlyVisibleToAllies,
            OnlyVisibleInFogOfWar,
            FullyDisabled,
            BlocksEveryone,
            BlocksNobody,
            PlanningAbilitiesDisabled,
            ActionAbilitiesDisabled,
            ProvidesVisionToOriginAllies
        }

        private class ModificationFlagJsonConverter : JsonConverter
        {
            public override bool CanConvert(Type objectType)
            {
                return objectType == typeof(EntityModificationFlag);
            }
            
            public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer)
            {
                var id = (EntityModificationFlag)value!;
                serializer.Serialize(writer, id.ToString());
            }

            public override object? ReadJson(JsonReader reader, Type objectType, object? existingValue, JsonSerializer serializer)
            {
                if (reader.TokenType == JsonToken.Null) 
                    return null;
                
                var value = serializer.Deserialize<string>(reader);
                return new EntityModificationFlag(value);
            }
        }
    }
}