using System.Linq;
using Godot;
using LowAgeVisualData;

/// <summary>
/// The view of a core <see cref="Core.Doodad"/>, drawn with its look: a <see cref="Patch"/> on the tiles it covers, or a
/// <see cref="Sprite"/> on its tile like a unit (sorted with the units, raised on high ground, animated when dragged).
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

    public override void _Ready()
    {
        base._Ready();

        FinishedMoving += OnFinishedMoving;
    }

    public override void _ExitTree()
    {
        FinishedMoving -= OnFinishedMoving;

        base._ExitTree();
    }

    /// <summary>Whether it is drawn as a sprite on its tile (rather than a patch on the tiles it covers).</summary>
    public bool IsSprite => Visual.Look is Sprite;

    public void SetBlueprint(Data.Doodad blueprint)
    {
        base.SetBlueprint(blueprint);
        if (IsSprite)
            InitializeRenderer();
        Show(Visual.Look);
    }

    /// <summary>
    /// A sprite that doesn't occupy space lies on the ground, like a patch (<see cref="EntityRenderer.LieOnGround"/>).
    /// </summary>
    private void InitializeRenderer()
    {
        Renderer.Initialize(this, isDynamic: Entity.OccupiesSpace);
        if (Entity.OccupiesSpace is false)
            Renderer.LieOnGround();
    }

    /// <summary>Its player always sees it; other players while they see one of its tiles.</summary>
    public override void SetRevealed(bool to) => base.SetRevealed(to || Player.Equals(Players.Instance.Current));

    /// <summary>
    /// A sprite stands at the height of its tile (on high ground: raised to it, drawn above what provides it).
    /// </summary>
    public void UpdateElevation() => Renderer.UpdateElevation(Entity.IsOnHighGround, 
        GetTile(EntityPrimaryPosition, Entity.IsOnHighGround)?.YSpriteOffset, EntityBelow());

    protected override void MoveToNextTarget()
    {
        if (CurrentTileDuringMovement.Count > 1 && CurrentTileDuringMovement.ElementAt(1) is var nextTile)
            Renderer.UpdateElevation(nextTile.Point.IsHighGround, nextTile.YSpriteOffset, EntityBelow());

        base.MoveToNextTarget();
    }

    private EntityNode? EntityBelow() => Entity.IsOnHighGround
        ? Entity.GetEntitiesBelow(Context.Map.Grid).Select(entity => entity.ToNode())
            .OrderByDescending(node => node.Renderer.ZIndex).FirstOrDefault()
        : null;

    private void OnFinishedMoving(EntityNode entity) => UpdateElevation();
}
