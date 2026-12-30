namespace LowAgeCore;

/// <summary>
/// Options of how a game's rules are played. A session's options are the starting player's, sent to every peer with
/// <see cref="InitializationCompletedEvent"/> (see <see cref="GameOptionsInUse"/>).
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

    /// <summary>
    /// What every player's faction starts with (see <see cref="Data.Faction.GetStartingSetup"/>; none: the faction's
    /// first setup).
    /// </summary>
    StartingSetupId? StartingSetup { get; }
}

/// <summary>
/// Fixed game options (defaults: no same team combat, random initiative ties, line of sight, no research,
/// the factions' first starting setup).
/// </summary>
public sealed record GameOptions(
    bool AllowSameTeamCombat = false,
    bool DeterministicInitiative = false,
    bool UseLineOfSight = true,
    bool ResearchEnabled = false,
    StartingSetupId? StartingSetup = null) : IGameOptions;

/// <summary>
/// The options a game is played with: the peer's own until the session's arrive with
/// <see cref="InitializationCompletedEvent"/>, then the session's, the same on every peer. Games saved before the
/// session's options were sent keep the peer's own.
/// </summary>
public sealed class GameOptionsInUse(IGameOptions initial) : IGameOptions
{
    private IGameOptions _current = initial;

    public void UseSessionOptions(IGameOptions options) => _current = options;

    public bool AllowSameTeamCombat => _current.AllowSameTeamCombat;
    public bool DeterministicInitiative => _current.DeterministicInitiative;
    public bool UseLineOfSight => _current.UseLineOfSight;
    public bool ResearchEnabled => _current.ResearchEnabled;
    public StartingSetupId? StartingSetup => _current.StartingSetup;
}
