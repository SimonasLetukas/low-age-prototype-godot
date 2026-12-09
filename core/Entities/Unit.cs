using System;
using LowAgeCommon;

namespace LowAgeCore;

/// <summary>
/// Actor that can move; square, sized by its blueprint.
/// </summary>
public class Unit : Actor, IClassFromBlueprint<Data.Unit>
{
    public new Data.Unit Blueprint { get; }

    /// <summary>
    /// Whether the unit stands on high ground (on top of a structure providing it).
    /// </summary>
    public bool IsOnHighGround { get; set; }

    public Unit(Data.Unit blueprint, Player player, Guid instanceId) : base(blueprint, player, instanceId)
    {
        Blueprint = blueprint;
        Size = Vector2Int.One * blueprint.Size;
    }
}
