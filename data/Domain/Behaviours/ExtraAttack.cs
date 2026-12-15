namespace LowAgeData
{
    public class ExtraAttack : Behaviour
    {
        public ExtraAttack(
            BehaviourId id,
            string displayName, 
            string description,
            string sprite,
            IList<AttackType> attackTypes,
            EndsAt? endsAt = null,
            bool canStack = false) 
            : base(
                id, 
                displayName, 
                description, 
                sprite,
                endsAt ?? EndsAt.Death,
                Alignment.Positive,
                canStack)
        {
            AttackTypes = attackTypes;
        }

        public IList<AttackType> AttackTypes { get; }
    }
}
