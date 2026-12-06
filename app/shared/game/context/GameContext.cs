using System;
using System.Collections.Generic;
using Godot;

/// <summary>
/// Services and shared state of one game, created by <see cref="Game"/> when the game scene enters the tree and dropped
/// with it — nothing leaks from one game into the next.
/// Rule code receives it explicitly: entities from <see cref="Entities"/> when created, abilities and behaviours from
/// their owner entity, effect chains from whoever starts them. UI uses <see cref="Of"/>. See
/// docs/claude/architecture.md (core refactor, step 2b).
/// Client-only services are unavailable on the server (which only coordinates and never runs the rules).
/// </summary>
public sealed class GameContext
{
    public required IGameSession Session { get; init; }
    public required IResourceQueries Resources { get; init; }
    public required IResearchQueries Research { get; init; }

    public ITurnQueries Turns
    {
        get => _turns ?? throw ClientOnly(nameof(Turns));
        init => _turns = value;
    }

    public IEntityQueries Entities
    {
        get => _entities ?? throw ClientOnly(nameof(Entities));
        init => _entities = value;
    }

    public IMapQueries Map
    {
        get => _map ?? throw ClientOnly(nameof(Map));
        init => _map = value;
    }

    /// <summary>
    /// Entities currently affected by each passive ability's periodic search (to avoid removing effects that another
    /// passive also applies).
    /// </summary>
    public Dictionary<PassiveNode, HashSet<EntityNode>> TrackedEntitiesByPassiveAbility { get; } = [];

    /// <summary>
    /// Context of the game that <paramref name="node"/> belongs to (nearest <see cref="Game"/> ancestor). Only for
    /// presentation code (UI) living inside the game scene; rule code receives the context explicitly.
    /// </summary>
    public static GameContext Of(Node node)
    {
        for (var current = node; current is not null; current = current.GetParent())
        {
            if (current is Game game)
                return game.Context;
        }

        throw new InvalidOperationException($"'{node.Name}' is not part of a game scene.");
    }

    private readonly ITurnQueries? _turns;
    private readonly IEntityQueries? _entities;
    private readonly IMapQueries? _map;

    private static InvalidOperationException ClientOnly(string service) => new(
        $"{nameof(GameContext)}.{service} is only available in a client game (the server does not run the rules).");
}
