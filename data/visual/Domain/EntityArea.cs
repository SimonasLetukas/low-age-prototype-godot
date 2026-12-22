namespace LowAgeVisualData;

/// <summary>The area an entity of the rules data covers when it is placed at the preview's centre.</summary>
/// <param name="Entity">The entity.</param>
/// <param name="With">A behaviour whose size changes apply to the entity, e.g. a doodad's growth.</param>
public sealed record EntityArea(EntityId Entity, BehaviourId? With = null) : PreviewArea;
