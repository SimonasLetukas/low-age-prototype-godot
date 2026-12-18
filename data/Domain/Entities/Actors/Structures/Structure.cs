using LowAgeCommon;

namespace LowAgeData
{
    public class Structure : Actor
    {
        public Structure(
            StructureId id,
            string displayName,
            string description,
            IList<Stat> statistics,
            FactionId originalFaction,
            IList<ActorAttribute> actorAttributes,
            IList<AbilityId> abilities,
            Vector2Int? size = null,
            Vector2Int? centerPoint = null,
            bool? destructible = null,
            IList<Area>? walkableAreas = null) 
            : base(
                id, 
                displayName, 
                description, 
                statistics, 
                originalFaction, 
                actorAttributes, 
                abilities)
        {
            Size = size ?? new Vector2Int(1, 1);
            CenterPoint = centerPoint ?? (Size.Equals(new Vector2Int(1, 1))
                ? new Vector2Int(0, 0)
                : new Vector2Int(Size.X / 2, Size.Y / 2));
            Destructible = destructible ?? true;
            WalkableAreas = walkableAreas ?? new List<Area>
            {
                new Area(new Vector2Int(0, 0))
            };
        }
        
        /// <summary>
        /// Width and height of the <see cref="Structure"/>. Starts from 1.
        /// </summary>
        public Vector2Int Size { get; }

        /// <summary>
        /// Coordinates of the center point, used for rotating and placing purposes. Starts from 0. 
        /// </summary>
        public Vector2Int CenterPoint { get; }

        /// <summary>
        /// If true, this <see cref="Structure"/> can be targeted and attacked, shows health and other statistics. 
        /// </summary>
        public bool Destructible { get; }

        /// <summary>
        /// Specifies which part of the <see cref="Structure"/>'s <see cref="Area"/> is walkable at ground level. This
        /// is usually used to reserve space in which units can be created but other buildings cannot be placed. 
        /// </summary>
        public IList<Area> WalkableAreas { get; }
    }
}