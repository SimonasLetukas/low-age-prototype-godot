using LowAgeCommon;

namespace LowAgeVisualData;

/// <summary>An entity drawn as one image standing on the map, optionally animated in a loop of frames.</summary>
/// <param name="Image">
/// The image drawn: with several <see cref="Frames"/>, the frames side by side, each as wide as the image's width
/// divided by their count.
/// </param>
/// <param name="Anchor">
/// The pixel of the image (of a frame, when it has several; counted from its top-left) which stands in the centre of the
/// area the entity covers.
/// </param>
/// <param name="Frames">How many frames the image has; with more than one, they loop while the entity is shown.</param>
/// <param name="FrameSeconds">How long each frame shows, in seconds (whatever the animation speed setting).</param>
/// <param name="Opacity">How opaque it is drawn: 1 fully, towards 0 more and more see-through.</param>
/// <param name="Appear">
/// For an entity's look: how it appears when its entity is created (a <see cref="TransitionKind.Fade"/>); at once when
/// not given.
/// </param>
/// <param name="Disappear">
/// For an entity's look: how it goes when its entity is destroyed (a <see cref="TransitionKind.Fade"/>); at once when
/// not given.
/// </param>
/// <param name="OnTop">
/// For an entity's look: whether it is drawn in front of every entity, so nothing standing on its tiles hides it.
/// </param>
public sealed record Sprite(string Image, Vector2Int Anchor, int Frames = 1, float FrameSeconds = 0.15f,
    float Opacity = 1, Transition? Appear = null, Transition? Disappear = null, bool OnTop = false) : Look(Image);
