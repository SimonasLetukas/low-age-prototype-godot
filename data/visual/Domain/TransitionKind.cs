namespace LowAgeVisualData;

/// <summary>What a <see cref="Transition"/> changes on the screen.</summary>
public enum TransitionKind
{
    /// <summary>The look changes at once.</summary>
    None,

    /// <summary>What comes or goes fades in or out.</summary>
    Fade,

    /// <summary>The look grows or shrinks around its centre.</summary>
    Scale,

    /// <summary>What comes or goes is revealed or hidden from the centre outward (or inward).</summary>
    RadialReveal
}
