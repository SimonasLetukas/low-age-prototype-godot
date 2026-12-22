namespace LowAgeVisualData;

/// <summary>A sprite a <see cref="Mark"/> draws with its entity, e.g. drops on a unit.</summary>
/// <param name="Sprite">The sprite, anchored like the entity's own (see <see cref="Sprite.Anchor"/>).</param>
/// <param name="Below">Whether it is drawn below the entity's sprite instead of above it.</param>
public sealed record MarkOverlay(Sprite Sprite, bool Below = false);
