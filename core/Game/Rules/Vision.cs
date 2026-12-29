namespace LowAgeCore;

/// <summary>
/// When vision is seen anew: when a phase starts (the planning phase once what ends with it is gone, e.g. a doodad giving
/// vision until then), after each action and after the abilities it executed as it ended, e.g. what they created (every
/// entity, in the registry's order; see <see cref="GameMap.UpdateVision"/>).
/// </summary>
public sealed class Vision
{
    private readonly GameWorld _world;

    public Vision(GameWorld world)
    {
        _world = world;
        world.Turns.WhenPhaseStarted += OnWhenPhaseStarted;
        world.Turns.AfterPhaseStarted += OnAfterPhaseStarted;
        world.Turns.AfterActionEnded += OnAfterActionEnded;
        world.Turns.WhenActionResolved += Update;
    }

    /// <summary>
    /// Whether the player sees the entity: their own always, another player's candidate never (only its owner knows
    /// of it), a structure once they have seen it (players remember structures), anything else while one of its
    /// tiles is visible to them. Before all that, an entity's flags may keep it to its player's team
    /// (<see cref="Data.EntityModificationFlag.OnlyVisibleToAllies"/>) or to the fog
    /// (<see cref="Data.EntityModificationFlag.OnlyVisibleInFogOfWar"/>: seen while one of its tiles is not visible to them).
    /// </summary>
    public bool IsVisibleTo(Entity entity, Player player)
    {
        if (entity.HasModificationFlag(Data.EntityModificationFlag.OnlyVisibleToAllies)
            && player.Team.IsAllyTo(entity.Player.Team) is false)
            return false;

        var isOnlyInTheFog = entity.HasModificationFlag(Data.EntityModificationFlag.OnlyVisibleInFogOfWar);
        if (entity.Player.Equals(player) && isOnlyInTheFog is false)
            return true;

        if (entity.Lifecycle.IsCandidate || _world.Map is not { } map)
            return false;

        if (isOnlyInTheFog)
            return map.Grid.GetOccupiedTiles(entity).Any(tile => tile.IsVisibleTo(player) is false);

        return entity is Structure structure
            ? map.HasSeen(player, structure)
            : map.Grid.GetOccupiedTiles(entity).Any(tile => tile.IsVisibleTo(player));
    }

    private void OnWhenPhaseStarted(int turn, TurnPhase phase)
    {
        if (phase.Equals(TurnPhase.Action))
            Update();
    }

    private void OnAfterPhaseStarted(int turn, TurnPhase phase)
    {
        if (phase.Equals(TurnPhase.Planning))
            Update();
    }

    private void OnAfterActionEnded(Actor actor) => Update();

    private void Update()
    {
        if (_world.Map is not { } map || _world.MapView is not { } view)
            return;

        map.UpdateVision(_world.Entities.All.ToList(), view);
    }
}
