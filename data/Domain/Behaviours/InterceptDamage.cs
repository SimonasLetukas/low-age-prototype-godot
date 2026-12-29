namespace LowAgeData
{
    /// <summary>
    /// A <see cref="Behaviour"/> that intercepts the initial incoming <see cref="Damage"/> (before armour) and
    /// acts on it in various ways. 
    /// </summary>
    public class InterceptDamage : Behaviour
    {
        public InterceptDamage(
            BehaviourId id,
            string displayName, 
            string description,
            EndsAt endsAt,
            Alignment? alignment = null,
            int? numberOfInterceptions = null,
            IList<DamageType>? interceptedDamageTypes = null,
            Amount? amountDealtInstead = null,
            DamageType? damageTypeDealtInstead = null,
            Location? shareWith = null,
            Amount? amountShared = null,
            DamageType? damageTypeShared = null,
            bool? reduceByTheSharedAmount = null,
            bool? reduceOnceForAllOwners = null,
            IList<Trigger>? triggers = null,
            bool? ownerAllowed = null,
            bool? hasSameInstanceForAllOwners = null) 
            : base(
                id, 
                displayName, 
                description, 
                endsAt,
                alignment ?? Alignment.Neutral,
                triggers: triggers,
                removeOnConditionsMet: true,
                ownerAllowed: ownerAllowed, 
                hasSameInstanceForAllOwners: hasSameInstanceForAllOwners)
        {
            NumberOfInterceptions = numberOfInterceptions ?? -1;
            InterceptedDamageTypes = interceptedDamageTypes 
                                     ?? [DamageType.Melee, DamageType.Ranged, DamageType.Pure];
            AmountDealtInstead = amountDealtInstead;
            DamageTypeDealtInstead = damageTypeDealtInstead;
            ShareWith = shareWith;
            AmountShared = amountShared;
            DamageTypeShared = damageTypeShared;
            ReduceByTheSharedAmount = reduceByTheSharedAmount ?? false;
            ReduceOnceForAllOwners = reduceOnceForAllOwners ?? false;
        }
        
        /// <summary>
        /// How many interceptions are executed until this <see cref="Behaviour"/> is removed. Value of '-1' means that
        /// there is no limit of interceptions. 
        /// </summary>
        public int NumberOfInterceptions { get; }
        
        /// <summary>
        /// List of <see cref="DamageType"/>s that can trigger this <see cref="Behaviour"/>.
        ///
        /// Default = [<see cref="DamageType.Melee"/>, <see cref="DamageType.Ranged"/>, <see cref="DamageType.Pure"/>]
        /// (all main damage types). 
        /// </summary>
        public IList<DamageType> InterceptedDamageTypes { get; }
        
        /// <summary>
        /// Specifies the <see cref="Amount"/> of damage this <see cref="Actor"/> receives instead of the intercepted
        /// <see cref="Amount"/>. Can be set to deal <see cref="Amount.Flat"/> or a <see cref="Amount.Multiplier"/>
        /// of the intercepted <see cref="Amount"/>.
        ///
        /// Note: In <see cref="Amount"/>.<see cref="Amount.MultiplyTarget"/> the '<see cref="Location.Inherited"/>'
        /// value means that the incoming damage is taken as the multiply target. 
        /// </summary>
        public Amount? AmountDealtInstead { get; }
        
        /// <summary>
        /// If set, changes any outgoing damage <see cref="AmountDealtInstead"/> to the specified
        /// <see cref="DamageType"/>. Otherwise the <see cref="DamageType"/> is retained.
        /// </summary>
        public DamageType? DamageTypeDealtInstead { get; }
        
        /// <summary>
        /// Who takes a share (<see cref="AmountShared"/>) of the damage its owner receives, dealt by who dealt that
        /// damage: who applied this <see cref="Behaviour"/> (<see cref="Location.Source"/>) or the start of its effect
        /// chain (<see cref="Location.Origin"/>). It takes the share through its own armour, shields and other
        /// interceptions, and never shares it on.
        /// </summary>
        public Location? ShareWith { get; }
        
        /// <summary>
        /// Specifies the amount of damage dealt to the <see cref="Actor"/> specified in <see cref="ShareWith"/>.
        /// <see cref="AmountShared"/> can be set to deal <see cref="Amount.Flat"/> or a <see cref="Amount.Multiplier"/>
        /// of the received damage. A fraction is rounded up.
        /// </summary>
        public Amount? AmountShared { get; }
        
        /// <summary>
        /// If set, changes any outgoing damage <see cref="AmountShared"/> to the specified
        /// <see cref="DamageType"/>. Otherwise the <see cref="DamageType"/> is retained.
        /// </summary>
        public DamageType? DamageTypeShared { get; }
        
        /// <summary>
        /// If true, the final damage this <see cref="Actor"/> would receive is reduced by <see cref="Amount"/>
        /// in <see cref="AmountShared"/>.
        /// </summary>
        public bool ReduceByTheSharedAmount { get; }

        /// <summary>
        /// For an interception each owner has their own of (<see cref="Behaviour.OwnerAllowed"/>): if true, the damage is
        /// reduced (and replaced) once however many owners' interceptions there are, and each of them shares its amount of
        /// the damage as it came in (half of 9 with two owners: 4 is left, each takes 5; decided for the Vessels'
        /// Absorbent Fields). If false, each looks at what the one before left.
        /// </summary>
        public bool ReduceOnceForAllOwners { get; }
    }
}