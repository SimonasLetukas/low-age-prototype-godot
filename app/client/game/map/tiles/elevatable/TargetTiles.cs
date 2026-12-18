using System.Collections.Generic;
using Godot;
using LowAgeVisualData;

public partial class TargetTiles : ElevatableTileMap
{
    public const string ScenePath = @"res://app/client/game/map/tiles/elevatable/TargetTiles.tscn";
    public static TargetTiles Instance() => CachedResources.Instantiate<TargetTiles>(ScenePath);
    public static TargetTiles InstantiateAsChild(Node parentNode)
    {
        var instance = Instance();
        parentNode.AddChild(instance);
        instance.Clear();
        return instance;
    }
    
    public void SetTiles(IList<(Vector2I, int)> positionsAndZIndexes, bool hovering, bool isMelee)
    {
        var look = hovering switch
        {
            false when isMelee => LookId.TargetMelee,
            false => LookId.TargetNormal,
            true when isMelee => LookId.TargetMeleeHovering,
            true => LookId.TargetNormalHovering
        };
        
        SetTiles(positionsAndZIndexes, look);
    }
}
