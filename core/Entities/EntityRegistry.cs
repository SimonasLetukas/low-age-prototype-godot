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

    public IEnumerable<Entity> All => _entitiesById.Values;
    public int Count => _entitiesById.Count;

    private readonly Dictionary<Guid, Entity> _entitiesById = new();

    /// <summary>
    /// Adds the entity, replacing an entity with the same instance id.
    /// </summary>
    public void Add(Entity entity)
    {
        _entitiesById[entity.InstanceId] = entity;
        Added(entity);
    }

    public void Remove(Entity entity)
    {
        if (_entitiesById.Remove(entity.InstanceId))
            Removed(entity);
    }

    public Entity? GetById(Guid instanceId) => _entitiesById.GetValueOrDefault(instanceId);

    public IList<Entity> GetCandidates() => All.Where(e => e.Lifecycle.IsCandidate).ToList();
}
