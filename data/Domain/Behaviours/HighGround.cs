using LowAgeCommon;

namespace LowAgeData
{
    /// <summary>
    /// Can be added to an <see cref="Actor"/> to make part of its size host high ground for other <see cref="Unit"/>s
    /// to navigate through. Pathfinding wise, the high ground tiles only connect to other adjacent high ground tiles
    /// or tiles marked as <see cref="Ascendable"/>.
    /// </summary>
    public class HighGround : Behaviour
    {
        public HighGround(
            BehaviourId id,
            string displayName, 
            string description,
            IList<Area> highGroundAreas,
            IList<EffectId>? onCollisionSearchEffects = null) 
            : base(
                id, 
                displayName, 
                description, 
                EndsAt.Death,
                Alignment.Neutral)
        {
            HighGroundAreas = highGroundAreas.Count == 0
                ? throw new ArgumentOutOfRangeException(nameof(highGroundAreas), 
                    $"Must contain at least one {nameof(highGroundAreas)} element")
                : highGroundAreas;
            OnCollisionSearchEffects = onCollisionSearchEffects ?? new List<EffectId>
            {
                EffectId.Shared.HighGroundSearch
            };
        }
        
        /// <summary>
        /// Specifies the areas inside the <see cref="Actor"/>'s size to become high ground. Multiple
        /// <see cref="HighGroundAreas"/> can intersect on the same tile.
        /// </summary>
        public IList<Area> HighGroundAreas { get; }
        
        /// <summary>
        /// The searches run from the high ground's owner for the units on it (by default
        /// <see cref="EffectId.Shared.HighGroundSearch"/>: all units gain +1 Ranged Distance). Each must be a
        /// <see cref="Search"/> (a content check refuses other effects): its shape, height and filters say who is on the
        /// high ground, its trigger flags when what it applies comes (<see cref="SearchTriggerFlag.AppliedOnEnter"/>) and
        /// goes (<see cref="SearchTriggerFlag.RemovedOnExit"/>); its own effects can be any.
        /// </summary>
        public IList<EffectId> OnCollisionSearchEffects { get; }
    }
}