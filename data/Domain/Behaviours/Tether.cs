namespace LowAgeData
{
    /// <summary>
    /// Used for <see cref="Entity"/> to be moved by the <see cref="Source"/> <see cref="Entity"/> (automatically
    /// removed if the <see cref="Source"/> is destroyed)
    /// </summary>
    public class Tether : Behaviour
    {
        public Tether(
            BehaviourId id,
            string displayName,
            string description,
            Location? source = null,
            bool? extendsSelection = null,
            bool? sharedDamage = null,
            int? maximumLeashRange = null,
            bool? calculatedForSourcePathfinding = null,
            Location? joining = null,
            AreaOfEffectSharing? sharesAreaOfEffect = null,
            EndsAt? endsAt = null) 
            : base(
                id, 
                displayName, 
                description, 
                endsAt ?? EndsAt.Death,
                Alignment.Neutral)
        {
            Source = source ?? Location.Inherited;
            ExtendsSelection = extendsSelection ?? false;
            SharedDamage = sharedDamage ?? false;
            MaximumLeashRange = maximumLeashRange ?? 1;
            CalculatedForSourcePathfinding = calculatedForSourcePathfinding ?? true;
            Joining = joining ?? Location.Self;
            SharesAreaOfEffect = sharesAreaOfEffect ?? AreaOfEffectSharing.Never;
        }

        public Location Source { get; }
        
        /// <summary>
        /// If true, selecting the tethered <see cref="Entity"/> will also select the <see cref="Source"/>
        /// <see cref="Entity"/>. False by default.
        /// </summary>
        public bool ExtendsSelection { get; }
        
        /// <summary>
        /// If true, any damage done to either tethered or source entity is also done to the other one, each taking it as
        /// if hit itself, the one hit first; along a chain of such tethers a hit reaches each actor once. A hit of an
        /// area is shared as <see cref="SharesAreaOfEffect"/> says. False by default.
        /// </summary>
        public bool SharedDamage { get; }
        
        /// <summary>
        /// How far the tethered <see cref="Entity"/> may be from the <see cref="Source"/>, counting a diagonal step as
        /// one (0: on its tiles). On a leash of 0, two entities that occupy space stand on the same tiles as one body.
        /// </summary>
        public int MaximumLeashRange { get; }
        
        /// <summary>
        /// If true, source entity, to which this tether is attached to, considers the attached entity for its
        /// pathfinding. True by default.
        /// </summary>
        public bool CalculatedForSourcePathfinding { get; }

        /// <summary>
        /// Which of the two comes within the leash, at once and spending nothing, when the tether starts farther apart
        /// than its <see cref="MaximumLeashRange"/>: <see cref="Location.Self"/> (the tethered entity, by default, as a
        /// follower comes to its source) or <see cref="Location.Source"/> (the source comes to it, onto the tethered
        /// entity's closest tiles, on their level). When the one coming can't stand there, the tether isn't applied.
        /// </summary>
        public Location Joining { get; }

        /// <summary>
        /// With <see cref="SharedDamage"/>, how a hit of an area (<see cref="Damage.AreaOfEffect"/>, a fall) and what an
        /// area leaves (<see cref="ApplyBehaviour.AreaOfEffect"/>) are shared: <see cref="AreaOfEffectSharing.Never"/>
        /// by default.
        /// </summary>
        public AreaOfEffectSharing SharesAreaOfEffect { get; }
    }
}
