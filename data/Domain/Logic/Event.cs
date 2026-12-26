using LowAgeCommon;
using Newtonsoft.Json;

namespace LowAgeData
{
    /// <summary>
    /// An <see cref="Event"/> describes WHEN, while a <see cref="Validator"/> could afterwards describe IF. The event
    /// names reference <see cref="Location"/> in the effect chain, in which <see cref="Entity"/> refers to
    /// <see cref="Location.Self"/>.
    /// </summary>
    [JsonConverter(typeof(EventJsonConverter))]
    public class Event : EnumValueObject<Event, Event.Events>
    {
        /// <summary>
        /// Interruption is considered anything that disables the use of abilities (NOT attacks): stuns, silences, etc.
        /// </summary>
        public static Event OriginIsInterrupted => new Event(Events.OriginIsInterrupted);
        public static Event OriginIsDestroyed => new Event(Events.OriginIsDestroyed);
        public static Event SourceIsDestroyed => new Event(Events.SourceIsDestroyed);
        /// <summary>
        /// Triggers once a game event is over, whatever it was (a move or a part of one, a push, a death, an
        /// ability...), when the trigger's validators pass: once each time they come to pass, not again while they keep
        /// passing. E.g. with a <see cref="ResultValidator"/> whose search around the <see cref="Entity"/> (its self,
        /// in a trigger) no longer finds the <see cref="Location.Source"/>: a behaviour lost once whoever applied it is
        /// out of the search's reach, however they came apart.
        /// </summary>
        public static Event GameEventApplied => new Event(Events.GameEventApplied);
        /// <summary>
        /// Triggers for each tile the <see cref="Entity"/> left on a move (its own, or being dragged along by a
        /// <see cref="Behaviours.Tether"/>), in order, once the move is done: effects aimed at a
        /// <see cref="Location.Point"/> land on that tile, on its level.
        /// </summary>
        public static Event EntityLeftTile => new Event(Events.EntityLeftTile);
        public static Event EntityFinishedMoving => new Event(Events.EntityFinishedMoving);
        /// <summary>
        /// Triggers when a melee or ranged attack aimed at the <see cref="Entity"/> was applied, once its hit landed
        /// (unless it destroyed the entity); the trigger's validators look at the attacker. A hit shared through another
        /// entity, an area's splash and an ability's damage are no attack on it.
        /// </summary>
        public static Event EntityIsAttacked => new Event(Events.EntityIsAttacked);
        public static Event EntityMeleeAttacks => new Event(Events.EntityMeleeAttacks);
        public static Event EntityRangedAttacks => new Event(Events.EntityRangedAttacks);
        public static Event EntityStartedPlanningPhase => new Event(Events.EntityStartedPlanningPhase);
        public static Event EntityStartedActionPhase => new Event(Events.EntityStartedActionPhase);
        public static Event EntityStartedAction => new Event(Events.EntityStartedAction);
        
        /// <summary>
        /// Triggers when a <see cref="Mask"/> is added or removed. 
        /// </summary>
        public static Event EntityMaskChanged => new Event(Events.EntityMaskChanged);
        public static Event PlayerResourcesStockpileUpdated => new Event(Events.PlayerResourcesStockpileUpdated);

        /// <summary>
        /// Triggers when any behaviour of the <see cref="Entity"/> ends or is taken off, once it has left it (so a
        /// condition no longer finds it there), e.g. to end a behaviour once another is gone.
        /// </summary>
        public static Event EntityBehaviourEnded => new Event(Events.EntityBehaviourEnded);

        private Event(Events @enum) : base(@enum) { }

        private Event(string? from) : base(from) { }

        public enum Events
        {
            OriginIsInterrupted,
            OriginIsDestroyed,
            SourceIsDestroyed,
            GameEventApplied,
            EntityLeftTile,
            EntityFinishedMoving,
            EntityIsAttacked,            
            EntityMeleeAttacks,
            EntityRangedAttacks,
            EntityStartedPlanningPhase,
            EntityStartedActionPhase,
            EntityStartedAction,
            EntityMaskChanged,
            PlayerResourcesStockpileUpdated,
            EntityBehaviourEnded
        }
        
        private class EventJsonConverter : JsonConverter
        {
            public override bool CanConvert(Type objectType)
            {
                return objectType == typeof(Event);
            }
            
            public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer)
            {
                var id = (Event)value!;
                serializer.Serialize(writer, id.ToString());
            }

            public override object? ReadJson(JsonReader reader, Type objectType, object? existingValue, JsonSerializer serializer)
            {
                if (reader.TokenType == JsonToken.Null) 
                    return null;
                
                var value = serializer.Deserialize<string>(reader);
                return new Event(value);
            }
        }
    }
}
