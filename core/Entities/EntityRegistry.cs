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

    /// <summary>Damage done to an entity of the game, before armour (see <see cref="Vitals.RawDamageDone"/>).</summary>
    public event Action<Entity, Actor, int, DamageType> RawDamageDone = delegate { };

    /// <summary>Damage taken by an entity of the game (see <see cref="Vitals.FinalDamageDone"/>).</summary>
    public event Action<Entity, Actor, int, DamageType> FinalDamageDone = delegate { };

    /// <summary>An actor of the game was healed.</summary>
    public event Action<Entity, int> EntityHealed = delegate { };

    /// <summary>An entity of the game was destroyed (by the source, if any; see <see cref="Entity.Destroyed"/>).</summary>
    public event Action<Entity, Entity?, bool> EntityDestroyed = delegate { };

    /// <summary>An entity of the game was placed on the map.</summary>
    public event Action<Entity> EntityPlaced = delegate { };

    /// <summary>An entity took another's place (the replaced one, then the one replacing it), e.g. a unit turning into
    /// another (<see cref="Data.CreateEntity.Replaces"/>): the replaced one was destroyed, the other created.</summary>
    public event Action<Entity, Entity> EntityReplaced = delegate { };

    internal void RaiseEntityReplaced(Entity replaced, Entity by) => EntityReplaced(replaced, by);

    private readonly Dictionary<Guid, Actor> _successors = [];

    /// <summary>The actor goes on with the work of the one it replaced (<see cref="Actor.TakeOverWork"/>).</summary>
    internal void SetSuccessor(Actor of, Actor successor) => _successors[of.InstanceId] = successor;

    /// <summary>
    /// The actor doing the work of the one with the id: itself, or who took it over as it was replaced (through any number
    /// of replacements); none when it is gone.
    /// </summary>
    public Actor? GetWorkingActor(Guid instanceId)
    {
        while (_successors.TryGetValue(instanceId, out var successor))
            instanceId = successor.InstanceId;
        return GetById(instanceId) as Actor;
    }

    /// <summary>A unit of the game moved (spending the given movement, over the given tiles: see
    /// <see cref="Unit.Moved"/>).</summary>
    public event Action<Unit, float, IReadOnlyList<Tile>> UnitMoved = delegate { };

    /// <summary>A doodad of the game covers another area than before (the given one).</summary>
    public event Action<Doodad, LowAgeCommon.Area> DoodadResized = delegate { };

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
        entity.Destroyed += OnEntityDestroyed;
        entity.Placed += OnEntityPlaced;
        if (entity is Unit unit)
            unit.Moved += OnUnitMoved;
        if (entity is Doodad doodad)
        {
            doodad.Resized += OnDoodadResized;
            doodad.StoodIn += RelayVitals;
        }

        RelayVitals(entity);
    }

    private void RelayVitals(Entity entity)
    {
        if (entity.Vitals is not { } vitals)
            return;

        vitals.RawDamageDone += OnRawDamageDone;
        vitals.FinalDamageDone += OnFinalDamageDone;
        vitals.Healed += OnHealed;
    }

    private void StopRelaying(Entity entity)
    {
        entity.Destroyed -= OnEntityDestroyed;
        entity.Placed -= OnEntityPlaced;
        if (entity is Unit unit)
            unit.Moved -= OnUnitMoved;
        if (entity is Doodad doodad)
        {
            doodad.Resized -= OnDoodadResized;
            doodad.StoodIn -= RelayVitals;
        }

        if (entity.Vitals is not { } vitals)
            return;

        vitals.RawDamageDone -= OnRawDamageDone;
        vitals.FinalDamageDone -= OnFinalDamageDone;
        vitals.Healed -= OnHealed;
    }

    private void OnRawDamageDone(Entity to, Actor from, int amount, DamageType type)
        => RawDamageDone(to, from, amount, type);

    private void OnFinalDamageDone(Entity to, Actor from, int amount, DamageType type)
        => FinalDamageDone(to, from, amount, type);

    private void OnHealed(Entity entity, int amount) => EntityHealed(entity, amount);

    /// <summary>Everyone is told about the destruction, then the entity leaves the registry.</summary>
    private void OnEntityDestroyed(Entity entity, Entity? source, bool triggersOnDeathBehaviours)
    {
        EntityDestroyed(entity, source, triggersOnDeathBehaviours);
        Remove(entity);
    }

    private void OnEntityPlaced(Entity entity) => EntityPlaced(entity);

    private void OnUnitMoved(Unit unit, float movementSpent, IReadOnlyList<Tile> passed)
        => UnitMoved(unit, movementSpent, passed);

    private void OnDoodadResized(Doodad doodad, LowAgeCommon.Area previous) => DoodadResized(doodad, previous);

    public Entity? GetById(Guid instanceId) => _entitiesById.GetValueOrDefault(instanceId);

    public IList<Entity> GetCandidates() => All.Where(e => e.Lifecycle.IsCandidate).ToList();

    /// <summary>
    /// The creation token for an entity an effect creates (the server hands out the placements' tokens): after every
    /// placed entity's, the same on every peer. A later placement may get an equal one; the initiative order breaks
    /// such ties by instance id.
    /// </summary>
    public int NextCreationToken() => All.Where(entity => entity.Lifecycle.IsCandidate is false)
        .Select(entity => entity.CreationToken).DefaultIfEmpty(0).Max() + 1;
}
