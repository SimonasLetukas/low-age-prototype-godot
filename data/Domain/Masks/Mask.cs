namespace LowAgeData
{
    /// <summary>
    /// <see cref="Mask"/> is a bridge between logic components and an area in which they should be applied. It can
    /// be used to create areas in which certain triggers need to happen. <see cref="MaskProvider"/> provides the
    /// <see cref="Mask"/>, while <see cref="MaskCondition"/> applies logic.
    /// 
    /// More specifically, it is used for Power field in which some entities generate the Power, while other entities
    /// require it to function, otherwise the abilities are disabled, etc.
    ///
    /// Each side has its own: a <see cref="Mask"/> is shared by allies and means nothing to enemies (decided).
    /// </summary>
    public class Mask
    {
        public Mask(
            MaskId id,
            IList<EffectId>? maskBehaviours = null)
        {
            Id = id;
            MaskBehaviours = maskBehaviours ?? new List<EffectId>();
        }
        
        public MaskId Id { get; }
        
        /// <summary>
        /// Applied or removed for each <see cref="Entity"/> entering or exiting the <see cref="Mask"/>. Not
        /// implemented: refused by a content check.
        /// </summary>
        public IList<EffectId> MaskBehaviours { get; }
    }
}