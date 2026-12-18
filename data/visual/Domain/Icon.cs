namespace LowAgeVisualData;

/// <summary>An image of the interface.</summary>
/// <param name="Image">The image drawn.</param>
public sealed record Icon(string Image) : Look(Image)
{
    /// <summary>For content whose icon is not drawn yet.</summary>
    public static Icon Placeholder => new("res://assets/icons/icon_ability_build.png");
}
