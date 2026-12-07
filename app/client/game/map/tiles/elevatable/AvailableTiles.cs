using Godot;

public partial class AvailableTiles : ElevatableTileMap
{
    public const string ScenePath = @"res://app/client/game/map/tiles/elevatable/AvailableTiles.tscn";
    public static AvailableTiles Instance() => CachedResources.Instantiate<AvailableTiles>(ScenePath);
    public static AvailableTiles InstantiateAsChild(Node parentNode)
    {
        var instance = Instance();
        parentNode.AddChild(instance);
        instance.Clear();
        return instance;
    }
}
