namespace LowAgeCore;

/// <summary>
/// Losing (decided, for every faction): this peer's player loses when an effect makes them lose (their lose condition,
/// e.g. the Leader's All For One), when they resign (<see cref="Resign"/>) or when none of their entities is left on the map (units, structures and doodads
/// alike; candidates aren't on the map), once they have had one. Their own peer asks once (one
/// <see cref="GameLostEvent"/>, also when both happen together), checked after each event it applied, so an entity
/// replaced within one event doesn't count as none left. A confirmed loss defeats the player and destroys all their
/// entities in the same order on every peer (by instance id), without their on-death behaviours (a defeat sets nothing
/// off). Once the game is over, nothing changes after it (<see cref="IsGameOver"/>): the peers ignore the server's turn
/// events, placements, moves, attacks, resignations, and ability executions (acknowledged all the same) that arrive
/// after it.
/// </summary>
public sealed class Defeat
{
    private readonly GameWorld _world;
    private readonly HashSet<Player> _defeated = [];

    /// <summary>Whether this peer's player has had an entity on the map (none yet before the game starts).</summary>
    private bool _perspectiveWasOnTheMap;

    /// <summary>Whether this peer already asked for its player's loss.</summary>
    private bool _lossRequested;

    public Defeat(GameWorld world)
    {
        _world = world;
        world.Entities.EntityPlaced += OnEntityPlaced;
    }

    /// <summary>Whether the player lost this game.</summary>
    public bool IsDefeated(Player player) => _defeated.Contains(player);

    /// <summary>
    /// The game is over once a player lost and at most one team is left (a game that starts with one team, e.g. for
    /// testing, goes on until its player loses).
    /// </summary>
    public bool IsGameOver => _defeated.Count > 0
                              && _world.Players.Where(player => _defeated.Contains(player) is false)
                                  .Select(player => player.Team)
                                  .Distinct()
                                  .Count() <= 1;

    /// <summary>Listens to the effect context's losses (once it exists).</summary>
    public void Listen(EffectContext effects) => effects.GameLost += OnGameLost;

    /// <summary>
    /// The player is defeated and their entities are destroyed, by instance id: an order every peer and every replay
    /// shares (the registry's isn't: a player's own entities are added when placed, the others' when confirmed), and
    /// the outcome can depend on it (e.g. weapons lost once their storage is gone). A defeat sets nothing off: they are
    /// destroyed without their on-death behaviours (decided), so nothing their deaths would create or hurt outlives it.
    /// </summary>
    public void Apply(GameLostEvent @event)
    {
        var player = _world.PlayerOf(@event.PlayerStableId);
        _defeated.Add(player);

        foreach (var entity in _world.Entities.All.Where(entity => entity.Player.Equals(player))
                     .OrderBy(entity => entity.InstanceId).ToList())
            entity.Destroy(null, triggersOnDeathBehaviours: false);
    }

    /// <summary>
    /// After each event this peer applied: its player, once they have had an entity on the map, loses when none of
    /// their entities is on the map any more (units, structures and doodads alike). Checked once the whole event is
    /// applied, so an entity replaced by another within it doesn't count as none left.
    /// </summary>
    public void CheckEntitiesLeft()
    {
        if (_perspectiveWasOnTheMap is false || _world.Perspective is not { } player)
            return;

        if (_world.Entities.All.Any(entity => entity.Player.Equals(player) && IsOnTheMap(entity)))
            return;

        RequestLoss(player);
    }

    /// <summary>
    /// This peer's player can give up at any time of the game, also in the other player's action, but not twice, nor
    /// while a save loads.
    /// </summary>
    public ValidationResult CanResign()
    {
        if (_world.Perspective is not { } player || _perspectiveWasOnTheMap is false || _world.LoadingSavedGame())
            return ValidationResult.Invalid("The game hasn't started yet.");

        return _lossRequested || IsDefeated(player)
            ? ValidationResult.Invalid("You already lost.")
            : ValidationResult.Valid;
    }

    /// <summary>This peer's player gives up: a loss as any other.</summary>
    public ValidationResult Resign()
    {
        var canResign = CanResign();
        if (canResign.IsValid)
            RequestLoss(new PlayerResignedEvent { PlayerStableId = _world.Perspective!.StableId });
        return canResign;
    }

    private static bool IsOnTheMap(Entity entity)
        => entity.Lifecycle.State is EntityLifecycleState.Placed or EntityLifecycleState.Completed
           && entity.Lifecycle.IsBeingDestroyed is false;

    private void OnEntityPlaced(Entity entity)
    {
        if (entity.Player.Equals(_world.Perspective))
            _perspectiveWasOnTheMap = true;
    }

    private void OnGameLost(Player player)
    {
        if (player.Equals(_world.Perspective))
            RequestLoss(player);
    }

    /// <summary>
    /// Asks for this peer's player's loss once. While a save loads, its events already hold the loss this peer asked
    /// for (if it did), so nothing is asked (a player left without entities is asked for after the next event once the
    /// save is loaded).
    /// </summary>
    private void RequestLoss(Player player)
    {
        if (_lossRequested || IsDefeated(player) || _world.LoadingSavedGame())
            return;

        RequestLoss(new GameLostEvent { PlayerStableId = player.StableId });
    }

    private void RequestLoss(GameLostEvent loss)
    {
        _lossRequested = true;
        _world.Request(loss);
    }
}
