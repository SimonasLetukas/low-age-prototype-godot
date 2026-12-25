using System.Linq;
using Godot;
using LowAgeVisualData;

/// <summary>
/// The view of a core <see cref="Core.Tether"/>. With a <see cref="Link"/> in its visual, it draws the line between its
/// entity and its source while both are shown: in front of whichever of the two is further back and behind the other,
/// following both while they move, and turning each by where the other is while neither moves. With a
/// <see cref="Clinging"/> place, the one of the two that came onto the other's tiles (<see cref="Core.Tether.Joiner"/>)
/// is drawn clinging to it, in front of it, until the tether ends.
/// </summary>
public partial class TetherNode : BehaviourNode
{
    private const string ScenePath = @"res://app/shared/game/behaviours/TetherNode.tscn";

    public static TetherNode InstantiateAsChild(Core.Tether behaviour, Node parentNode, EntityNode parentEntity)
        => InstantiateAsChild<TetherNode>(ScenePath, behaviour, parentNode, parentEntity);

    private Core.Tether Tether => (Core.Tether)Behaviour;
    private Link? _link;
    private Clinging? _clinging;
    private EntityNode? _clinger;
    private Line2D? _line;

    public override void _Ready()
    {
        base._Ready();
        SetProcess(false);
    }

    public override void OnStarted()
    {
        var visual = VisualData.Instance.Of(BlueprintId);
        _link = visual?.Link;
        _clinging = visual?.Clinging;
        SetProcess(_link is not null || _clinging is not null);
    }

    public override void _ExitTree()
    {
        if (_clinger is not null && IsInstanceValid(_clinger))
            _clinger.ShowClinging(Vector2.Zero, null);
        _clinger = null;
        if (_line is not null && IsInstanceValid(_line))
            _line.QueueFree();
        _line = null;

        base._ExitTree();
    }

    public override void _Process(double delta)
    {
        Cling();
        if (_link is null)
            return;

        var other = Tether.Source?.ToNode();
        if (other is null || IsShown(Parent) is false || IsShown(other) is false)
        {
            if (_line is not null && IsInstanceValid(_line))
                _line.Visible = false;
            return;
        }

        if (Parent.IsShownMoving is false && other.IsShownMoving is false)
        {
            Turn(Parent, other, _link.OwnerFacing);
            Turn(other, Parent, _link.OtherFacing);
        }

        var back = Parent.Renderer.ZIndex <= other.Renderer.ZIndex ? Parent : other;
        var line = LineUnder(back.Renderer, Color.FromHtml(_link.Colour));
        line.Visible = true;
        line.Points = Hanging(line.ToLocal(Parent.Renderer.GlobalPositionOfPixel(_link.OwnerPixel)),
            line.ToLocal(other.Renderer.GlobalPositionOfPixel(_link.OtherPixel)), _link.Sag);
    }

    /// <summary>
    /// The one that came is moved so that its clinging pixel stands on the other's, each mirrored with its sprite.
    /// </summary>
    private void Cling()
    {
        if (_clinging is null || Tether.Source is null || Tether.Joiner?.ToNode() is not { } clinger)
            return;

        var host = clinger.Equals(Parent) ? Tether.Source.ToNode() : Parent;
        if (IsShown(clinger) is false || IsShown(host) is false)
            return;

        _clinger = clinger;
        var gap = host.Renderer.GlobalPositionOfPixel(host.Renderer.TopCentrePixel() + _clinging.HostPixel)
                  - clinger.Renderer.GlobalPositionOfPixel(_clinging.ComerPixel);
        if (gap.LengthSquared() > 0.01f || clinger.Renderer.ClingOffset == Vector2.Zero)
            clinger.ShowClinging(clinger.Renderer.ClingOffset + gap, host);
    }

    private static bool IsShown(EntityNode entity) => IsInstanceValid(entity) && entity.IsQueuedForDeletion() is false
                                                      && entity.HasAppeared && entity.IsVisibleInTree();

    private static void Turn(EntityNode entity, EntityNode towards, LinkFacing facing)
    {
        if (facing is LinkFacing.Free)
            return;

        entity.Renderer.Face(towards.GlobalPosition, away: facing is LinkFacing.Away);
    }

    /// <summary>
    /// The line, drawn with the renderer of the one further back (after its sprite, so in front of it), which it moves
    /// to when the other one becomes the one further back.
    /// </summary>
    private Line2D LineUnder(EntityRenderer renderer, Color colour)
    {
        if (_line is null || IsInstanceValid(_line) is false)
        {
            _line = new Line2D
            {
                Name = nameof(TetherNode),
                Width = 1,
                DefaultColor = colour,
                Antialiased = false,
                TextureFilter = TextureFilterEnum.Nearest
            };
            renderer.AddChild(_line);
        }
        else if (_line.GetParent() != renderer)
            _line.Reparent(renderer, keepGlobalTransform: false);

        return _line;
    }

    /// <summary>A line between the two points, its middle hanging the sag lower, one point every few pixels.</summary>
    private static Vector2[] Hanging(Vector2 from, Vector2 to, int sag)
    {
        var count = sag <= 0 ? 1 : Mathf.Max(2, Mathf.RoundToInt(from.DistanceTo(to) / 3));
        return Enumerable.Range(0, count + 1)
            .Select(i => (float)i / count)
            .Select(t => from.Lerp(to, t) + Vector2.Down * (sag * 4 * t * (1 - t)))
            .ToArray();
    }
}
