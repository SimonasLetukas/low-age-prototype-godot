using LowAgeCommon;

namespace LowAgeVisualData.Collections;

/// <summary>The visuals of the doodads.</summary>
public static class DoodadVisualsCollection
{
    public static List<EntityVisual> Get()
    {
        return
        [
            new EntityVisual(
                Id: DoodadId.ShamanWondrousGoo,
                Look: new Sprite("res://assets/sprites/structures/uee/wall bottom indexed 1x1.png",
                    Anchor: new Vector2Int(0, 0))), // TODO

            new EntityVisual(
                Id: DoodadId.PyreCargo,
                Look: new Sprite("res://assets/sprites/structures/uee/wall bottom indexed 1x1.png",
                    Anchor: new Vector2Int(0, 0))), // TODO

            new EntityVisual(
                Id: DoodadId.PyreFlames,
                Look: new Sprite("res://assets/sprites/structures/uee/wall bottom indexed 1x1.png",
                    Anchor: new Vector2Int(0, 0))), // TODO

            new EntityVisual(
                Id: DoodadId.CannonHeatUpDangerZone,
                Look: new Sprite("res://assets/sprites/structures/uee/wall bottom indexed 1x1.png",
                    Anchor: new Vector2Int(0, 0))), // TODO

            new EntityVisual(
                Id: DoodadId.RadarResonatingSweep,
                Look: new Sprite("res://assets/sprites/structures/uee/wall bottom indexed 1x1.png",
                    Anchor: new Vector2Int(0, 0))), // TODO

            new EntityVisual(
                Id: DoodadId.RadarRedDot,
                Look: new Sprite("res://assets/sprites/structures/uee/wall bottom indexed 1x1.png",
                    Anchor: new Vector2Int(0, 0))), // TODO

            new EntityVisual(
                Id: DoodadId.VesselFortification,
                Look: new Sprite("res://assets/sprites/structures/uee/wall bottom indexed 1x1.png",
                    Anchor: new Vector2Int(0, 0))), // TODO

            new EntityVisual(
                Id: DoodadId.OmenRendition,
                Look: new Sprite("res://assets/sprites/structures/uee/wall bottom indexed 1x1.png",
                    Anchor: new Vector2Int(0, 0))), // TODO
        ];
    }
}
