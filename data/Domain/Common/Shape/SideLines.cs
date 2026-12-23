namespace LowAgeData
{
    /// <summary>
    /// <see cref="IShape"/> of the four <see cref="Line"/>s out of an <see cref="Entity"/>'s sides: along each side, as
    /// wide as that side, without the corners between them. So it follows the <see cref="Entity"/>'s size (e.g. the
    /// tiles next to each side of a 2×2 or a 3×3 with a <see cref="Length"/> of 1).
    /// </summary>
    public class SideLines : IShape
    {
        public SideLines(int length, int? ignoreLength = null)
        {
            Length = length;
            IgnoreLength = ignoreLength ?? -1;
        }

        /// <summary>
        /// Length of each line, as <see cref="Line.Length"/>.
        /// </summary>
        public int Length { get; }

        /// <summary>
        /// As <see cref="Line.IgnoreLength"/>: -1 to not ignore anything (default value, the inside of the
        /// <see cref="Entity"/> included), 0 to ignore the inside of the <see cref="Entity"/>, 1 and above to ignore
        /// tiles outside of it too.
        /// </summary>
        public int IgnoreLength { get; }
    }
}
