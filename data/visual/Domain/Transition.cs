namespace LowAgeVisualData;

/// <summary>How a look changes from one state to the next, e.g. when it appears, resizes or disappears.</summary>
/// <param name="Kind">What changes on the screen.</param>
/// <param name="Steps">
/// How long it takes, in animation steps: one step is as long as a unit takes to move one tile, which the animation
/// speed setting decides.
/// </param>
/// <param name="Easing">How its speed changes while it plays.</param>
public sealed record Transition(TransitionKind Kind, float Steps = 1, TransitionEasing Easing = TransitionEasing.InOut);
