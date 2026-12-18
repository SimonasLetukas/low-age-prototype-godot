using Godot;
using LowAgeCommon;
using Area = LowAgeCommon.Area;

/// <summary>
/// The view of a core <see cref="Core.Doodad"/>: the tiles it covers, tinted.
/// </summary>
public sealed partial class DoodadNode : EntityNode, INodeFromBlueprint<Data.Doodad>
{
    private const string ScenePath = @"res://app/shared/game/entities/DoodadNode.tscn";
    private static DoodadNode Instance() => CachedResources.Instantiate<DoodadNode>(ScenePath);

    /// <summary>
    /// Creates the view of a core doodad (as a child of the given node) and initializes it from its blueprint.
    /// </summary>
    public static DoodadNode InstantiateAsChild(Core.Doodad doodad, Node parentNode, GameContext context)
    {
        var node = Instance();
        node.Context = context;
        node.Entity = doodad;
        parentNode.AddChild(node);

        node.SetBlueprint(doodad.Blueprint);

        return node;
    }

    [Export] public Color TileColor { get; set; } = new(0.6f, 0.8f, 0.35f, 0.5f);

    public void SetBlueprint(Data.Doodad blueprint)
    {
        base.SetBlueprint(blueprint);
        Renderer.Visible = false;
    }

    /// <summary>Its player always sees it; other players while they see one of its tiles.</summary>
    public override void SetRevealed(bool to) => base.SetRevealed(to || Player.Equals(Players.Instance.Current));

    /// <summary>Puts it where it is now, drawn in its current size.</summary>
    public override void SnapTo(Vector2 globalPosition)
    {
        GlobalPosition = globalPosition;
        QueueRedraw();
    }

    public override void _Draw()
    {
        const float halfWidth = Constants.TileWidth / 2f;
        const float halfHeight = Constants.TileHeight / 2f;

        foreach (var position in new Area(Vector2Int.Zero, EntitySize).ToList())
        {
            var centre = new Vector2((position.X - position.Y) * halfWidth, (position.X + position.Y) * halfHeight);
            DrawColoredPolygon(
            [
                centre + new Vector2(0, -halfHeight), centre + new Vector2(halfWidth, 0),
                centre + new Vector2(0, halfHeight), centre + new Vector2(-halfWidth, 0)
            ], TileColor);
        }
    }
}
