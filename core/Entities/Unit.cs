using System;
using LowAgeCommon;

namespace LowAgeCore;

/// <summary>
/// Actor that can move; square, sized by its blueprint.
/// </summary>
public class Unit : Actor, IClassFromBlueprint<Data.Unit>
{
    public new Data.Unit Blueprint { get; }

    public Unit(Data.Unit blueprint, Player player, Guid instanceId) : base(blueprint, player, instanceId)
    {
        Blueprint = blueprint;
        Size = Vector2Int.One * blueprint.Size;
    }
}
