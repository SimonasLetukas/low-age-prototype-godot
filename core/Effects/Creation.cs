using LowAgeCommon;

namespace LowAgeCore;

/// <summary>What a creation would put on the map (<see cref="CreateEntity.Planned"/>): the entity's kind and its area.</summary>
/// <param name="IsOnHighGround">The level of the area.</param>
/// <param name="For">Whose entity it would be.</param>
/// <param name="By">Who would create it, if an entity does: whose size and stats a doodad may copy.</param>
public sealed record Creation(Data.Entity Blueprint, Area Area, bool IsOnHighGround, Player For, Entity? By);
