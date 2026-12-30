namespace LowAgeData
{
    /// <summary>
    /// What a <see cref="Faction"/> starts a game with. A game is played with one setup, the same for every player
    /// (a gameplay option).
    /// </summary>
    public class StartingSetup
    {
        public StartingSetup(
            StartingSetupId id,
            string displayName,
            string description,
            IList<EntityId> entities,
            IList<Payment>? bonusResources = null)
        {
            Id = id;
            DisplayName = displayName;
            Description = description;
            Entities = entities;
            BonusResources = bonusResources ?? new List<Payment>();
        }

        public StartingSetupId Id { get; }
        public string DisplayName { get; }
        public string Description { get; }

        /// <summary>
        /// List of <see cref="Entity"/> to be spawned on game start, in sequential order (could be relevant if
        /// <see cref="Unit"/> has to be spawned on top of a <see cref="Structure"/>). The starting
        /// <see cref="Entity"/> is placed on the starting map location, using the <see cref="Structure.CenterPoint"/>
        /// property, if available, otherwise keeping top-left discrete center position. The starting
        /// <see cref="Entity"/> is also rotated to face as many enemies as possible.
        /// </summary>
        public IList<EntityId> Entities { get; }

        /// <summary>
        /// <see cref="Resource"/> added on game start to the default starting <see cref="Resource"/>s.
        /// Limits are ignored.
        /// </summary>
        public IList<Payment> BonusResources { get; }
    }
}
