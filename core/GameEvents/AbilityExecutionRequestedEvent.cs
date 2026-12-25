using System;

namespace LowAgeCore;

public class AbilityExecutionRequestedEvent : IGameEvent, ICommandEvent
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required Guid SourceActorId { get; init; }
    public required AbilityId AbilityId { get; init; }
    public required IAbilityFocus Focus { get; init; }

    /// <summary>
    /// An execution of the player's actor in action (its passives' too: they react to what its player has it do), or
    /// of a planned action of the player's actor (<see cref="Ability.IsPlannedAction"/>: its player planned it).
    /// </summary>
    bool ICommandEvent.IsCommandOf(Player player, GameWorld world)
        => world.Entities.GetById(SourceActorId) is Actor source
           && source.Player.Equals(player)
           && (source.Equals(world.Turns.ActorInAction) || source.GetAbility(AbilityId) is { IsPlannedAction: true });
}
