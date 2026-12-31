namespace LowAgeData
{
    public class Instant : Ability
    {
        public Instant(
            AbilityId id,
            TurnPhase turnPhase,
            string displayName,
            string description,
            IList<EffectId> effects,
            bool? loops = null,
            EndsAt? cooldown = null,
            IList<ResearchId>? researchNeeded = null,
            IList<Payment>? cost = null,
            bool? allowedAfterMoving = null)
            : base(
                id,
                turnPhase,
                researchNeeded ?? new List<ResearchId>(),
                true,
                loops ?? false,
                displayName,
                description,
                cooldown,
                cost,
                allowedAfterMoving)
        {
            Effects = effects;
        }

        /// <summary>
        /// If all validators return true, all effects are executed in sequence.
        /// </summary>
        public IList<EffectId> Effects { get; }
    }
}