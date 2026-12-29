namespace LowAgeData
{
    public class Doodad : Entity
    { 
        public Doodad(
            DoodadId id,
            string displayName, 
            string description, 
            EffectId? onCollisionEffect = null,
            IList<IFilterItem>? collisionFilters = null,
            EffectId? periodicEffect = null,
            int? size = null,
            bool? canBeAttacked = null,
            bool? occupiesSpace = null,
            bool? statsCopiedFromSource = null,
            bool? alliesCanStack = null,
            bool? onlyOneCanExist = null) : base(id, displayName, description)
        {
            OnCollisionEffect = onCollisionEffect;
            CollisionFilters = collisionFilters ?? new List<IFilterItem>();
            PeriodicEffect = periodicEffect;
            Size = size ?? 1;
            CanBeAttacked = canBeAttacked ?? false;
            OccupiesSpace = occupiesSpace ?? false;
            StatsCopiedFromSource = statsCopiedFromSource ?? false;
            AlliesCanStack = alliesCanStack ?? false;
            OnlyOneCanExist = onlyOneCanExist ?? false;
        }

        public EffectId? OnCollisionEffect { get; }
        public IList<IFilterItem> CollisionFilters { get; }
        
        /// <summary>
        /// Executes effect as often as possible
        /// </summary>
        public EffectId? PeriodicEffect { get; }
        
        public int Size { get; }
        
        /// <summary>
        /// If true, this <see cref="Doodad"/> can be attacked. <see cref="StatType.Health"/> can be set indirectly
        /// through <see cref="Buff"/>s, or by using <see cref="StatsCopiedFromSource"/>, or <see cref="Tether"/>ing to
        /// another unit and having <see cref="Tether.SharedDamage"/> set to true (this list might change as data
        /// evolves).
        /// </summary>
        public bool CanBeAttacked { get; }
        
        /// <summary>
        /// If true, this <see cref="Doodad"/> imposes the same pathfinding rules as a <see cref="Unit"/>: no other
        /// <see cref="Actor"/> can end up on top of this <see cref="Doodad"/>, friendly <see cref="Unit"/>s can pass
        /// through but enemy <see cref="Unit"/>s cannot. 
        /// </summary>
        public bool OccupiesSpace { get; }
        
        /// <summary>
        /// If true, this <see cref="Doodad"/> receives a shadow copy of the stats (and attacks) that the
        /// <see cref="Location.Source"/> had at the point of <see cref="CreateEntity"/>. This is useful when
        /// further <see cref="Effect"/>s that this <see cref="Doodad"/> executes should be based on
        /// <see cref="Location.Source"/>'s stats (e.g. <see cref="DamageType.OverrideRanged"/>), or when a
        /// <see cref="Buff"/> changes them (e.g. its vision). Its <see cref="Size"/> stays its own.
        /// </summary>
        public bool StatsCopiedFromSource { get; }
        
        /// <summary>
        /// If true, any number of this <see cref="Doodad"/> type, from the same team and from others, can co-exist on the
        /// same <see cref="Tile"/> (unless <see cref="OnlyOneCanExist"/>). False by default: a team can have only one of
        /// this type on a <see cref="Tile"/>, but one from each team can co-exist there.
        /// <para>
        /// This and <see cref="OnlyOneCanExist"/> are only about <see cref="Doodad"/>s of the same type (decided).
        /// Different types never block each other, whatever either says (e.g. flames on goo). What occupies its
        /// <see cref="Tile"/>s (<see cref="OccupiesSpace"/>) may still not be placed where occupation is checked.
        /// </para>
        /// </summary>
        public bool AlliesCanStack { get; }
        
        /// <summary>
        /// If true, only one <see cref="Doodad"/> of this type can exist on the same <see cref="Tile"/> across all teams,
        /// whatever <see cref="AlliesCanStack"/> says (it is overridden). A <see cref="Doodad"/> of another type can
        /// still co-exist with it there. False by default.
        /// </summary>
        public bool OnlyOneCanExist { get; }
    }
}
