namespace LowAgeData
{
    public class Destroy : Effect
    {
        public Destroy(
            EffectId id, 
            Location? target = null,
            IList<Validator>? validators = null,
            bool blocksBehaviours = false,
            bool ignoreOnDeath = false) 
            : base(
                id, 
                target ?? Location.Self, 
                validators ?? new List<Validator>())
        {
            BlocksBehaviours = blocksBehaviours;
            IgnoreOnDeath = ignoreOnDeath;
        }
        
        /// <summary>
        /// If true, no <see cref="Behaviour"/> of the destroyed <see cref="Entity"/> can trigger their on-death
        /// functionalities (e.g. <see cref="Buff"/> would not execute <see cref="Buff.FinalEffects"/>). False by
        /// default.
        /// </summary>
        public bool BlocksBehaviours { get; }

        /// <summary>
        /// If true, the <see cref="Entity"/> leaves the game without dying: none of its on-death functionalities trigger
        /// (as with <see cref="BlocksBehaviours"/>), nobody is credited with a kill, and it isn't logged as destroyed.
        /// What lasts only as long as the entity is there still ends (e.g. an <see cref="Event.OriginIsDestroyed"/>
        /// trigger). False by default.
        /// </summary>
        public bool IgnoreOnDeath { get; }
    }
}
