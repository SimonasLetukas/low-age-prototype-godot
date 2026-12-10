using System;
using System.Runtime.CompilerServices;

/// <summary>
/// The engine views of core objects: the node of a core entity and the tile instance of a core tile. Registered when
/// the views are created; kept as long as the core object lives (also while the entity is being destroyed).
/// </summary>
public static class CoreViews
{
    private static readonly ConditionalWeakTable<Core.Entity, EntityNode> EntityNodes = new();
    private static readonly ConditionalWeakTable<Core.Tile, Tiles.TileInstance> TileInstances = new();
    private static readonly ConditionalWeakTable<Core.Ability, IAbilityNode> AbilityNodes = new();

    public static void Register(Core.Entity entity, EntityNode node) => EntityNodes.AddOrUpdate(entity, node);

    public static void Register(Core.Tile tile, Tiles.TileInstance instance) => TileInstances.AddOrUpdate(tile, instance);

    public static void Register(Core.Ability ability, IAbilityNode node) => AbilityNodes.AddOrUpdate(ability, node);

    public static IAbilityNode ToNode(this Core.Ability ability) => AbilityNodes.TryGetValue(ability, out var node)
        ? node
        : throw new InvalidOperationException($"No view registered for ability '{ability.Blueprint.Id}'.");

    public static EntityNode ToNode(this Core.Entity entity) => EntityNodes.TryGetValue(entity, out var node)
        ? node
        : throw new InvalidOperationException($"No node for {entity}.");

    public static Tiles.TileInstance ToNode(this Core.Tile tile) => TileInstances.TryGetValue(tile, out var instance)
        ? instance
        : throw new InvalidOperationException($"No tile instance for {tile}.");

    public static ITargetable ToNode(this ITarget target) => target switch
    {
        Core.Entity entity => entity.ToNode(),
        Core.Tile tile => tile.ToNode(),
        _ => throw new ArgumentOutOfRangeException(nameof(target), target, "Unknown target type.")
    };
}
