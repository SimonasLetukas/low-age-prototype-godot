namespace LowAgeCore;

/// <summary>
/// Options of how a game's rules are played (chosen per peer before or during the game).
/// </summary>
public interface IGameOptions
{
    /// <summary>Entities of the same team can attack (and be targeted by) each other.</summary>
    bool AllowSameTeamCombat { get; }

    /// <summary>Initiative ties are broken by a fixed order instead of randomly.</summary>
    bool DeterministicInitiative { get; }

    /// <summary>Vision is blocked by mountains, missing tiles and high ground.</summary>
    bool UseLineOfSight { get; }

    /// <summary>Research is played: what needs research cannot be chosen yet.</summary>
    bool ResearchEnabled { get; }
}

/// <summary>
/// Fixed game options (defaults: no same team combat, random initiative ties, line of sight, no research).
/// </summary>
public sealed record GameOptions(
    bool AllowSameTeamCombat = false,
    bool DeterministicInitiative = false,
    bool UseLineOfSight = true,
    bool ResearchEnabled = false) : IGameOptions;
