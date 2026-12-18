using LowAgeCommon;

namespace LowAgeVisualData.Collections;

/// <summary>The visuals of the units.</summary>
public static class UnitVisualsCollection
{
    public static List<EntityVisual> Get()
    {
        return
        [
            new EntityVisual(
                Id: UnitId.Slave,
                Look: new Sprite("res://assets/sprites/units/revs/slave indexed 1x1.png",
                    Anchor: new Vector2Int(3, 14))),

            new EntityVisual(
                Id: UnitId.Leader,
                Look: new Sprite("res://assets/sprites/units/revs/leader indexed 1x1.png",
                    Anchor: new Vector2Int(10, 19))),

            new EntityVisual(
                Id: UnitId.Quickdraw,
                Look: new Sprite("res://assets/sprites/units/revs/quickdraw indexed 1x1.png",
                    Anchor: new Vector2Int(4, 17))),

            new EntityVisual(
                Id: UnitId.Gorger,
                Look: new Sprite("res://assets/sprites/units/revs/gorger indexed 1x1.png",
                    Anchor: new Vector2Int(8, 15))),

            new EntityVisual(
                Id: UnitId.Camou,
                Look: new Sprite("res://assets/sprites/units/revs/camou indexed 1x1.png",
                    Anchor: new Vector2Int(3, 17))),

            new EntityVisual(
                Id: UnitId.Shaman,
                Look: new Sprite("res://assets/sprites/units/revs/shaman indexed 1x1.png",
                    Anchor: new Vector2Int(5, 17))),

            new EntityVisual(
                Id: UnitId.Pyre,
                Look: new Sprite("res://assets/sprites/units/revs/pyre hauler_part indexed 1x1.png",
                    Anchor: new Vector2Int(10, 14))),

            new EntityVisual(
                Id: UnitId.BigBadBull,
                Look: new Sprite("res://assets/sprites/units/revs/big bad bull indexed 2x2.png",
                    Anchor: new Vector2Int(13, 23))),

            new EntityVisual(
                Id: UnitId.Mummy,
                Look: new Sprite("res://assets/sprites/units/revs/mummy indexed 1x1.png",
                    Anchor: new Vector2Int(6, 17))),

            new EntityVisual(
                Id: UnitId.Roach,
                Look: new Sprite("res://assets/sprites/units/revs/roach indexed 1x1.png",
                    Anchor: new Vector2Int(9, 8))),

            new EntityVisual(
                Id: UnitId.Parasite,
                Look: new Sprite("res://assets/sprites/units/revs/parasite indexed 1x1.png",
                    Anchor: new Vector2Int(5, 18))),

            new EntityVisual(
                Id: UnitId.Horrior,
                Look: new Sprite("res://assets/sprites/units/uee/horrior indexed 1x1.png",
                    Anchor: new Vector2Int(4, 16))),

            new EntityVisual(
                Id: UnitId.Marksman,
                Look: new Sprite("res://assets/sprites/units/uee/marksman indexed 1x1.png",
                    Anchor: new Vector2Int(4, 15))),

            new EntityVisual(
                Id: UnitId.Surfer,
                Look: new Sprite("res://assets/sprites/units/uee/surfer indexed 1x1.png",
                    Anchor: new Vector2Int(5, 12))),

            new EntityVisual(
                Id: UnitId.Mortar,
                Look: new Sprite("res://assets/sprites/units/uee/mortar 0 indexed 1x1.png",
                    Anchor: new Vector2Int(4, 21))),

            new EntityVisual(
                Id: UnitId.Hawk,
                Look: new Sprite("res://assets/sprites/units/uee/hawk indexed 1x1.png",
                    Anchor: new Vector2Int(3, 17))),

            new EntityVisual(
                Id: UnitId.Engineer,
                Look: new Sprite("res://assets/sprites/units/uee/engineer indexed 1x1.png",
                    Anchor: new Vector2Int(3, 15))),

            new EntityVisual(
                Id: UnitId.Cannon,
                Look: new Sprite("res://assets/sprites/units/uee/cannon indexed 2x2.png",
                    Anchor: new Vector2Int(14, 26))),

            new EntityVisual(
                Id: UnitId.Ballista,
                Look: new Sprite("res://assets/sprites/units/uee/ballista indexed 2x2.png",
                    Anchor: new Vector2Int(12, 8))),

            new EntityVisual(
                Id: UnitId.Radar,
                Look: new Sprite("res://assets/sprites/units/uee/radar indexed 1x1.png",
                    Anchor: new Vector2Int(6, 18))),

            new EntityVisual(
                Id: UnitId.Vessel,
                Look: new Sprite("res://assets/sprites/units/uee/vessel indexed 2x2.png",
                    Anchor: new Vector2Int(12, 20))),

            new EntityVisual(
                Id: UnitId.Omen,
                Look: new Sprite("res://assets/sprites/units/uee/omen indexed 1x1.png",
                    Anchor: new Vector2Int(8, 22))),
        ];
    }
}
