using Godot;
using LowAgeVisualData;

/// <summary>
/// The view of a core <see cref="Core.Tether"/>. The line of a <see cref="Link"/> in its visual runs between its entity
/// and its source. With a <see cref="Clinging"/> place, the one of the two that came onto the other's tiles
/// (<see cref="Core.Tether.Joiner"/>) is drawn clinging to it, in front of it, until the tether ends.
/// </summary>
public partial class TetherNode : BehaviourNode
{
    private const string ScenePath = @"res://app/shared/game/behaviours/TetherNode.tscn";

    public static TetherNode InstantiateAsChild(Core.Tether behaviour, Node parentNode, EntityNode parentEntity)
        => InstantiateAsChild<TetherNode>(ScenePath, behaviour, parentNode, parentEntity);

    private Core.Tether Tether => (Core.Tether)Behaviour;
    private Clinging? _clinging;
    private EntityNode? _clinger;

    protected override Core.Entity? LinkedTo => Tether.Source;

    public override void OnStarted()
    {
        base.OnStarted();
        _clinging = VisualData.Instance.Of(BlueprintId)?.Clinging;
        if (_clinging is not null)
            SetProcess(true);
    }

    public override void _ExitTree()
    {
        if (_clinger is not null && IsInstanceValid(_clinger))
            _clinger.ShowClinging(Vector2.Zero, null);
        _clinger = null;

        base._ExitTree();
    }

    public override void _Process(double delta)
    {
        Cling();
        base._Process(delta);
    }

    /// <summary>
    /// The one that came is moved so that its clinging pixel stands on the other's, each mirrored with its sprite.
    /// </summary>
    private void Cling()
    {
        if (_clinging is null || Tether.Source is null || Tether.Joiner?.ToNode() is not { } clinger)
            return;

        var host = clinger.Equals(Parent) ? Tether.Source.ToNode() : Parent;
        if (LinkLine.IsShown(clinger) is false || LinkLine.IsShown(host) is false)
            return;

        _clinger = clinger;
        var gap = host.Renderer.GlobalPositionOfPixel(host.Renderer.TopCentrePixel() + _clinging.HostPixel)
                  - clinger.Renderer.GlobalPositionOfPixel(_clinging.ComerPixel);
        if (gap.LengthSquared() > 0.01f || clinger.Renderer.ClingOffset == Vector2.Zero)
            clinger.ShowClinging(clinger.Renderer.ClingOffset + gap, host);
    }
}
