namespace LowAgeData
{
    public class Wait : Behaviour
    {
        public Wait(
            BehaviourId id,
            string displayName, 
            string description,
            EndsAt endsAt,
            BehaviourId? nextBehaviour = null) 
            : base(
                id, 
                displayName, 
                description, 
                endsAt,
                Alignment.Neutral)
        {
            NextBehaviour = nextBehaviour;
        }

        public BehaviourId? NextBehaviour { get; }
    }
}
