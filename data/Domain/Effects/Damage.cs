namespace LowAgeData
{
    public class Damage : Effect
    {
        public Damage(
            EffectId id,
            DamageType damageType,
            Amount? amount = null,
            ActorAttribute? bonusTo = null,
            Amount? bonusAmount = null,
            Location? target = null,
            bool? ignoresArmour = null,
            bool? ignoresShield = null,
            bool? areaOfEffect = null,
            IList<IFilterItem>? filters = null,
            IList<Validator>? validators = null) 
            : base(
                id, 
                target ?? Location.Entity, 
                validators ?? new List<Validator>())
        {
            DamageType = damageType;
            Amount = amount ?? new Amount(0);
            BonusTo = bonusTo;
            BonusAmount = bonusAmount ?? new Amount(0);
            IgnoresArmour = ignoresArmour ?? false;
            IgnoresShield = ignoresShield ?? false;
            AreaOfEffect = areaOfEffect ?? false;
            Filters = filters ?? new List<IFilterItem>();
        }
        
        public DamageType DamageType { get; }
        public Amount Amount { get; }
        public ActorAttribute? BonusTo { get; }
        public Amount BonusAmount { get; }
        public bool IgnoresArmour { get; }
        public bool IgnoresShield { get; }

        /// <summary>
        /// Its hit is an area's (e.g. run by a search on everyone in a shape): a <see cref="Tether"/> sharing damage
        /// shares it as its <see cref="Tether.SharesAreaOfEffect"/> says, and each actor is hurt once by it however many
        /// of the entities found share damage with it. A single hit (false, the default) is shared by every such tether.
        /// Marked in the data, not deduced (decided): a debuff's later damage can't be told from a single hit's by its
        /// chain, and a damage type of its own would change armour and interceptions.
        /// </summary>
        public bool AreaOfEffect { get; }
        public IList<IFilterItem> Filters { get; }
    }
}
