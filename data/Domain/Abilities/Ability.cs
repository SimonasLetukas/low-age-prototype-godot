using Newtonsoft.Json;

namespace LowAgeData
{
    public class Ability : IDisplayable
    {
        protected Ability(
            AbilityId id,
            TurnPhase turnPhase,
            IList<ResearchId> researchNeeded,
            bool hasButton,
            bool loops,
            string displayName,
            string description, 
            EndsAt? cooldown = null,
            IList<Payment>? cost = null,
            bool? allowedAfterMoving = null)
        {
            Id = id;
            TurnPhase = turnPhase;
            ResearchNeeded = researchNeeded;
            HasButton = hasButton;
            Loops = loops;
            Cooldown = cooldown ?? EndsAt.Instant;
            Cost = cost ?? new List<Payment>();
            AllowedAfterMoving = allowedAfterMoving ?? false;
            DisplayName = displayName;
            Description = description;
        }

        [JsonProperty(Order = -4)] public AbilityId Id { get; }
        
        /// <summary>
        /// At which part of the round the button for this ability can be pressed.
        /// </summary>
        [JsonProperty(Order = -3)] public TurnPhase TurnPhase { get; }
        
        /// <summary>
        /// Required for all to be researched so that the <see cref="Ability"/> (and its button) would become active.
        /// </summary>
        [JsonProperty(Order = -2)] public IList<ResearchId> ResearchNeeded { get; }
        
        /// <summary>
        /// If true, the button is available when the <see cref="Actor"/> is selected. Can be useful to hide certain
        /// functionalities.
        /// </summary>
        public bool HasButton { get; }
        
        /// <summary>
        /// If true, after the ability is fully executed, it tries to automatically requeue itself,
        /// minimizing the input needed from the player.
        /// </summary>
        public bool Loops { get; }
        
        /// <summary>
        /// For how long after activation does the ability stay inactive.
        /// </summary>
        public EndsAt Cooldown { get; }
        
        /// <summary>
        /// Has to be paid in full for the <see cref="Ability"/> to start. Triggers once the button is pressed. The
        /// ability is considered inactive while the <see cref="Cost"/> is not fully paid. The timing of the payments
        /// depends on <see cref="TurnPhase"/>: <see cref="Common.TurnPhase.Planning"/> - paid at the end of the
        /// planning phase; <see cref="Common.TurnPhase.Action"/> - paid at the end of <see cref="Actor"/>'s action;
        /// <see cref="Common.TurnPhase.Passive"/> - cost is not used.
        /// </summary>
        public IList<Payment> Cost { get; }

        /// <summary>
        /// If true, it can be used however far its <see cref="Actor"/> moved in the same action, otherwise (by default)
        /// after a single step at most, as a ranged attack: for abilities meant for arriving, not for those meant to cost
        /// the walk. Only for abilities of <see cref="Common.TurnPhase.Action"/> that take the actor's ability action (an
        /// <see cref="AttackOverride"/> follows its attack's rule). Its button then shows the movement icon.
        /// </summary>
        public bool AllowedAfterMoving { get; }
        
        public string DisplayName { get; }
        public string Description { get; }
    }
}