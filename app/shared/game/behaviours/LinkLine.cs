using System.Linq;
using Godot;
using LowAgeVisualData;

/// <summary>
/// The line a behaviour's <see cref="Link"/> draws between its entity and another while both are shown (or either, with
/// <see cref="Link.ShownWithEither"/>): in front of whichever of the two is further back and behind the other (or of
/// every entity, with <see cref="Link.OnTop"/>), following both while they move, and turning each by where the other is
/// while neither moves.
/// </summary>
public class LinkLine(Link link, EntityNode owner)
{
    /// <summary>In front of every entity, as the map's arrows (<see cref="ParabolicArrow"/>).</summary>
    private const int OnTopZIndex = 4000;

    private Line2D? _line;

    /// <summary>Draws the line to the other as the two are shown (none: hidden).</summary>
    public void Update(EntityNode? other)
    {
        var ownerIsShown = IsShown(owner);
        var otherIsShown = other is not null && IsShown(other);
        if (other is null || GodotObject.IsInstanceValid(other) is false
            || (link.ShownWithEither ? (ownerIsShown || otherIsShown) is false : (ownerIsShown && otherIsShown) is false))
        {
            if (_line is not null && GodotObject.IsInstanceValid(_line))
                _line.Visible = false;
            return;
        }

        if (owner.IsShownMoving is false && other.IsShownMoving is false)
        {
            Turn(owner, other, link.OwnerFacing);
            Turn(other, owner, link.OtherFacing);
        }

        var back = ownerIsShown && (otherIsShown is false || owner.Renderer.ZIndex <= other.Renderer.ZIndex)
            ? owner
            : other;
        var line = LineUnder(back.Renderer);
        line.Visible = true;
        line.Points = Hanging(line.ToLocal(EndOn(owner.Renderer, link.OwnerPixel)),
            line.ToLocal(EndOn(other.Renderer, link.OtherPixel)), link.Sag);
    }

    public void Free()
    {
        if (_line is not null && GodotObject.IsInstanceValid(_line))
            _line.QueueFree();
        _line = null;
    }

    public static bool IsShown(EntityNode entity) => GodotObject.IsInstanceValid(entity)
                                                     && entity.IsQueuedForDeletion() is false
                                                     && entity.HasAppeared && entity.IsVisibleInTree();

    private static Vector2 EndOn(EntityRenderer renderer, LowAgeCommon.Vector2Int? pixel)
        => renderer.GlobalPositionOfPixel(pixel ?? renderer.CentrePixel());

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
    private Line2D LineUnder(EntityRenderer renderer)
    {
        if (_line is null || GodotObject.IsInstanceValid(_line) is false)
        {
            _line = new Line2D
            {
                Name = nameof(LinkLine),
                Width = 1,
                DefaultColor = Color.FromHtml(link.Colour),
                Antialiased = false,
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest
            };
            if (link.OnTop)
            {
                _line.ZAsRelative = false;
                _line.ZIndex = OnTopZIndex;
            }

            if (link.Gap > 0)
            {
                _line.Texture = Dots(link.Dot, link.Gap);
                _line.TextureMode = Line2D.LineTextureMode.Tile;
                _line.TextureRepeat = CanvasItem.TextureRepeatEnum.Enabled;
            }

            renderer.AddChild(_line);
        }
        else if (_line.GetParent() != renderer)
            _line.Reparent(renderer, keepGlobalTransform: false);

        return _line;
    }

    /// <summary>One dot and the gap after it, tiled along the line.</summary>
    private static ImageTexture Dots(int dot, int gap)
    {
        var image = Image.CreateEmpty(dot + gap, 1, false, Image.Format.Rgba8);
        for (var x = 0; x < dot; x++)
            image.SetPixel(x, 0, Colors.White);
        return ImageTexture.CreateFromImage(image);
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
