using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core.Rules;

/// <summary>
/// An entity condition (<see cref="Data.EntityCondition"/>): the entities of its blueprint among its targets, counted
/// against the amount required; on a tile, those on it at its level and the one providing a high-ground tile.
/// </summary>
public class EntityConditionTests : GameTestBed
{
    private bool Valid(Data.EntityCondition condition, params ITarget[] targets)
        => ValidationHandler.Validate([new Validator([condition])], Sut.Resources, Sut.Research, Content)
            .With(targets)
            .WithEntitiesOn(Sut.Map!.Grid.EntitiesOn)
            .Handle()
            .IsValid;

    private LowAgeCore.Tile TileAt(int x, int y, bool high = false)
        => Sut.Map!.Grid.GetTile(new Vector2Int(x, y), high)!;

    private static Data.EntityCondition Exists(EntityId id, int amount = 1) => new(ConditionFlag.Exists, id, amount);

    private static Data.EntityCondition DoesNotExist(EntityId id, int amount = 1)
        => new(ConditionFlag.DoesNotExist, id, amount);

    [Fact]
    public void OnATile_ShouldCountTheEntitiesOccupyingIt_AtItsLevel()
    {
        var unit = PlacedUnit(CoreTestData.Uee, at: new Vector2Int(1, 1));

        Valid(Exists(unit.Blueprint.Id), TileAt(1, 1)).Should().BeTrue();
        Valid(Exists(unit.Blueprint.Id), TileAt(2, 1)).Should().BeFalse("nobody stands there");
        Valid(DoesNotExist(unit.Blueprint.Id), TileAt(2, 1)).Should().BeTrue();
        Valid(DoesNotExist(unit.Blueprint.Id), TileAt(1, 1)).Should().BeFalse();
    }

    [Fact]
    public void OnAHighGroundTile_ShouldCountTheStructureProvidingIt()
    {
        var tower = HighGroundStructure(new Vector2Int(2, 2), Vector2Int.One, ascendable: false);

        Valid(Exists(tower.Blueprint.Id), TileAt(2, 2, high: true)).Should().BeTrue("its high ground is the tower's");
        Valid(Exists(tower.Blueprint.Id), TileAt(3, 2)).Should().BeFalse();
        ValidationHandler.Validate([new Validator([Exists(tower.Blueprint.Id)])], Sut.Resources, Sut.Research, Content)
            .With([TileAt(2, 2, high: true)]).Handle().IsValid
            .Should().BeFalse("without the entities on tiles given, only a tile's occupants count");
    }

    [Fact]
    public void TheAmountRequired_ShouldCountEachEntityOnce_AcrossTheTargets()
    {
        var first = PlacedUnit(CoreTestData.Uee, at: new Vector2Int(1, 1));
        PlacedUnit(CoreTestData.Uee, at: new Vector2Int(2, 1));
        var id = first.Blueprint.Id;

        Valid(Exists(id, amount: 2), TileAt(1, 1), TileAt(2, 1)).Should().BeTrue();
        Valid(Exists(id, amount: 2), TileAt(1, 1), TileAt(1, 1)).Should().BeFalse("the same unit twice is one");
        Valid(DoesNotExist(id, amount: 2), TileAt(1, 1)).Should().BeTrue("fewer than two");
    }

    [Fact]
    public void OnAnEntity_ShouldCountTheEntityItself()
    {
        var unit = PlacedUnit(CoreTestData.Uee, at: new Vector2Int(1, 1));

        Valid(Exists(unit.Blueprint.Id), unit).Should().BeTrue();
        Valid(Exists(new UnitId("test-other")), unit).Should().BeFalse();
    }
}
