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
                Look: new Patch(
                    new TileLook("res://assets/sprites/tiles/goo.png", TileLayoutId.Edges, Centres: 4,
                        Weights: [4, 1, 1, 1]),
                    Appear: new Transition(TransitionKind.RadialReveal, Steps: 2, TransitionEasing.Out),
                    Resize: new Transition(TransitionKind.RadialReveal, Steps: 3),
                    Disappear: new Transition(TransitionKind.RadialReveal, Steps: 2, TransitionEasing.In))),

            // The cargo's layer of Pyre's sprite (a 20x16 canvas, the box in its top left), anchored at the box's foot
            new EntityVisual(
                Id: DoodadId.PyreCargo,
                Look: new Sprite("res://assets/sprites/units/revs/pyre cargo_part indexed 1x1.png",
                    Anchor: new LowAgeCommon.Vector2Int(5, 8))),

            new EntityVisual(
                Id: DoodadId.PyreFlames,
                Look: Patch.Placeholder),

            new EntityVisual(
                Id: DoodadId.CannonHeatUpDangerZone,
                Look: Patch.Placeholder),

            new EntityVisual(
                Id: DoodadId.RadarResonatingSweep,
                Look: Patch.Placeholder),

            new EntityVisual(
                Id: DoodadId.RadarRedDot,
                Look: Patch.Placeholder),

            new EntityVisual(
                Id: DoodadId.VesselFortification,
                Look: Patch.Placeholder),

            new EntityVisual(
                Id: DoodadId.OmenRendition,
                Look: Patch.Placeholder),
        ];
    }
}
