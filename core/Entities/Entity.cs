using System;
using System.Collections.Generic;
using System.Linq;
using LowAgeCommon;

namespace LowAgeCore;

/// <summary>
/// State of an entity on the map: identity, owner, position and size, lifecycle and modification flags.
/// </summary>
public class Entity : IClassFromBlueprint<Data.Entity>, ITarget, IEquatable<Entity>
{
    /// <summary>
    /// The entity was destroyed (by the source entity, if any); <c>triggersOnDeathBehaviours</c> is false when
    /// on-death behaviours are blocked.
    /// </summary>
    public event Action<Entity, Entity?, bool> Destroyed = delegate { };

    public Data.Entity Blueprint { get; }
    public Guid InstanceId { get; set; }
    public int CreationToken { get; set; }
    public Player Player { get; }
    public Vector2Int PrimaryPosition { get; set; }
    public Vector2Int Size { get; protected set; } = Vector2Int.One;
    public IList<Vector2Int> OccupyingPositions => new Area(PrimaryPosition, Size).ToList();
    public EntityLifecycle Lifecycle { get; } = new();
    public IReadOnlyList<EntityModificationFlag> ModificationFlags => _modificationFlags;
    public ISet<Ability> TargetedBy { get; } = new HashSet<Ability>();

    /// <summary>
    /// Behaviours currently on the entity, in the order they were added (ended ones are removed right away).
    /// </summary>
    public IReadOnlyList<Behaviour> Behaviours => _behaviours;

    private readonly List<Behaviour> _behaviours = [];

    private readonly List<EntityModificationFlag> _modificationFlags = [];

    public Entity(Data.Entity blueprint, Player player, Guid instanceId)
    {
        Blueprint = blueprint;
        Player = player;
        InstanceId = instanceId;
    }

    public void AddBehaviour(Behaviour behaviour) => _behaviours.Add(behaviour);

    public void RemoveBehaviour(Behaviour behaviour) => _behaviours.Remove(behaviour);

    /// <summary>
    /// Destroys the entity once; later calls are ignored.
    /// </summary>
    public void Destroy(Entity? source, bool triggersOnDeathBehaviours = true)
    {
        if (Lifecycle.TryBeginDestroy() is false)
            return;

        Destroyed(this, source, triggersOnDeathBehaviours);
    }

    public bool HasModificationFlag(EntityModificationFlag flag) => _modificationFlags.Contains(flag);

    public void AddModificationFlag(EntityModificationFlag flag) => _modificationFlags.Add(flag);

    /// <summary>
    /// Removes one occurrence of the flag (flags added by several behaviours stay until all of them removed it).
    /// </summary>
    public void RemoveModificationFlag(EntityModificationFlag flag)
    {
        var foundFlag = _modificationFlags.FirstOrDefault(f => f.Equals(flag));
        if (foundFlag is null)
            return;

        _modificationFlags.Remove(foundFlag);
    }

    /// <summary>
    /// Entities are equal when their instance ids are, like their views; hashing by the id also makes sets and
    /// dictionaries of entities iterate in the same order on every peer.
    /// </summary>
    public bool Equals(Entity? other) => other is not null && InstanceId.Equals(other.InstanceId);

    public override bool Equals(object? obj) => obj is Entity other && Equals(other);

    public override int GetHashCode() => InstanceId.GetHashCode();

    public override string ToString() => $"{Blueprint.DisplayName} '{InstanceId}' entity at {PrimaryPosition}";
}
