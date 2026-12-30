namespace LowAgeVisualData;

/// <summary>
/// An entity drawn as the entity that created it was shown at that moment (its sprite, side and facing), e.g. a ghostly
/// copy of a unit.
/// </summary>
/// <param name="Image">The image standing for it where a plain image is needed.</param>
/// <param name="Opacity">How opaque it is drawn: 1 fully, towards 0 more and more see-through.</param>
/// <param name="Appear">How it appears (a <see cref="TransitionKind.Fade"/>); at once when not given.</param>
/// <param name="Disappear">How it goes (a <see cref="TransitionKind.Fade"/>); at once when not given.</param>
public sealed record Likeness(string Image, float Opacity = 1, Transition? Appear = null, Transition? Disappear = null)
    : Look(Image);
