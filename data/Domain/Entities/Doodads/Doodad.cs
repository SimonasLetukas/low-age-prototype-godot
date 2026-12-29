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
            bool? onlyOneCanExist = null,
            bool? otherKindsCanStack = null) : base(id, displayName, description)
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
            OtherKindsCanStack = otherKindsCanStack ?? false;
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
        /// If true, multiple <see cref="Doodad"/>s from the same team can co-exist on the same <see cref="Tile"/>.
        /// By default, allies cannot stack <see cref="Doodad"/>s, but <see cref="Doodad"/>s from different teams
        /// can co-exist.
        /// </summary>
        public bool AlliesCanStack { get; }
        
        /// <summary>
        /// If true, only one <see cref="Doodad"/> can exist on the same <see cref="Tile"/> across any number of
        /// teams and <see cref="AlliesCanStack"/> input is overriden. 
        /// </summary>
        public bool OnlyOneCanExist { get; }
        
        /// <summary>
        /// If true, this <see cref="Doodad"/> and any other kind of <see cref="Doodad"/> can co-exist on the same
        /// <see cref="Tile"/>, whatever either says (e.g. a mark on a tile, which takes no room there). Those of its own
        /// kind still go by <see cref="AlliesCanStack"/> and <see cref="OnlyOneCanExist"/>. False by default.
        /// </summary>
        public bool OtherKindsCanStack { get; }
    }
}
