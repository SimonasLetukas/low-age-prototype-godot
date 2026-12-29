namespace LowAgeData
{
    /// <summary>
    /// Stands in for one attack of its <see cref="Actor"/>: attacking with an attack of the <see cref="AttackType"/>
    /// executes this <see cref="Ability"/> on the target instead (an entity, or a tile when its first effect targets a
    /// <see cref="Location.Point"/>), within its <see cref="Target.TargetArea"/>, spending that attack's action. An
    /// entity overriding both of its attacks has two; one entity can't have two for the same attack (a content check).
    /// <para>
    /// It is a <see cref="Target"/> in everything else, except that each of its effects is judged by its own validators:
    /// those whose validators pass are executed, and it is refused only when none does (e.g. the first attack on a target
    /// aims, a later one also damages). It isn't an attack for what reacts to attacks (as no ability is). Decided: always
    /// in the action phase, with a button only to read about it (never activated from it), without looping or a leash
    /// area of its own.
    /// </para>
    /// </summary>
    public class AttackOverride : Target
    {
        public AttackOverride(
            AbilityId id,
            string displayName,
            string description,
            AttackType attackType,
            IShape targetArea,
            IList<EffectId> effects,
            bool? fallbackToAttack = null,
            IList<ResearchId>? researchNeeded = null,
            EndsAt? cooldown = null,
            IList<Payment>? cost = null)
            : base(
                id,
                TurnPhase.Action,
                displayName,
                description,
                targetArea,
                effects,
                false,
                researchNeeded,
                cooldown,
                cost)
        {
            AttackType = attackType;
            FallbackToAttack = fallbackToAttack ?? false;
        }

        /// <summary>
        /// The attack it stands in for.
        /// </summary>
        public AttackType AttackType { get; }

        /// <summary>
        /// If true, the attack is executed as usual where this can't be used (e.g. when <see cref="Target.TargetArea"/>,
        /// <see cref="Ability.Cooldown"/>, <see cref="ResearchId"/> or the <see cref="Validator"/>s of the underlying
        /// <see cref="Target.Effects"/> are not satisfied). False by default.
        /// </summary>
        public bool FallbackToAttack { get; }
    }
}
