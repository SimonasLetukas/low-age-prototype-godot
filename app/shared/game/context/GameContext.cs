using System;
using System.Collections.Generic;

/// <summary>
/// Services and shared state of one game, created by <see cref="Game"/> when the game scene is ready and dropped when
/// it exits — nothing leaks from one game into the next. Replaces the service location in
/// <see cref="GlobalRegistry"/> (which currently forwards to <see cref="GlobalRegistry.Context"/>); rule code should
/// gradually receive this context explicitly instead. See docs/claude/architecture.md (core refactor, step 2b).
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

    private readonly ITurnQueries? _turns;
    private readonly IEntityQueries? _entities;
    private readonly IMapQueries? _map;

    private static InvalidOperationException ClientOnly(string service) => new(
        $"{nameof(GameContext)}.{service} is only available in a client game (the server does not run the rules).");
}
