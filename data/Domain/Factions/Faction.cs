namespace LowAgeData
{
    public class Faction
    {
        public Faction(
            FactionId id, 
            string displayName, 
            string description,
            IList<ResourceId> availableResources,
            IList<StartingSetup> startingSetups)
        {
            Id = id;
            DisplayName = displayName;
            Description = description;
            AvailableResources = availableResources;
            StartingSetups = startingSetups;
        }

        public FactionId Id { get; }
        public string DisplayName { get; }
        public string Description { get; }
        
        /// <summary>
        /// List of <see cref="Resource"/>s to be kept track of for this <see cref="Faction"/>.
        /// </summary>
        public IList<ResourceId> AvailableResources { get; }
        
        /// <summary>
        /// The setups a game can start with; the first one is played unless the game's options choose another.
        /// Every <see cref="Faction"/> has the same ones, by id.
        /// </summary>
        public IList<StartingSetup> StartingSetups { get; }

        /// <summary>
        /// The setup with the id; the first one if there is no id, or the <see cref="Faction"/> has none with it.
        /// </summary>
        public StartingSetup GetStartingSetup(StartingSetupId? id)
            => StartingSetups.FirstOrDefault(setup => setup.Id.Equals(id)) ?? StartingSetups.First();
    }
}