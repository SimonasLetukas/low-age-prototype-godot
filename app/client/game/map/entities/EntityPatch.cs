using System.Linq;
using Godot;
using LowAgeCommon;
using LowAgeVisualData;

/// <summary>
/// An entity drawn as its <see cref="Patch"/>: the patch's tile look on the tiles the entity covers, connected within
/// itself. A layer of its own, as a child of the entity's node, so it is shown and goes with the entity, and two
/// patches overlap.
/// </summary>
public partial class EntityPatch : TileMapLayer
{
    private MapTiles _tiles = null!;

    public static EntityPatch InstantiateAsChild(Patch patch, Node2D entityNode)
    {
        var instance = new EntityPatch
        {
            CollisionEnabled = false,
            NavigationEnabled = false,
            TileSet = MapTileSet.Instance.TileSet,
            _tiles = MapTileSet.Instance.Of(patch)
        };
        entityNode.AddChild(instance);
        instance.Position = -instance.MapToLocal(Vector2I.Zero);
        return instance;
    }

    /// <summary>Draws the tiles of an area of the size, starting at the entity's primary position.</summary>
    public void Draw(Vector2Int size)
    {
        Clear();
        _tiles.DrawConnected(this, new Area(Vector2Int.Zero, size).ToList().Select(position => 
            position.ToGodotVector2I()));
    }
}
