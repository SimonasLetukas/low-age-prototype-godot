namespace LowAgeCore;

/// <summary>
/// <para>
/// The triggers that look at the game once each game event is over (<see cref="Data.Event.GameEventApplied"/>): each
/// fires when its validators pass, once each time they come to pass, e.g. a behaviour lost when a search around its
/// owner no longer finds whoever applied it, however they came apart (a move or a part of one, being carried, a push, a
/// teleport, a replacement, a death).
/// </para>
/// <para>
/// Looked at once every applied event is over (<see cref="Game.Apply"/>), on every peer in the same order (by the
/// owners' instance ids), never in a dry run.
/// </para>
/// </summary>
public sealed class GameEventTriggers(GameWorld world)
{
    /// <summary>Tells the behaviours of the entities in play that a game event is over.</summary>
    public void Update()
    {
        foreach (var behaviour in world.Entities.All
                     .Where(entity => entity.Lifecycle.State is EntityLifecycleState.Placed
                                          or EntityLifecycleState.Completed
                                      && entity.Lifecycle.IsBeingDestroyed is false)
                     .OrderBy(entity => entity.InstanceId)
                     .SelectMany(entity => entity.Behaviours)
                     .ToList())
            behaviour.OnGameEventApplied();
    }
}
