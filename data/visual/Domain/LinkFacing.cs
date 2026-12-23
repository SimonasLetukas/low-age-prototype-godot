namespace LowAgeVisualData;

/// <summary>How an entity at one end of a <see cref="Link"/> turns by where the other end is.</summary>
public enum LinkFacing
{
    /// <summary>It keeps facing where it last moved.</summary>
    Free,

    /// <summary>Its sprite faces the other end (as drawn, a sprite faces right).</summary>
    Towards,

    /// <summary>Its sprite faces away from the other end.</summary>
    Away
}
