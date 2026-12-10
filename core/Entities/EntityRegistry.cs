using System;
using System.Collections.Generic;
using System.Linq;

namespace LowAgeCore;

/// <summary>
/// The entities of one game by instance id. Enumeration follows the order of additions (with slots of removed
/// entities reused by later additions, like the dictionary it is built on), which the rules iterate in, so it must
/// receive the same additions and removals in the same order on every peer.
/// </summary>
public class EntityRegistry
{
    public event Action<Entity> Added = delegate { };
    public event Action<Entity> Removed = delegate { };

    /// <summary>Damage done to an actor of the game, before armour (see <see cref="Actor.RawDamageDone"/>).</summary>
    public event Action<Actor, Actor, int, DamageType> RawDamageDone = delegate { };

    /// <summary>Damage taken by an actor of the game (see <see cref="Actor.FinalDamageDone"/>).</summary>
    public event Action<Actor, Actor, int, DamageType> FinalDamageDone = delegate { };

    /// <summary>An actor of the game was healed.</summary>
    public event Action<Actor, int> ActorHealed = delegate { };

    public IEnumerable<Entity> All => _entitiesById.Values;
    public int Count => _entitiesById.Count;

    private readonly Dictionary<Guid, Entity> _entitiesById = new();

    /// <summary>
    /// Adds the entity, replacing an entity with the same instance id.
    /// </summary>
    /// <summary>
    /// Creates an entity of the game and adds it (its views are created when it is added).
    /// </summary>
    public Entity Create(Data.Entity blueprint, Player player, Guid instanceId)
    {
        var entity = Entity.Create(blueprint, player, instanceId);
        Add(entity);
        return entity;
    }

    public void Add(Entity entity)
    {
        if (_entitiesById.TryGetValue(entity.InstanceId, out var replaced))
            StopRelaying(replaced);

        _entitiesById[entity.InstanceId] = entity;
        StartRelaying(entity);
        Added(entity);
    }

    public void Remove(Entity entity)
    {
        if (_entitiesById.Remove(entity.InstanceId) is false)
            return;

        StopRelaying(entity);
        Removed(entity);
    }

    private void StartRelaying(Entity entity)
    {
        if (entity is not Actor actor)
            return;

        actor.RawDamageDone += OnRawDamageDone;
        actor.FinalDamageDone += OnFinalDamageDone;
        actor.Healed += OnHealed;
    }

    private void StopRelaying(Entity entity)
    {
        if (entity is not Actor actor)
            return;

        actor.RawDamageDone -= OnRawDamageDone;
        actor.FinalDamageDone -= OnFinalDamageDone;
        actor.Healed -= OnHealed;
    }

    private void OnRawDamageDone(Actor to, Actor from, int amount, DamageType type)
        => RawDamageDone(to, from, amount, type);

    private void OnFinalDamageDone(Actor to, Actor from, int amount, DamageType type)
        => FinalDamageDone(to, from, amount, type);

    private void OnHealed(Actor actor, int amount) => ActorHealed(actor, amount);

    public Entity? GetById(Guid instanceId) => _entitiesById.GetValueOrDefault(instanceId);

    public IList<Entity> GetCandidates() => All.Where(e => e.Lifecycle.IsCandidate).ToList();
}
