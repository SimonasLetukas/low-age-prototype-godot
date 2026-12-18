using LowAgeCommon;
using LowAgeCommon.Extensions;
using Newtonsoft.Json;

namespace LowAgeVisualData;

[JsonConverter(typeof(VisualIdJsonConverter<TileLayoutId>))]
public class TileLayoutId : Id
{
    public TileLayoutId(string value, bool addPrefix = false) : base(addPrefix ? $"layout-{value}" : value)
    {
    }

    /// <summary>The standard layout: a block of 4x4 edge tiles, with the centre tiles in the rows below.</summary>
    public static TileLayoutId Edges => new(nameof(Edges).ToKebabCase(), true);

    /// <summary>Only centre tiles, for what covers the ground without edges.</summary>
    public static TileLayoutId Fill => new(nameof(Fill).ToKebabCase(), true);

    /// <summary>Tiles which stand alone, whatever is next to them.</summary>
    public static TileLayoutId Single => new(nameof(Single).ToKebabCase(), true);

    /// <summary>A column of four tiles with their lines at the top and the bottom corner.</summary>
    public static TileLayoutId Walkway => new(nameof(Walkway).ToKebabCase(), true);
}
