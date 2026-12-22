using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core;

using Doodad = LowAgeCore.Doodad;
using Tile = LowAgeCore.Tile;

public class AreasTests
{
    private const int MapSize = 8;

    private static readonly Data.Unit Soldier = TestBlueprints.Unit("test-soldier");
    private static readonly Data.Doodad Puddle = new(new DoodadId("test-puddle"), "", "");
    private static readonly Data.Buff Growth = new(new BehaviourId("test-growth"), "", "",
        initialModifications: [new SizeModification(Change.SetMax, 3)]);
    private static readonly Data.Buff Haste = new(new BehaviourId("test-haste"), "", "",
        initialModifications: [new StatModification(Change.AddMax, 1, StatType.Movement)]);
    private static readonly Data.Search EnemyUnitsNear = new(new EffectId("test-enemy-units-near"), new Circle(1),
        SearchHeight.OnlyLowGround, [new SpecificFlag(FilterFlag.Enemy), new SpecificFlag(FilterFlag.Unit)]);
    private static readonly Data.Damage NoSearch = new(new EffectId("test-no-search"), DamageType.Pure,
        new Data.Amount(flat: 1));

    private readonly Game _game = new(new TestContent()
        .With(Soldier)
        .With(Puddle)
        .With(Growth, Haste)
        .With(EnemyUnitsNear, NoSearch)
        .Build(), [CoreTestData.Uee, CoreTestData.Revelators], CoreTestData.Uee);

    public AreasTests()
    {
        _game.CreateMap(new Vector2Int(MapSize, MapSize), new FakeMapView()).Initialize(IterateVector2Int
            .Positions(new Vector2Int(MapSize, MapSize)).Select(position => (position, TileId.Grass)).ToList());
    }

    private Tile TileAt(int x, int y) => _game.Map!.Grid.GetTile(new Vector2Int(x, y), false)!;

    private static IEnumerable<Vector2Int> PositionsOf(IEnumerable<Tile> tiles) => tiles.Select(tile => tile.Position);

    [Fact]
    public void ADoodad_ShouldCoverItsOwnSize_OrTheSizeABehaviourGivesIt_CutAtTheMapsEdge()
    {
        PositionsOf(_game.Areas.OfEntity(Puddle.Id, TileAt(4, 4))).Should().Equal(new Vector2Int(4, 4));
        PositionsOf(_game.Areas.OfEntity(Puddle.Id, TileAt(4, 4), Growth.Id)).Should()
            .BeEquivalentTo(new Area(3, 3, 3, 3).ToList());
        PositionsOf(_game.Areas.OfEntity(Puddle.Id, TileAt(0, 4), Growth.Id)).Should()
            .BeEquivalentTo(new Area(0, 3, 2, 3).ToList());
        PositionsOf(_game.Areas.OfEntity(Puddle.Id, TileAt(4, 4), Haste.Id)).Should()
            .Equal([new Vector2Int(4, 4)], "the behaviour changes no size");
    }

    [Fact]
    public void AShape_ShouldCoverItsPositionsAroundTheTile()
        => PositionsOf(_game.Areas.OfShape(new Circle(1), TileAt(4, 4))).Should().BeEquivalentTo(
            new Circle(1).ToPositions(new Vector2Int(4, 4), new Vector2Int(MapSize, MapSize)));

    [Fact]
    public void ASearch_ShouldLookAroundTheTile_AndFindWhatItsFiltersAccept()
    {
        var enemy = Placed(CoreTestData.Revelators, 4, 5);
        Placed(CoreTestData.Uee, 3, 4);
        Placed(CoreTestData.Revelators, 7, 7);

        var (searched, found) = _game.Areas.OfSearch(EnemyUnitsNear.Id, TileAt(4, 4), Vector2Int.One,
            CoreTestData.Uee, null);

        PositionsOf(searched).Should().BeEquivalentTo(
            new Circle(1).ToPositions(new Vector2Int(4, 4), new Vector2Int(MapSize, MapSize)));
        found.Should().Equal(enemy);
    }

    [Fact]
    public void AnEffectThatIsNoSearch_ShouldCoverNothing()
    {
        var (searched, found) = _game.Areas.OfSearch(NoSearch.Id, TileAt(4, 4), Vector2Int.One, CoreTestData.Uee,
            null);

        searched.Should().BeEmpty();
        found.Should().BeEmpty();
    }

    [Fact]
    public void ADoodad_ShouldBePlacedAtItsCentre_WhateverItsSize()
    {
        var puddle = (Doodad)_game.Entities.Create(Puddle, CoreTestData.Uee, Guid.NewGuid());
        puddle.CreateAround(new Vector2Int(4, 4), new Vector2Int(MapSize, MapSize), null);
        puddle.Apply(new SizeModification(Change.SetMax, 3), applyToBaseValue: false);

        puddle.PrimaryPosition.Should().Be(new Vector2Int(3, 3));
        _game.Areas.PlacedTileOf(puddle).Should().Be(TileAt(4, 4));
    }

    private LowAgeCore.Unit Placed(Player player, int x, int y)
    {
        var unit = (LowAgeCore.Unit)_game.Entities.Create(Soldier, player, Guid.NewGuid());
        unit.ForceCandidate(new Vector2Int(x, y), 1);
        unit.TryPlace();
        return unit;
    }
}
