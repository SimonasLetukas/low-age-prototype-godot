namespace LowAgeAI;

/// <summary>
/// What an AI decides for its player (see <see cref="AiController"/>, which runs its decisions): how to plan a planning
/// phase and how to act in an action of the player's actor, each as steps (<see cref="AiStep.Wait"/> after the
/// commands whose outcome matters), giving its commands through the game's <see cref="LocalPlayer"/> and reporting
/// them. <see cref="RandomBot"/> decides at random; a test can replay recorded commands instead.
/// </summary>
public interface IAiDecisions
{
    /// <summary>Commands the game accepted, by kind.</summary>
    Dictionary<string, int> Accepted { get; }

    /// <summary>Commands the game refused, by kind and message.</summary>
    Dictionary<string, Dictionary<string, int>> Refused { get; }

    /// <summary>A command is about to be given (e.g. to note the state before it).</summary>
    event Action<AiCommand> Issuing;

    /// <summary>A command was given, and accepted or refused (with its message).</summary>
    event Action<AiCommand, ValidationResult> Issued;

    /// <summary>The planning phase, ending it.</summary>
    IEnumerable<AiStep> PlanPlanningPhase();

    /// <summary>The actor's action, ending it.</summary>
    IEnumerable<AiStep> Act(Actor actor);
}
