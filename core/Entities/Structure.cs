using System;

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

    public override void RotateClockwise()
    {
        Footprint.RotateClockwise();
        Size = Footprint.Size;
        base.RotateClockwise();
    }
}
