namespace LowAgeVisualData;

/// <summary>How the speed of a <see cref="Transition"/> changes while it plays.</summary>
public enum TransitionEasing
{
    /// <summary>The same speed throughout.</summary>
    Linear,

    /// <summary>Slow at first.</summary>
    In,

    /// <summary>Slow at the end.</summary>
    Out,

    /// <summary>Slow at first and at the end.</summary>
    InOut
}
