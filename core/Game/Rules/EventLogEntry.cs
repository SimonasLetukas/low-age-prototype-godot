using LowAgeCommon;

namespace LowAgeCore;

/// <summary>
/// One happening of the game as the perspective's player saw it (<see cref="EventLog"/>): a short line, details for
/// hovering, and who and what it was about.
/// </summary>
public sealed record EventLogEntry
{
    public enum Kinds
    {
        PhaseStarted,
        Moved,
        Attacked,
        Damaged,
        Healed,
        Placed,
        Completed,
        Destroyed,
        Departed,
        AbilityUsed,
        BehaviourApplied,
        BehaviourEnded,
        ResearchGained,
        ResourceNegative,
        PlayerDefeated
    }

    public required Kinds Kind { get; init; }
    public required int Turn { get; init; }
    public required TurnPhase Phase { get; init; }

    /// <summary>As brief as possible, e.g. "Horrior attacked Leader (8 damage)".</summary>
    public required string Brief { get; set; }

    /// <summary>Everything else known about it, line by line.</summary>
    public required string Details { get; set; }

    /// <summary>
    /// The player whose entity or decision did it (none: nobody's in particular, e.g. a phase starting).
    /// </summary>
    public Player? Player { get; init; }

    /// <summary>The entities it was about, the one that did it first; may have left the game since.</summary>
    public IList<Entity> Entities { get; init; } = [];

    /// <summary>Where it happened, when it happened somewhere the player saw.</summary>
    public Vector2Int? Position { get; init; }

    /// <summary>
    /// The perspective's player did it themselves right now (a move, an attack, an ability used in their action, a
    /// placement they planned): they need no reminder of it.
    /// </summary>
    public bool Commanded { get; init; }

    /// <summary>
    /// A detail the entity's own panel shows anyway: a behaviour coming or going, unless another player put it on the
    /// perspective's entity. Or an entity gone with its player's defeat, which is told itself.
    /// </summary>
    public bool Minor { get; init; }

    /// <summary>Applied while a saved game loaded (the past, not news).</summary>
    public bool FromSavedGame { get; init; }

    /// <summary>
    /// Worth telling the player as it happens: not something they just commanded, not <see cref="Minor"/>, not the past
    /// of a saved game, not a phase starting (the turn shows it), not about a doodad first (what lies on the ground
    /// comes and goes often).
    /// </summary>
    public bool IsNews => Commanded is false
                          && Minor is false
                          && FromSavedGame is false
                          && Kind is not Kinds.PhaseStarted
                          && Entities.FirstOrDefault() is not Doodad;
}
