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
            Location? target = null) 
            : base(
                id, 
                target ?? Location.Self, 
                validators ?? new List<Validator>())
        {
            EntityToCreate = entityToCreate;
            InitialEntityBehaviours = initialEntityBehaviours ?? new List<BehaviourId>();
            BehaviourOwner = behaviourOwner;
        }

        public EntityId EntityToCreate { get; }
        public IList<BehaviourId> InitialEntityBehaviours { get; }
        
        /// <summary>
        /// If <see cref="Behaviour.OwnerAllowed"/> is true, this property can be used to specify the owner.
        /// </summary>
        public Location? BehaviourOwner { get; }
    }
}
