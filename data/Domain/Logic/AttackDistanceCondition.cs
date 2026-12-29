namespace LowAgeData
{
    /// <summary>
    /// <see cref="Condition"/> on where the targets stand from an attacker: any of their tiles is one its attack of the
    /// <see cref="AttackType"/> reaches from where it stands (<see cref="ConditionFlag.Exists"/>), or none is
    /// (<see cref="ConditionFlag.DoesNotExist"/>), with the attack's modifications, as if it attacked. In a
    /// <see cref="Trigger"/> the targets are the highest tiles the behaviour's entity stands on.
    /// </summary>
    public class AttackDistanceCondition : Condition
    {
        public AttackDistanceCondition(
            ConditionFlag conditionFlag,
            AttackType attackType,
            Location attacker) : base(conditionFlag)
        {
            AttackType = attackType;
            Attacker = attacker;
        }

        /// <summary>
        /// The attack whose distance is looked at.
        /// </summary>
        public AttackType AttackType { get; }

        /// <summary>
        /// Whose attack it is: <see cref="Location.Self"/> the initiator of the effect (or trigger) checked,
        /// <see cref="Location.Source"/> who started the effect before it, <see cref="Location.Origin"/> who started
        /// its chain.
        /// </summary>
        public Location Attacker { get; }
    }
}
