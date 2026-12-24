namespace LowAgeCore;

/// <summary>
/// Where a push would take an entity, and what it would carry along: the other members of its body and what the body
/// drags, each with its tiles at every step (see <see cref="IEffectHost.PlanPush"/>, <see cref="Movement.Carried"/>).
/// </summary>
public sealed record PushPlan(MultipurposePathfinding.PushPath Path,
    IReadOnlyList<(Entity Entity, IReadOnlyList<Tile> Tiles)> Carried);
