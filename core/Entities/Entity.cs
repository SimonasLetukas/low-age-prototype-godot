using System;
using System.Collections.Generic;
using System.Linq;
using LowAgeCommon;

namespace LowAgeCore;

/// <summary>
/// State of an entity on the map: identity, owner, position and size, lifecycle and modification flags.
/// </summary>
public class Entity : IClassFromBlueprint<Data.Entity>
{
    public Data.Entity Blueprint { get; }
    public Guid InstanceId { get; set; }
    public int CreationToken { get; set; }
    public Player Player { get; }
    public Vector2Int PrimaryPosition { get; set; }
    public Vector2Int Size { get; protected set; } = Vector2Int.One;
    public IList<Vector2Int> OccupyingPositions => new Area(PrimaryPosition, Size).ToList();
    public EntityLifecycle Lifecycle { get; } = new();
    public IReadOnlyList<EntityModificationFlag> ModificationFlags => _modificationFlags;

    private readonly List<EntityModificationFlag> _modificationFlags = [];

    public Entity(Data.Entity blueprint, Player player, Guid instanceId)
    {
        Blueprint = blueprint;
        Player = player;
        InstanceId = instanceId;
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

    public override string ToString() => $"{Blueprint.DisplayName} '{InstanceId}' entity at {PrimaryPosition}";
}
