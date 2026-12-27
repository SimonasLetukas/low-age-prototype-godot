namespace LowAgeData
{
    public class ApplyBehaviour : Effect
    {
        public ApplyBehaviour(
            EffectId id,
            IList<BehaviourId> behavioursToApply,
            Location? target = null,
            IList<IFilterItem>? filters = null,
            Location? behaviourOwner = null,
            bool? waitForInitialEffects = null,
            bool? areaOfEffect = null,
            IList<Validator>? validators = null)
            : base(
                id, 
                target ?? Location.Inherited,
                validators ?? new List<Validator>())
        {
            BehavioursToApply = behavioursToApply;
            Filters = filters ?? new List<IFilterItem>();
            BehaviourOwner = behaviourOwner;
            WaitForInitialEffects = waitForInitialEffects ?? false;
            AreaOfEffect = areaOfEffect ?? false;
        }

        public IList<BehaviourId> BehavioursToApply { get; }
        public IList<IFilterItem> Filters { get; }
        
        /// <summary>
        /// If <see cref="Behaviour.OwnerAllowed"/> is true, this property can be used to specify the owner.
        /// </summary>
        public Location? BehaviourOwner { get; }
        
        /// <summary>
        /// When <see cref="ApplyBehaviour"/> is called from <see cref="Ability"/>, this flag makes sure that
        /// <see cref="Behaviour"/> <see cref="Effect"/>s are executed until the <see cref="Ability"/> is considered
        /// executed. Otherwise the <see cref="Ability"/> is cancelled and action is not consumed, if applicable.
        /// </summary>
        public bool WaitForInitialEffects { get; }

        /// <summary>
        /// What it applies is an area's lingering effect on each one it reaches (e.g. a contamination left by a doodad's
        /// search): applied also to the actors a <see cref="Tether"/> sharing damage shares it with, as its
        /// <see cref="Tether.SharesAreaOfEffect"/> says, each once; a hit the applied behaviours deal later is their
        /// owner's own, never shared (decided: by then whom the area reached is no longer known, so one stay in the goo
        /// would hurt twice). False by default.
        /// </summary>
        public bool AreaOfEffect { get; }
    }
}
