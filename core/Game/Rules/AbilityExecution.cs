namespace LowAgeCore;

/// <summary>
/// Executing abilities' foci confirmed by the server, acknowledged by every peer (the server waits for them).
/// </summary>
public sealed class AbilityExecution(GameWorld world)
{
    /// <summary>
    /// An ability is about to execute a focus: after its planned action started, right before its effects (e.g. to
    /// compare what it does with its preview).
    /// </summary>
    public event Action<Ability, IAbilityFocus> Executing = delegate { };

    /// <summary>
    /// Executes the focus of the source actor's ability, then acknowledges the execution. A planned action
    /// (<see cref="Ability.IsPlannedAction"/>) starts its actor's action of the turn first; an actor that doesn't survive
    /// that start doesn't execute it. An execution that doesn't stand anymore (<see cref="Ability.StillStands"/>) isn't
    /// executed either, nor does its planned action start. These, an unknown actor (e.g. destroyed by an execution just
    /// before) and an unknown ability are skipped, but still acknowledged: every peer skips them alike, and the server
    /// waits for every peer's acknowledgement. The execution of an actor whose work was taken over as it was replaced is
    /// its successor's (<see cref="EntityRegistry.GetWorkingActor"/>).
    /// </summary>
    public void Apply(AbilityExecutionRequestedEvent @event)
    {
        if (world.Entities.GetWorkingActor(@event.SourceActorId) is { } source
            && source.GetAbility(@event.AbilityId) is { } ability
            && ability.StillStands(@event.Focus))
        {
            if (ability.IsPlannedAction)
                world.Turns.StartPlannedAction(source);

            if (source.Lifecycle.IsBeingDestroyed is false && world.Entities.GetById(source.InstanceId) is not null
                                                           && ability.StillStands(@event.Focus))
            {
                Executing(ability, @event.Focus);
                ability.Execute(@event.Focus);
            }
        }

        Acknowledge(@event);
    }

    /// <summary>
    /// Acknowledges the execution without executing it (once the game is over, see <see cref="Game.Apply"/>): the
    /// server still waits for every peer's acknowledgement.
    /// </summary>
    public void Acknowledge(AbilityExecutionRequestedEvent @event) => world.Request(new AbilityExecutionCompletedEvent
    {
        PlayerStableId = world.Perspective!.StableId,
        AbilityExecutionRequestedEventId = @event.Id
    });
}
