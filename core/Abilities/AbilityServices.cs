namespace LowAgeCore;

/// <summary>
/// What an actor's abilities need from their game: resources, research, the current phase and the effect context
/// (available once the map exists).
/// </summary>
public sealed class AbilityServices
{
    public required IResourceService Resources { get; init; }
    public required IResearchService Research { get; init; }
    public required Func<TurnPhase> CurrentPhase { get; init; }
    public required Func<EffectContext> Effects { get; init; }

    /// <summary>The player of this game's perspective (none for a game without one).</summary>
    public required Func<Player?> Perspective { get; init; }

    /// <summary>Whether a saved game is being replayed.</summary>
    public required Func<bool> LoadingSavedGame { get; init; }

    /// <summary>
    /// Entities currently affected by each passive's periodic search, in this game (so passives of the same kind do
    /// not remove each other's effects).
    /// </summary>
    public required IDictionary<Passive, HashSet<Entity>> TrackedEntitiesByPassive { get; init; }

    /// <summary>
    /// What the abilities listen to and request through once attached to the game (<see cref="Ability.Attach"/>).
    /// </summary>
    public GameNotifications? Notifications { get; init; }

    /// <summary>The game's map, once it is created (none before, or for abilities outside a game).</summary>
    public Func<GameMap?> Map { get; init; } = () => null;

    /// <summary>How the rules are played.</summary>
    public IGameOptions Options { get; init; } = new GameOptions();
}
