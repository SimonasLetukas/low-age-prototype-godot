namespace LowAgeVisualData.Collections;

/// <summary>The visuals of the masks.</summary>
public static class MaskVisualsCollection
{
    public static List<MaskVisual> Get()
    {
        return
        [
            new MaskVisual(MaskId.Power, new TileLook("res://assets/sprites/tiles/mask.png", TileLayoutId.Edges),
                Tint: "#9fe8ff"),
        ];
    }
}
