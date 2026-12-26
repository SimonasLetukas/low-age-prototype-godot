namespace LowAgeCore;

/// <summary>
/// The action phase's initiative order: the core <see cref="InitiativeOrder"/> over the game's actors, skipping
/// those working on a planning-phase ability that consumes their action and those fully disabled
/// (<see cref="Actor.FullyDisabled"/>).
/// </summary>
public sealed class Initiative(GameWorld world)
{
    private readonly InitiativeOrder _order = new(world.Players, world.Random);

    /// <summary>The actors of the action phase in initiative order (rolled now).</summary>
    public IList<Actor> GetActorsSortedByInitiative() => _order.Sort(
        world.Entities.All.OfType<Actor>(),
        actor => actor,
        actor => actor.FullyDisabled
                 || actor.WorkingOn.Any(ability => ability.ConsumesAction && ability.Timing.Equals(TurnPhase.Planning)),
        world.Options.DeterministicInitiative);
}
