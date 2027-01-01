namespace LowAgeData
{
    public class Passive : Ability
    {
        public Passive(
            AbilityId id,
            string displayName,
            string description,
            bool hasButton = false,
            EffectId? periodicSearchEffect = null,
            IList<ResearchId>? researchNeeded = null,
            IList<EffectId>? onHitEffects = null,
            IList<AttackType>? onHitAttackTypes = null,
            IList<EffectId>? onBirthEffects = null,
            BehaviourId? onBuildBehaviour = null,
            bool cannotBeDisabled = false)
            : base(
                id,
                TurnPhase.Passive,
                researchNeeded ?? new List<ResearchId>(),
                hasButton,
                false,
                displayName,
                description,
                EndsAt.Instant,
                new List<Payment>())
        {
            PeriodicSearchEffect = periodicSearchEffect;
            OnHitEffects = onHitEffects ?? new List<EffectId>();
            OnHitAttackTypes = onHitAttackTypes ?? new List<AttackType>();
            OnBirthEffects = onBirthEffects ?? new List<EffectId>();
            OnBuildBehaviour = onBuildBehaviour;
            CannotBeDisabled = cannotBeDisabled;
        }

        /// <summary>
        /// Executes <see cref="Search"/> effect as often as possible. <see cref="Search"/>'s 
        /// <see cref="Search.TriggerFlags"/> control the periodicity.
        /// </summary>
        public EffectId? PeriodicSearchEffect { get; }

        /// <summary>
        /// Executes effects just before each attack hits the target.
        /// </summary>
        public IList<EffectId> OnHitEffects { get; }

        /// <summary>
        /// Determines which attack types trigger the on-hit effect.
        /// </summary>
        public IList<AttackType> OnHitAttackTypes { get; }

        /// <summary>
        /// Executes effect upon birth or upon research completion on an entity with this ability.
        /// </summary>
        public IList<EffectId> OnBirthEffects { get; }

        /// <summary>
        /// <see cref="Buildable"/> behaviour checked before and applied after <see cref="Build"/> start.
        /// </summary>
        public BehaviourId? OnBuildBehaviour { get; }

        /// <summary>
        /// It works on whatever disables its actor's abilities (a silence, a lack of Power, an actor that can't act at
        /// all): for what an actor is, rather than what it does. So every passive that only gives something at birth, which
        /// stays, unless it needs Power (a content test). The entity panel says it after the description. False by default.
        /// </summary>
        public bool CannotBeDisabled { get; }
    }
}