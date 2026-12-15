using System;
using System.Collections.Generic;

/// <summary>
/// Services and shared state of one game, created by <see cref="GameNode"/> when the game scene enters the tree and dropped
/// with it — nothing leaks from one game into the next.
/// Rule code receives it explicitly: entities from <see cref="Entities"/> when created, abilities and behaviours from
/// their owner entity, effect chains from whoever starts them. UI looks it up from the scene tree with
/// <see cref="NodeExtensions.GetGameContext"/> (engine-side, so this class stays free of node lookups). See
/// docs/claude/architecture.md (core refactor, step 2b).
/// Client-only services are unavailable on the server (which only coordinates and never runs the rules).
/// </summary>
public sealed class GameContext
{
    public required IGameSession Session { get; init; }
    public required IResourceService Resources { get; init; }
    public required IResearchService Research { get; init; }

    /// <summary>
    /// The game's core entities (filled by <see cref="Entities"/> on the client, in step with its nodes); the core
    /// <see cref="Core.Game"/>'s.
    /// </summary>
    public EntityRegistry EntityRegistry { get; init; } = new();

    /// <summary>The core game (its state and rules, from this peer's perspective).</summary>
    public Core.Game Game
    {
        get => _game ?? throw new InvalidOperationException($"{nameof(GameContext)} has no core game.");
        init => _game = value;
    }

    private readonly Core.Game? _game;

    /// <summary>
    /// What core effect chains of this game need (the core game's, available once the map exists).
    /// </summary>
    public EffectContext Effects => Game.Effects;

    /// <summary>
    /// The game's core turn flow: turn and phase, the initiative queue and their notifications.
    /// </summary>
    public required TurnFlow<Core.Actor> TurnFlow { get; init; }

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
    public Dictionary<Core.Passive, HashSet<Core.Entity>> TrackedEntitiesByPassiveAbility => Game.TrackedEntitiesByPassive;

    private readonly ITurnQueries? _turns;
    private readonly IEntityQueries? _entities;
    private readonly IMapQueries? _map;

    private static InvalidOperationException ClientOnly(string service) => new(
        $"{nameof(GameContext)}.{service} is only available in a client game (the server does not run the rules).");
}
