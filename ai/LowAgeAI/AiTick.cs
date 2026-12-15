namespace LowAgeAI;

/// <summary>What one tick of an AI did.</summary>
public enum AiTick
{
    /// <summary>Nothing: no decision is due, or it waits for its game to apply what it requested.</summary>
    Idle,

    /// <summary>It took a step of a decision that goes on: tick again once its game applied what it requested.</summary>
    Continues,

    /// <summary>
    /// Its decision ended: it took the decision's last step, or dropped it because the turn flow moved on (e.g. its
    /// actor was destroyed during its action, which ended the action).
    /// </summary>
    Finished
}
