namespace LowAgeData
{
    public class CombatStat : Stat
    {
        public CombatStat(
            int maxAmount, 
            bool hasCurrent, 
            StatType combatType, 
            bool? allowsOverflow = null,
            int? minAmount = null) 
            : base(maxAmount, hasCurrent, allowsOverflow)
        {
            CombatType = combatType;
            MinAmount = minAmount ?? 0;
        }

        public StatType CombatType { get; }

        /// <summary>
        /// Neither the maximum nor the current amount goes below it, however much is subtracted. 0 by default, and for a
        /// copy of the stat on another entity (<see cref="Doodad.StatsCopiedFromSource"/>).
        /// </summary>
        public int MinAmount { get; }
    }
}
