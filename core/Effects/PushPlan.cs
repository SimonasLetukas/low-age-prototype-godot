namespace LowAgeCore;

/// <summary>Where a push would take an entity, and what it would drag along (see <see cref="IEffectHost.PlanPush"/>).</summary>
public sealed record PushPlan(MultipurposePathfinding.PushPath Path, Entity? Dragged);
