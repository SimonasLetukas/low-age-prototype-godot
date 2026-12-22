using Godot;

/// <summary>
/// The view of a core <see cref="Core.Doodad"/>, drawn with its look (e.g. a <see cref="LowAgeVisualData.Patch"/> on the
/// tiles it covers).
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

    public void SetBlueprint(Data.Doodad blueprint)
    {
        base.SetBlueprint(blueprint);
        Show(Visual.Look);
    }

    /// <summary>Its player always sees it; other players while they see one of its tiles.</summary>
    public override void SetRevealed(bool to) => base.SetRevealed(to || Player.Equals(Players.Instance.Current));
}
