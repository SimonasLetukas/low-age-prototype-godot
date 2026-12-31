using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core;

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
    private static readonly Data.Search UnitsAlongTheSide = new(new EffectId("test-units-along-the-side"),
        new Line(1, 0), SearchHeight.OnlyLowGround, [new SpecificFlag(FilterFlag.Unit)], target: Location.Point);
    private static readonly Data.Search UnitsAhead = new(new EffectId("test-units-ahead"),
        new Line(1, 0), SearchHeight.OnlyLowGround, [new SpecificFlag(FilterFlag.Unit)], target: Location.Self);
    private static readonly Data.Search OneSide = new(new EffectId("test-one-side"),
        new Custom([new Area(1, 0, 1, 1)]), SearchHeight.OnlyLowGround, [], target: Location.Self);
    private static readonly Data.Damage NoSearch = new(new EffectId("test-no-search"), DamageType.Pure,
        new Data.Amount(flat: 1));

    private readonly Game _game = new(new TestContent()
        .With(Soldier)
        .With(Puddle)
        .With(Growth, Haste)
        .With(EnemyUnitsNear, NoSearch, UnitsAlongTheSide, UnitsAhead, OneSide)
        .Build(), [CoreTestData.Uee, CoreTestData.Revelators], CoreTestData.Uee);

    public AreasTests()
    {
        _game.CreateMap(new Vector2Int(MapSize, MapSize), new FakeMapView()).Initialize(IterateVector2Int
            .Positions(new Vector2Int(MapSize, MapSize)).Select(position => (position, TileId.Grass)).ToList());
    }

    private static IEnumerable<Vector2Int> PositionsOf(IEnumerable<Tile> tiles) => tiles.Select(tile => tile.Position);

    [Fact]
    public void ADoodad_ShouldCoverItsOwnSize_OrTheSizeABehaviourGivesIt_CutAtTheMapsEdge()
    {
        PositionsOf(_game.Areas.OfEntity(Puddle.Id, new Vector2Int(4, 4), false)).Should().Equal(new Vector2Int(4, 4));
        PositionsOf(_game.Areas.OfEntity(Puddle.Id, new Vector2Int(4, 4), false, Growth.Id)).Should()
            .BeEquivalentTo(new Area(3, 3, 3, 3).ToList());
        PositionsOf(_game.Areas.OfEntity(Puddle.Id, new Vector2Int(0, 4), false, Growth.Id)).Should()
            .BeEquivalentTo(new Area(0, 3, 2, 3).ToList());
        PositionsOf(_game.Areas.OfEntity(Puddle.Id, new Vector2Int(4, 4), false, Haste.Id)).Should()
            .Equal([new Vector2Int(4, 4)], "the behaviour changes no size");
    }

    [Fact]
    public void AShape_ShouldCoverItsPositionsAroundTheTile()
        => PositionsOf(_game.Areas.OfShape(new Circle(1), new Vector2Int(4, 4), false)).Should().BeEquivalentTo(
            new Circle(1).ToPositions(new Vector2Int(4, 4), new Vector2Int(MapSize, MapSize)));

    [Fact]
    public void ASearch_ShouldLookAroundTheTile_AndFindWhatItsFiltersAccept()
    {
        var enemy = Placed(CoreTestData.Revelators, 4, 5);
        Placed(CoreTestData.Uee, 3, 4);
        Placed(CoreTestData.Revelators, 7, 7);

        var (searched, found) = _game.Areas.OfSearch(EnemyUnitsNear.Id, new Vector2Int(4, 4), Vector2Int.One,
            CoreTestData.Uee, null);

        PositionsOf(searched).Should().BeEquivalentTo(
            new Circle(1).ToPositions(new Vector2Int(4, 4), new Vector2Int(MapSize, MapSize)));
        found.Should().Equal(enemy);
    }

    [Fact]
    public void ALineSearch_ShouldBeLaidFromWhoAimsItTowardsTheTile_AlongTheirSide()
    {
        var soldier = Placed(CoreTestData.Uee, 2, 2);
        var enemy = Placed(CoreTestData.Revelators, 3, 2);

        var (searched, found) = _game.Areas.OfSearch(UnitsAlongTheSide.Id, new Vector2Int(3, 2), Vector2Int.One,
            CoreTestData.Uee, soldier);

        PositionsOf(searched).Should().Equal(new Vector2Int(3, 2));
        found.Should().Equal(enemy);
        _game.Areas.IsLaidFromInitiator(UnitsAlongTheSide.Id, CoreTestData.Uee, soldier).Should()
            .BeTrue("its place is where it looks");
        _game.Areas.IsLaidFromInitiator(UnitsAlongTheSide.Id, CoreTestData.Uee, null).Should()
            .BeFalse("nobody to lay it from");
        _game.Areas.IsLaidFromInitiator(UnitsAhead.Id, CoreTestData.Uee, soldier).Should()
            .BeFalse("a line searched at its initiator goes along their facing");
        _game.Areas.IsLaidFromInitiator(EnemyUnitsNear.Id, CoreTestData.Uee, soldier).Should().BeFalse();
    }

    [Fact]
    public void ASearchAroundAnActor_ShouldTurnWithIt()
    {
        var soldier = Placed(CoreTestData.Uee, 4, 4);
        var before = PositionsOf(_game.Areas.OfSearchAround(soldier, OneSide.Id).Searched).Single();

        soldier.RotateClockwise();

        before.Should().Be(new Vector2Int(5, 4));
        PositionsOf(_game.Areas.OfSearchAround(soldier, OneSide.Id).Searched).Should().Equal(new Vector2Int(4, 5));
    }

    [Fact]
    public void AnEffectThatIsNoSearch_ShouldCoverNothing()
    {
        var (searched, found) = _game.Areas.OfSearch(NoSearch.Id, new Vector2Int(4, 4), Vector2Int.One, CoreTestData.Uee,
            null);

        searched.Should().BeEmpty();
        found.Should().BeEmpty();
    }

    [Fact]
    public void ACentreOffTheMap_ShouldCoverWhatOfTheAreaIsOnIt()
        => PositionsOf(_game.Areas.OfEntity(Puddle.Id, new Vector2Int(-1, 4), false, Growth.Id)).Should()
            .BeEquivalentTo(new Area(0, 3, 1, 3).ToList());

    private LowAgeCore.Unit Placed(Player player, int x, int y)
    {
        var unit = (LowAgeCore.Unit)_game.Entities.Create(Soldier, player, Guid.NewGuid());
        unit.ForceCandidate(new Vector2Int(x, y), 1);
        unit.TryPlace();
        return unit;
    }
}
