using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// The frames of a sprite's image (its frames side by side, see <see cref="LowAgeVisualData.Sprite.Frames"/>), each a
/// texture of its own, cut once per image and kept.
/// </summary>
public static class SpriteSheet
{
    private static readonly Dictionary<(string Image, int Frames), IReadOnlyList<Texture2D>> FramesByImage = new();

    public static IReadOnlyList<Texture2D> FramesOf(string image, int frames)
    {
        if (FramesByImage.TryGetValue((image, frames), out var cut))
            return cut;

        var texture = CachedResources.Load<Texture2D>(image);
        if (frames <= 1)
            return FramesByImage[(image, frames)] = [texture];

        var whole = texture.GetImage();
        var width = whole.GetWidth() / frames;
        cut = Enumerable.Range(0, frames)
            .Select(frame => (Texture2D)ImageTexture.CreateFromImage(
                whole.GetRegion(new Rect2I(frame * width, 0, width, whole.GetHeight()))))
            .ToList();
        return FramesByImage[(image, frames)] = cut;
    }
}
