using LowAgeCommon;
using LowAgeCommon.Extensions;
using Newtonsoft.Json;

namespace LowAgeVisualData;

/// <summary>Something drawn on the map which no content defines.</summary>
[JsonConverter(typeof(VisualIdJsonConverter<LookId>))]
public class LookId : Id
{
    public LookId(string value, bool addPrefix = false) : base(addPrefix ? $"look-{value}" : value)
    {
    }

    /// <summary>Covers what the player hasn't revealed.</summary>
    public static LookId Fog => new(nameof(Fog).ToKebabCase(), true);

    /// <summary>Where a structure stands, in the flattened view.</summary>
    public static LookId Foundation => new(nameof(Foundation).ToKebabCase(), true);

    /// <summary>The walkable part of a structure's foundation.</summary>
    public static LookId WalkableFoundation => new(nameof(WalkableFoundation).ToKebabCase(), true);

    /// <summary>Where the selected or hovered unit can move.</summary>
    public static LookId Available => new(nameof(Available).ToKebabCase(), true);

    /// <summary>The way the selected unit would take.</summary>
    public static LookId Path => new(nameof(Path).ToKebabCase(), true);

    /// <summary>What a ranged attack or an ability can target.</summary>
    public static LookId TargetNormal => new(nameof(TargetNormal).ToKebabCase(), true);
    public static LookId TargetNormalHovering => new(nameof(TargetNormalHovering).ToKebabCase(), true);

    /// <summary>What a melee attack can target.</summary>
    public static LookId TargetMelee => new(nameof(TargetMelee).ToKebabCase(), true);
    public static LookId TargetMeleeHovering => new(nameof(TargetMeleeHovering).ToKebabCase(), true);

    /// <summary>
    /// What an ability or a behaviour will do: each area of a preview, drawn fainter the later it comes in the preview.
    /// </summary>
    public static LookId Preview => new(nameof(Preview).ToKebabCase(), true);
}
