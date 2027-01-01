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

            // Three frames of 16x16 side by side, the flames rising from the front half of the tile's diamond
            new EntityVisual(
                Id: DoodadId.PyreFlames,
                Look: new Sprite("res://assets/sprites/doodads/pyre flames indexed 1x1.png",
                    Anchor: new LowAgeCommon.Vector2Int(8, 13), Frames: 3, FrameSeconds: 0.15f, Opacity: 0.45f,
                    Appear: new Transition(TransitionKind.Fade, Steps: 1, TransitionEasing.Out),
                    Disappear: new Transition(TransitionKind.Fade, Steps: 2, TransitionEasing.In))),

            // Four frames of 16x8 side by side, a tile's diamond: rings of heat closing in on its centre, over whoever
            // stands there, so they see it coming
            new EntityVisual(
                Id: DoodadId.CannonHeatUpDangerZone,
                Look: new Sprite("res://assets/sprites/doodads/cannon heat up indexed 1x1.png",
                    Anchor: new LowAgeCommon.Vector2Int(8, 4), Frames: 4, FrameSeconds: 0.2f, Opacity: 0.6f,
                    Appear: new Transition(TransitionKind.Fade, Steps: 1, TransitionEasing.Out),
                    Disappear: new Transition(TransitionKind.Fade, Steps: 1, TransitionEasing.In)),
                ArrowFromCreator: true, AboveMapOverlays: true),

            new EntityVisual(
                Id: DoodadId.RadarResonatingSweep,
                Look: new Patch(
                    new TileLook("res://assets/sprites/tiles/sweep.png", TileLayoutId.Edges),
                    Appear: new Transition(TransitionKind.RadialReveal, Steps: 3, TransitionEasing.Out),
                    Disappear: new Transition(TransitionKind.Fade, Steps: 2, TransitionEasing.In))),

            // Four frames of 16x8 side by side, a tile's diamond: a dot with a ring going out from it, above the fog
            new EntityVisual(
                Id: DoodadId.RadarRedDot,
                Look: new Sprite("res://assets/sprites/doodads/radar red dot indexed 1x1.png",
                    Anchor: new LowAgeCommon.Vector2Int(8, 4), Frames: 4, FrameSeconds: 0.25f, Opacity: 0.6f,
                    Appear: new Transition(TransitionKind.Fade, Steps: 1, TransitionEasing.Out),
                    Disappear: new Transition(TransitionKind.Fade, Steps: 1, TransitionEasing.In)),
                AboveMapOverlays: true),

            new EntityVisual(
                Id: DoodadId.VesselFortification,
                Look: new Patch(
                    new TileLook("res://assets/sprites/tiles/fortification.png", TileLayoutId.Edges),
                    Appear: new Transition(TransitionKind.RadialReveal, Steps: 3, TransitionEasing.Out),
                    Disappear: new Transition(TransitionKind.Fade, Steps: 2, TransitionEasing.In),
                    Search: EffectId.Vessel.FortifySearch)),

            new EntityVisual(
                Id: DoodadId.OmenRendition,
                Look: new Likeness("res://assets/icons/icon_ability_rendition.png", Opacity: 0.55f,
                    Appear: new Transition(TransitionKind.Fade, Steps: 2, TransitionEasing.Out),
                    Disappear: new Transition(TransitionKind.Fade, Steps: 2, TransitionEasing.In))),
        ];
    }
}
