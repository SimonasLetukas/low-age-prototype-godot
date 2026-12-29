namespace LowAgeData
{
    /// <summary>
    /// <see cref="Behaviour"/> that provides a <see cref="Mask"/> in a certain <see cref="IShape"/> around its owner,
    /// for its owner's side, for as long as it lasts: it creates the mask, or passes on one it stands on
    /// (<see cref="Relays"/>).
    /// </summary>
    public class MaskProvider : Behaviour
    {
        public MaskProvider(
            BehaviourId id,
            string displayName, 
            string description,
            MaskId maskCreated,
            IShape maskShape,
            bool relays = false,
            EndsAt? endsAt = null,
            bool? ownerAllowed = null,
            bool? hasSameInstanceForAllOwners = null) 
            : base(
                id, 
                displayName,
                description, 
                endsAt ?? EndsAt.Death,
                Alignment.Neutral,
                ownerAllowed: ownerAllowed, 
                hasSameInstanceForAllOwners: hasSameInstanceForAllOwners)
        {
            MaskCreated = maskCreated;
            MaskShape = maskShape;
            Relays = relays;
        }
        
        /// <summary>
        /// Specifies what kind of <see cref="Mask"/> is provided by this <see cref="MaskProvider"/>.
        /// </summary>
        public MaskId MaskCreated { get; }
        
        /// <summary>
        /// The <see cref="IShape"/> and size of the <see cref="Mask"/> provided.
        /// </summary>
        public IShape MaskShape { get; }

        /// <summary>
        /// Whether it passes the <see cref="Mask"/> on instead of creating it: it provides only while at least one tile
        /// of its owner has the mask of its side from another provider, through any chain of relays that starts at one
        /// creating the mask (decided). Cut off, it provides nothing at once, with everything that hung on it; relays
        /// in reach of one another never keep one another going. False by default.
        /// </summary>
        public bool Relays { get; }
    }
}