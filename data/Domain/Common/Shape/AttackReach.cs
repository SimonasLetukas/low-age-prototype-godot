namespace LowAgeData
{
    /// <summary>
    /// <see cref="IShape"/> of the tiles its owner's attack of the <see cref="AttackType"/> reaches, at their levels,
    /// as that attack would (with its modifications): a melee one along the paths its team can pass (so nothing on
    /// high ground from below without a path up, both levels from a path's step), a ranged one within its distances.
    /// An option of a <see cref="Build.PlacementArea"/> or a <see cref="Target.TargetArea"/> (decided: the Engineer
    /// works on what its crowbar reaches); a content check refuses it anywhere else (a search's shape, a leash area, a
    /// mask's shape, a build into its own walkable tiles) and on an owner without that attack.
    /// </summary>
    public class AttackReach : IShape
    {
        public AttackReach(AttackType attackType)
        {
            AttackType = attackType;
        }

        /// <summary>
        /// The attack whose reach it is.
        /// </summary>
        public AttackType AttackType { get; }
    }
}
