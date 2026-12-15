namespace LowAgeAI;

/// <summary>
/// A command the AI gives through its game's <see cref="LocalPlayer"/>: its kind (e.g. "move", "attack", "build") and
/// what it is about (the actor commanded, the ability used, the entity or tile it targets, where to move, the attack's
/// type, the entity placed or cancelled).
/// </summary>
public sealed record AiCommand(string Kind)
{
    public Actor? Actor { get; init; }
    public Ability? Ability { get; init; }
    public Entity? Target { get; init; }
    public Tile? Tile { get; init; }
    public MultipurposePathfinding.Point? Destination { get; init; }
    public Data.AttackType? AttackType { get; init; }

    /// <summary>What a research command researches.</summary>
    public Data.ResearchId? Research { get; init; }
}
