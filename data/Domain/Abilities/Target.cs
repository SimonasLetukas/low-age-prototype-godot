namespace LowAgeData
{
    public class Target : Ability
    {
        public Target(
            AbilityId id,
            TurnPhase turnPhase,
            string displayName,
            string description,
            IShape targetArea,
            IList<EffectId> effects,
            bool? loops = null,
            IList<ResearchId>? researchNeeded = null,
            EndsAt? cooldown = null,
            IList<Payment>? cost = null,
            IShape? leashArea = null)
            : base(
                id,
                turnPhase,
                researchNeeded ?? new List<ResearchId>(),
                true,
                loops ?? false,
                displayName,
                description,
                cooldown,
                cost)
        {
            TargetArea = targetArea;
            Effects = effects;
            LeashArea = leashArea ?? new Map();
        }

        public IShape TargetArea { get; }
        
        /// <summary>
        /// If all validators return true, all effects are executed in sequence.
        /// </summary>
        public IList<EffectId> Effects { get; }

        /// <summary>
        /// <para>
        /// If the execution of this <see cref="Ability"/> is ever delayed (e.g. when <see cref="Ability.Cost"/> is
        /// being paid), <see cref="LeashArea"/> defines what is the biggest possible area for the targeted
        /// <see cref="Actor"/>s to be inside when the execution starts. In other words, if the targeted
        /// <see cref="Actor"/> leaves the <see cref="LeashArea"/> while the execution is delayed, the ability is
        /// cancelled and the <see cref="Ability.Cost"/> is refunded.
        /// </para>
        /// <para>
        /// By default, the <see cref="LeashArea"/> has the size of the map.
        /// </para> 
        /// </summary>
        public IShape LeashArea { get; }
    }
}