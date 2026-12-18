using LowAgeCommon;

namespace LowAgeVisualData.Collections;

/// <summary>The visuals of the structures.</summary>
public static class StructureVisualsCollection
{
    public static List<EntityVisual> Get()
    {
        return
        [
            new EntityVisual(
                Id: StructureId.Citadel,
                Look: new Sprite("res://assets/sprites/structures/revs/boss post front indexed 2x3.png",
                    Anchor: new Vector2Int(30, 22)),
                BackSide: new Sprite("res://assets/sprites/structures/revs/boss post back indexed 2x3.png",
                    Anchor: new Vector2Int(14, 14)),
                Flattened: new Sprite("res://assets/sprites/structures/revs/boss post bottom indexed 2x3.png",
                    Anchor: new Vector2Int(28, 15))),

            new EntityVisual(
                Id: StructureId.Hut,
                Look: new Sprite("res://assets/sprites/structures/revs/collectors hut indexed 2x2.png",
                    Anchor: new Vector2Int(15, 14))),

            new EntityVisual(
                Id: StructureId.Obelisk,
                Look: new Sprite("res://assets/sprites/structures/revs/obelisk indexed 2x2 or 1x1.png",
                    Anchor: new Vector2Int(8, 29))),

            new EntityVisual(
                Id: StructureId.Shack,
                Look: new Sprite("res://assets/sprites/structures/revs/shack indexed 1x1.png",
                    Anchor: new Vector2Int(7, 11))),

            new EntityVisual(
                Id: StructureId.Smith,
                Look: new Sprite("res://assets/sprites/structures/revs/smith indexed 1x2.png",
                    Anchor: new Vector2Int(12, 10))),

            new EntityVisual(
                Id: StructureId.Fletcher,
                Look: new Sprite("res://assets/sprites/structures/revs/fletchery indexed 2x2.png",
                    Anchor: new Vector2Int(15, 14))),

            new EntityVisual(
                Id: StructureId.Alchemy,
                Look: new Sprite("res://assets/sprites/structures/revs/alchemy indexed 2x3.png",
                    Anchor: new Vector2Int(16, 17))),

            new EntityVisual(
                Id: StructureId.Depot,
                Look: new Sprite("res://assets/sprites/structures/revs/depot indexed 2x2.png",
                    Anchor: new Vector2Int(14, 20))),

            new EntityVisual(
                Id: StructureId.Workshop,
                Look: new Sprite("res://assets/sprites/structures/revs/workshop indexed 2x2.png",
                    Anchor: new Vector2Int(11, 18))),

            new EntityVisual(
                Id: StructureId.Outpost,
                Look: new Sprite("res://assets/sprites/structures/revs/outpost indexed 1x1.png",
                    Anchor: new Vector2Int(8, 17)),
                Flattened: new Sprite("res://assets/sprites/structures/revs/outpost bottom indexed 1x1.png",
                    Anchor: new Vector2Int(6, 6))),

            new EntityVisual(
                Id: StructureId.Barricade,
                Look: new Sprite("res://assets/sprites/structures/revs/barricade front indexed 2x1.png",
                    Anchor: new Vector2Int(12, 16)),
                BackSide: new Sprite("res://assets/sprites/structures/revs/barricade back indexed 2x1.png",
                    Anchor: new Vector2Int(15, 11))),

            new EntityVisual(
                Id: StructureId.BatteryCore,
                Look: new Sprite("res://assets/sprites/structures/uee/core low 3 indexed 3x3.png",
                    Anchor: new Vector2Int(19, 10))),

            new EntityVisual(
                Id: StructureId.FusionCore,
                Look: new Sprite("res://assets/sprites/structures/uee/core mid 3 indexed 3x3.png",
                    Anchor: new Vector2Int(17, 13))),

            new EntityVisual(
                Id: StructureId.CelestiumCore,
                Look: new Sprite("res://assets/sprites/structures/uee/core top 3 indexed 3x3.png",
                    Anchor: new Vector2Int(15, 19))),

            new EntityVisual(
                Id: StructureId.Collector,
                Look: new Sprite("res://assets/sprites/structures/uee/collector1 indexed 2x2.png",
                    Anchor: new Vector2Int(9, 15))),

            new EntityVisual(
                Id: StructureId.Extractor,
                Look: new Sprite("res://assets/sprites/structures/uee/extractor3 indexed 2x2.png",
                    Anchor: new Vector2Int(11, 17))),

            new EntityVisual(
                Id: StructureId.PowerPole,
                Look: new Sprite("res://assets/sprites/structures/uee/pole3 indexed 1x1.png",
                    Anchor: new Vector2Int(4, 17))),

            new EntityVisual(
                Id: StructureId.Temple,
                Look: new Sprite("res://assets/sprites/structures/uee/faith indexed 2x2 or 1x2.png",
                    Anchor: new Vector2Int(9, 19))),

            new EntityVisual(
                Id: StructureId.MilitaryBase,
                Look: new Sprite("res://assets/sprites/structures/uee/military base indexed 1x2.png",
                    Anchor: new Vector2Int(12, 11)),
                BackSide: new Sprite("res://assets/sprites/structures/uee/military base indexed 1x2.png",
                    Anchor: new Vector2Int(5, 7))),

            new EntityVisual(
                Id: StructureId.Factory,
                Look: new Sprite("res://assets/sprites/structures/uee/factory front indexed 3x2.png",
                    Anchor: new Vector2Int(25, 26)),
                BackSide: new Sprite("res://assets/sprites/structures/uee/factory back indexed 3x2.png",
                    Anchor: new Vector2Int(8, 14))),

            new EntityVisual(
                Id: StructureId.Laboratory,
                Look: new Sprite("res://assets/sprites/structures/uee/lab front indexed 3x3.png",
                    Anchor: new Vector2Int(22, 25)),
                BackSide: new Sprite("res://assets/sprites/structures/uee/lab back indexed 3x3.png",
                    Anchor: new Vector2Int(22, 25))),

            new EntityVisual(
                Id: StructureId.Armoury,
                Look: new Sprite("res://assets/sprites/structures/uee/armoury1 indexed 1x2.png",
                    Anchor: new Vector2Int(11, 8))),

            new EntityVisual(
                Id: StructureId.Wall,
                Look: new Sprite("res://assets/sprites/structures/uee/wall indexed 1x1.png",
                    Anchor: new Vector2Int(8, 20)),
                Flattened: new Sprite("res://assets/sprites/structures/uee/wall bottom indexed 1x1.png",
                    Anchor: new Vector2Int(8, 6))),

            new EntityVisual(
                Id: StructureId.Stairs,
                Look: new Sprite("res://assets/sprites/structures/uee/stairs front indexed 2x1.png",
                    Anchor: new Vector2Int(10, 21)),
                BackSide: new Sprite("res://assets/sprites/structures/uee/stairs back indexed 2x1.png",
                    Anchor: new Vector2Int(9, 15)),
                Flattened: new Sprite("res://assets/sprites/structures/uee/stairs bottom indexed 2x1.png",
                    Anchor: new Vector2Int(10, 5))),

            new EntityVisual(
                Id: StructureId.Gate,
                Look: new Sprite("res://assets/sprites/structures/uee/gate 0 indexed 1x4.png",
                    Anchor: new Vector2Int(20, 26)),
                Flattened: new Sprite("res://assets/sprites/structures/uee/gate bottom indexed 1x4.png",
                    Anchor: new Vector2Int(20, 12))),

            new EntityVisual(
                Id: StructureId.Watchtower,
                Look: new Sprite("res://assets/sprites/structures/uee/watchtower indexed 1x1.png",
                    Anchor: new Vector2Int(8, 27)),
                Flattened: new Sprite("res://assets/sprites/structures/uee/watchtower bottom indexed 1x1.png",
                    Anchor: new Vector2Int(8, 8))),

            new EntityVisual(
                Id: StructureId.Bastion,
                Look: new Sprite("res://assets/sprites/structures/uee/tower indexed 2x2.png",
                    Anchor: new Vector2Int(16, 23)),
                Flattened: new Sprite("res://assets/sprites/structures/uee/tower bottom indexed 2x2.png",
                    Anchor: new Vector2Int(12, 10))),
        ];
    }
}
