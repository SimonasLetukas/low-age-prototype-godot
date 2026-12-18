namespace LowAgeData
{
    public class Unit : Actor
    {
        public Unit(
            UnitId id, 
            string displayName, 
            string description, 
            IList<Stat> statistics, 
            FactionId originalFaction, 
            IList<ActorAttribute> actorAttributes, 
            IList<AbilityId> abilities,
            int? size = null) : base(
            id, 
            displayName, 
            description, 
            statistics, 
            originalFaction, 
            actorAttributes, 
            abilities)
        {
            Size = size ?? 1;
        }

        public int Size { get; }
    }
}
