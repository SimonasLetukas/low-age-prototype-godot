using Godot;
using LowAgeVisualData;

/// <summary>How a look's <see cref="Transition"/> plays as a tween: its length and its easing.</summary>
public static class TransitionTweens
{
    /// <summary>How long it plays (none: it doesn't, the change is at once).</summary>
    public static double Seconds(Transition? transition) => transition is null || transition.Kind is TransitionKind.None
        ? 0
        : transition.Steps * Config.Instance.AnimationStepSeconds;

    /// <summary>Plays the tweener with the transition's easing.</summary>
    public static void Ease(MethodTweener tweener, Transition transition) => tweener
        .SetTrans(transition.Easing is TransitionEasing.Linear ? Tween.TransitionType.Linear : Tween.TransitionType.Quad)
        .SetEase(transition.Easing switch
        {
            TransitionEasing.In => Tween.EaseType.In,
            TransitionEasing.Out => Tween.EaseType.Out,
            _ => Tween.EaseType.InOut
        });
}
