using System.Linq;
using Godot;
using LowAgeVisualData;

// TODO: Should indicate somehow when the structure is selected / hovered
public partial class StructureFoundation : TileMapLayer
{
    public const string ScenePath = @"res://app/client/game/map/tiles/structure-foundation/StructureFoundation.tscn";
    public static StructureFoundation Instance() => CachedResources.Instantiate<StructureFoundation>(ScenePath);
    public static StructureFoundation InstantiateAsChild(Node parentNode)
    {
        var instance = Instance();
        parentNode.AddChild(instance);
        return instance;
    }

    public override void _Ready()
    {
        base._Ready();
        TileSet = MapTileSet.Instance.TileSet;
    }

    public void Initialize(StructureNode structure)
    {
        MapTileSet.Instance.Of(LookId.WalkableFoundation).DrawConnected(this, 
            structure.WalkablePositions.Select(x => x.ToGodotVector2I()));
        
        if (structure.HasFlattenedLook)
            return;
        
        MapTileSet.Instance.Of(LookId.Foundation).DrawConnected(this, 
            structure.NonWalkablePositions.Select(x => x.ToGodotVector2I()));
    }
}
