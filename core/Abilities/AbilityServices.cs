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
}
