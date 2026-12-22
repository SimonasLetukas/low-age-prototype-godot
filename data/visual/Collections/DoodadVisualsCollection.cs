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

            new EntityVisual(
                Id: DoodadId.PyreCargo,
                Look: Patch.Placeholder),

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
