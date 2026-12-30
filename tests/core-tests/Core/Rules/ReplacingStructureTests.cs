using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core.Rules;

/// <summary>
/// Whether a structure could take another entity's place (<see cref="LowAgeCore.GameMap.CanStandOn(Data.Structure,
/// Vector2Int, IsometricRotation, LowAgeCore.Entity?)"/>), on an 8×8 grass map.
/// </summary>
public class ReplacingStructureTests : GameTestBed
{
    private static readonly Data.Structure Wide = TestBlueprints.Structure("test-wide", size: new Vector2Int(3, 2));

    private readonly LowAgeCore.Actor _old;

    public ReplacingStructureTests()
    {
        _old = ReadyActor(Big, CoreTestData.Uee, new Vector2Int(2, 2));
    }

    private bool Fits(Data.Structure structure, IsometricRotation rotation = IsometricRotation.BottomRight,
        Vector2Int? at = null) => Sut.Map!.CanStandOn(structure, at ?? _old.PrimaryPosition, rotation, _old);

    [Fact]
    public void TheReplacedOnesTiles_ShouldBeFreeForIt_AndForNobodyElse()
    {
        Fits(Big).Should().BeTrue();
        Sut.Map!.CanStandOn(Big, _old.PrimaryPosition, IsometricRotation.BottomRight).Should()
            .BeFalse("it would stand on the old one, which it doesn't replace");
    }

    [Theory]
    [InlineData(4, 2, false, true)]
    [InlineData(2, 4, true, false)]
    public void ALargerOne_ShouldNeedItsFurtherTilesFree_TurnedAsItIs(int x, int y, bool fits, bool fitsTurned)
    {
        Fits(Wide).Should().BeTrue();
        Fits(Wide, IsometricRotation.BottomLeft).Should().BeTrue();

        PlacedUnit(CoreTestData.Uee, at: new Vector2Int(x, y));

        Fits(Wide).Should().Be(fits);
        Fits(Wide, IsometricRotation.BottomLeft).Should().Be(fitsTurned, "it reaches the other way");
    }

    [Fact]
    public void ItShouldNotStand_OffTheMap_OnMountains_OnHighGround_NorOnHeldTiles()
    {
        Fits(Wide, at: new Vector2Int(6, 6)).Should().BeFalse("off the map");

        HighGroundStructure(new Vector2Int(4, 2), Vector2Int.One, ascendable: false);
        Fits(Wide).Should().BeFalse("a rampart stands there");

        Sut.CreateMap(new Vector2Int(MapSize, MapSize), View).Initialize(GrassTiles(MapSize)
            .Select(tile => tile.Item1.Equals(new Vector2Int(4, 3)) ? (tile.Item1, TileId.Mountains) : tile).ToList());
        Fits(Big).Should().BeTrue();
        Fits(Wide).Should().BeFalse("a mountain");
        Fits(Small, at: new Vector2Int(4, 3)).Should().BeFalse("nobody stands there either");
        _old.PrimaryPosition = new Vector2Int(3, 2);
        Fits(Big).Should().BeTrue("the one it replaces stands on that mountain");
    }

    [Fact]
    public void AUnitOnTopOfTheReplacedOne_ShouldBeInTheWay()
    {
        var tower = HighGroundStructure(new Vector2Int(5, 5), Vector2Int.One, ascendable: true);
        Sut.Map!.CanStandOn(Small, tower.PrimaryPosition, tower.Rotation, tower).Should().BeTrue("its own high ground");

        PlacedUnit(CoreTestData.Uee, at: tower.PrimaryPosition, onHighGround: true);

        Sut.Map.CanStandOn(Small, tower.PrimaryPosition, tower.Rotation, tower).Should().BeFalse();
    }
}
