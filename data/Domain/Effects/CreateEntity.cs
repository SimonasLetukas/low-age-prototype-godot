namespace LowAgeData
{
    /// <summary>
    /// Creates an entity where its <see cref="Effect.Target"/> is: by default on the initiator itself
    /// (<see cref="Location.Self"/>, e.g. a passive's owner at birth), on a chosen tile with <see cref="Location.Point"/>
    /// (e.g. from a targeted ability), or on another entity's tile with <see cref="Location.Entity"/> (e.g. one a search
    /// found).
    /// </summary>
    public class CreateEntity : Effect
    {
        public CreateEntity(
            EffectId id,
            EntityId entityToCreate,
            IList<BehaviourId>? initialEntityBehaviours = null,
            Location? behaviourOwner = null,
            IList<Validator>? validators = null,
            Location? target = null,
            bool replaces = false,
            bool takesOverWork = false,
            int fallbackDistance = 0) 
            : base(
                id, 
                target ?? Location.Self, 
                validators ?? new List<Validator>())
        {
            EntityToCreate = entityToCreate;
            InitialEntityBehaviours = initialEntityBehaviours ?? new List<BehaviourId>();
            BehaviourOwner = behaviourOwner;
            Replaces = replaces;
            TakesOverWork = takesOverWork;
            FallbackDistance = fallbackDistance;
        }

        public EntityId EntityToCreate { get; }
        public IList<BehaviourId> InitialEntityBehaviours { get; }
        
        /// <summary>
        /// If <see cref="Behaviour.OwnerAllowed"/> is true, this property can be used to specify the owner.
        /// </summary>
        public Location? BehaviourOwner { get; }

        /// <summary>
        /// The created unit or structure takes the place of the entity it is created on (an entity target, by default the
        /// initiator, e.g. a unit turning into another): it may stand there as if that entity weren't, which leaves
        /// without its on-death behaviours (it doesn't die) as the other appears. A structure is turned as the replaced
        /// one. Where it can't stand even so, nothing happens. It is a new entity: full health and shields, none of the
        /// replaced one's behaviours (decided). Only on an entity target, and the only way to create a structure (a
        /// content check). False by default.
        /// </summary>
        public bool Replaces { get; }

        /// <summary>
        /// Replacing, the created one goes on with what the replaced one was working on with an ability both have, e.g.
        /// its builds, with what was paid and built so far (decided for the UEE's cores). Otherwise its activations are
        /// cancelled as those of any actor that goes. False by default.
        /// </summary>
        public bool TakesOverWork { get; }

        /// <summary>
        /// Where something is in the way, it is created on the closest tile within this Distance where nothing is (on
        /// the same level if there is one). 0 by default: there or not at all.
        /// </summary>
        public int FallbackDistance { get; }
    }
}
