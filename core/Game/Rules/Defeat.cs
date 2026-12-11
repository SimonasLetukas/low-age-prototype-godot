namespace LowAgeCore;

/// <summary>
/// Losing: an effect makes this peer's player lose (they tell everyone), and a confirmed loss defeats the player and
/// destroys their entities.
/// </summary>
public sealed class Defeat(GameWorld world)
{
    private readonly HashSet<Player> _defeated = [];

    /// <summary>Whether the player lost this game.</summary>
    public bool IsDefeated(Player player) => _defeated.Contains(player);

    /// <summary>Listens to the effect context's losses (once it exists).</summary>
    public void Listen(EffectContext effects) => effects.GameLost += OnGameLost;

    /// <summary>The player is defeated and their entities are destroyed (in the registry's order).</summary>
    public void Apply(GameLostEvent @event)
    {
        var player = world.PlayerOf(@event.PlayerStableId);
        _defeated.Add(player);

        foreach (var entity in world.Entities.All.ToList().Where(entity => entity.Player.Equals(player)))
            entity.Destroy(null);
    }

    private void OnGameLost(Player player)
    {
        if (player.Equals(world.Perspective) is false)
            return;

        world.Request(new GameLostEvent { PlayerStableId = player.StableId });
    }
}
