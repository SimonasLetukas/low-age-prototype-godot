namespace LowAgeData
{
    /// <summary>
    /// <see cref="Condition"/> on a specific <see cref="Mask"/> of the side judged (of who places an entity, of a
    /// trigger's owner, of who uses an effect; allies share theirs): <see cref="ConditionFlag.Exists"/> when at least
    /// one tile of the targets has it (decided: one tile is enough), <see cref="ConditionFlag.DoesNotExist"/> when none
    /// has.
    /// </summary>
    public class MaskCondition : Condition
    {
        public MaskCondition(
            ConditionFlag conditionFlag,
            MaskId conditionedMask) : base(conditionFlag)
        {
            ConditionedMask = conditionedMask;
        }
        
        /// <summary>
        /// Used to check for a specific <see cref="Mask"/>
        /// </summary>
        public MaskId ConditionedMask { get; }
    }
}