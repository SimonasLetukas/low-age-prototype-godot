namespace LowAgeCore;

/// <summary>
/// An ability an actor is working on (a focus of it is queued), at which timing and whether it took the actor's
/// ability action.
/// </summary>
public record WorkingOnAbility
{
    public required Ability Ability { get; init; }
    public required TurnPhase Timing { get; init; }
    public required bool ConsumesAction { get; init; }

    public override string ToString() => $"{nameof(WorkingOnAbility)} {Ability.Blueprint.Id}, {nameof(Timing)} " +
                                         $"'{Timing}', {nameof(ConsumesAction)} '{ConsumesAction}'";
}
