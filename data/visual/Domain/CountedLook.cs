namespace LowAgeVisualData;

/// <summary>
/// A look a behaviour gives its entity from a count of the behaviour up (its stacks, an ammunition's amount), until
/// another starts at a higher count (see <see cref="BehaviourVisual.EntityLooksByCount"/>).
/// </summary>
/// <param name="FromCount">The lowest count of the behaviour with this look.</param>
/// <param name="Look">The look, seen from its entity's front side.</param>
/// <param name="BackSide">
/// <see cref="Look"/> rotated to its back side (as <see cref="EntityVisual.BackSide"/>), the front one when not given.
/// </param>
public sealed record CountedLook(int FromCount, Look Look, Look? BackSide = null);
