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
        world.Turns.WhenPhaseStarted += OnWhenPhaseStarted;
        world.Turns.AfterActionEnded += OnAfterActionEnded;
    }

    /// <summary>
    /// Whether the player sees the entity: their own always, another player's candidate never (only its owner knows
    /// of it), a structure once they have seen it (players remember structures), anything else while one of its
    /// tiles is visible to them.
    /// </summary>
    public bool IsVisibleTo(Entity entity, Player player)
    {
        if (entity.Player.Equals(player))
            return true;

        if (entity.Lifecycle.IsCandidate || _world.Map is not { } map)
            return false;

        return entity is Structure structure
            ? map.HasSeen(player, structure)
            : map.Grid.GetOccupiedTiles(entity).Any(tile => tile.IsVisibleTo(player));
    }

    private void OnWhenPhaseStarted(int turn, TurnPhase phase)
    {
        if (phase.Equals(TurnPhase.Action))
            Update();
    }

    private void OnAfterActionEnded(Actor actor) => Update();

    private void Update()
    {
        if (_world.Map is not { } map || _world.MapView is not { } view)
            return;

        map.UpdateVision(_world.Entities.All.OfType<Actor>().ToList(), view);
    }
}
