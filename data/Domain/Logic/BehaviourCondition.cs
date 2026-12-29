namespace LowAgeData
{
    /// <summary>
    /// <see cref="Condition"/> to target a specific <see cref="Behaviour"/>.
    /// </summary>
    public class BehaviourCondition : Condition
    {
        public BehaviourCondition(
            ConditionFlag conditionFlag,
            BehaviourId conditionedBehaviour,
            Location? behaviourOwner = null) : base(conditionFlag)
        {
            ConditionedBehaviour = conditionedBehaviour;
            BehaviourOwner = behaviourOwner;
        }
        
        /// <summary>
        /// Used to check for a specific <see cref="Behaviour"/>.
        /// </summary>
        public BehaviourId ConditionedBehaviour { get; }
        
        /// <summary>
        /// Whose behaviours are looked at: by default (null) the targets checked; <see cref="Location.Self"/> the
        /// initiator of the effect (or trigger) checked, <see cref="Location.Source"/> who started the effect before it,
        /// <see cref="Location.Origin"/> who started its chain. For a behaviour that allows an owner
        /// (<see cref="Behaviour.OwnerAllowed"/>), whose instance is looked for on the targets checked instead (e.g. an
        /// aim put on the target by the origin, not another's).
        /// </summary>
        public Location? BehaviourOwner { get; }
    }
}