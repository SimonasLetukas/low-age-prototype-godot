namespace LowAgeAI;

/// <summary>What a decision of the AI (a sequence of steps) yields between its commands.</summary>
public enum AiStep
{
    /// <summary>Go on once the game applied every command issued so far (their outcome matters for what follows).</summary>
    Wait
}
