using System;
using MultipurposePathfinding;

namespace LowAgeCore;

/// <summary>
/// Actor that stays where it was built; can be multi-tile with walkable areas and rotated while being placed.
/// </summary>
public class Structure : Actor, IClassFromBlueprint<Data.Structure>
{
    public new Data.Structure Blueprint { get; }
    public StructureFootprint Footprint { get; }

    public Structure(Data.Structure blueprint, Player player, Guid instanceId) : base(blueprint, player, instanceId)
    {
        Blueprint = blueprint;
        Footprint = new StructureFootprint(blueprint);
        Size = Footprint.Size;
    }

    /// <summary>Puts a new structure there, turned so, as created by the effect chain.</summary>
    public void CreateAt(LowAgeCommon.Vector2Int position, IsometricRotation rotation, EffectChain createdBy)
    {
        RotateTo(rotation);
        PrimaryPosition = position;
        CreatedBy = createdBy;
    }

    /// <summary>Units can move on (and through) the structure's walkable areas.</summary>
    public override bool CanBeMovedOnAt(Point point, Team forTeam)
    {
        if (Footprint.WalkablePositionsAt(PrimaryPosition).Any(point.Position.Equals))
            return true;

        return base.CanBeMovedOnAt(point, forTeam);
    }

    public override bool CanBeMovedThroughAt(Point point, Team forTeam) => CanBeMovedOnAt(point, forTeam);

    public override void RotateClockwise()
    {
        Footprint.RotateClockwise();
        Size = Footprint.Size;
        base.RotateClockwise();
    }
}
