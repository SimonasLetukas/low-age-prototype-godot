namespace LowAgeCore;

/// <summary>
/// When vision is seen anew: when the action phase starts and after each action (every actor, in the registry's
/// order; see <see cref="GameMap.UpdateVision"/>).
/// </summary>
public sealed class Vision
{
    private readonly GameWorld _world;

    public Vision(GameWorld world)
    {
        _world = world;
        world.Turns.PhaseStarted += OnPhaseStarted;
        world.Turns.ActionEnded += OnActionEnded;
    }

    private void OnPhaseStarted(int turn, TurnPhase phase)
    {
        if (phase.Equals(TurnPhase.Action))
            Update();
    }

    private void OnActionEnded(Actor actor) => Update();

    private void Update()
    {
        if (_world.Map is not { } map || _world.MapView is not { } view)
            return;

        map.UpdateVision(_world.Entities.All.OfType<Actor>().ToList(), view);
    }
}
