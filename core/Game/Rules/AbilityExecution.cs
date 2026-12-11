namespace LowAgeCore;

/// <summary>
/// Executing abilities' foci confirmed by the server, acknowledged by every peer (the server waits for them).
/// </summary>
public sealed class AbilityExecution(GameWorld world)
{
    /// <summary>
    /// Executes the focus of the source actor's ability, then acknowledges the execution. An unknown actor or ability
    /// is skipped without acknowledgement.
    /// </summary>
    public void Apply(AbilityExecutionRequestedEvent @event)
    {
        if (world.Entities.GetById(@event.SourceActorId) is not Actor source)
            return;

        var ability = source.GetAbility(@event.AbilityId);
        if (ability is null)
            return;

        ability.Execute(@event.Focus);
        world.Request(new AbilityExecutionCompletedEvent
        {
            PlayerStableId = world.Perspective!.StableId,
            AbilityExecutionRequestedEventId = @event.Id
        });
    }
}
