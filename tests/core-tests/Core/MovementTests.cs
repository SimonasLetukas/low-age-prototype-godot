using FluentAssertions;
using LowAgeCommon;
using MultipurposePathfinding;

namespace LowAgeTests.Core;

using Tile = LowAgeCore.Tile;

/// <summary>
/// Core movement rules: the cost of a path and moving a unit along it.
/// </summary>
public class MovementTests
{
    private const int Plain = 0;
    private const int Swamp = 1;

    private static readonly Configuration Weights = new()
    {
        TerrainWeights = new Dictionary<int, float> { [Plain] = 1f, [Swamp] = 2f, [-1] = float.PositiveInfinity,
            [-2] = 1f }
    };

    private readonly TileGrid _grid = new(new Vector2Int(5, 5), TestContent.DefaultTiles);

    private Tile At(int x, int y, int terrain = Plain, bool highGround = false)
    {
        var position = new Vector2Int(x, y);
        if (_grid.GetTile(position, false) is null)
            _grid.AddGroundTile(position, terrain == Swamp ? TileId.Marsh : TileId.Grass);
        _grid.SetPoint(new Point
        {
            Id = x * 5 + y, Position = position, HighGroundAscensionLevel = 0, IsHighGround = highGround,
            Configuration = Weights, OriginalTerrainIndex = terrain
        });
        // The point (with its high ground flag) is set on the low ground tile, which is enough for movement
        return _grid.GetTile(position, false)!;
    }

    private static LowAgeCore.Unit Soldier(int movement)
    {
        List<Data.Stat> stats =
        [
            new Data.CombatStat(10, true, StatType.Health),
            new Data.CombatStat(movement, true, StatType.Movement, allowsOverflow: true),
        ];
        var unitBlueprint = new Data.Unit(new UnitId("test-unit"), "test-unit", "", stats,
            FactionId.Uee, [], [], 1);
        return new LowAgeCore.Unit(unitBlueprint, CoreTestData.Uee, Guid.NewGuid());
    }

    [Fact]
    public void CostOf_ShouldWeighEachStepByTheTileItEnters_AndDiagonalsBySquareRootOfTwo()
    {
        var path = new List<Tile> { At(0, 0), At(1, 0, Swamp), At(2, 1) };

        MovementRules.CostOf(path).Should().BeApproximately(2f + MovementRules.DiagonalCost, 0.0001f);
        MovementRules.CostOf([At(0, 0)]).Should().Be(0f);
    }

    [Fact]
    public void Move_ShouldSpendMovement_EndOnTheLastTile_AndKeepMovingWhileAtLeastOneIsLeft()
    {
        var sut = Soldier(movement: 4);
        sut.RestoreMovement();
        sut.Movement.CurrentAmount.Should().Be(4.5f, "restored to the maximum plus the search increment");

        var spent = sut.Move([At(0, 0), At(1, 0), At(2, 0)]);

        spent.Should().Be(2f);
        sut.Movement.CurrentAmount.Should().Be(2.5f);
        sut.PrimaryPosition.Should().Be(new Vector2Int(2, 0));
        sut.ActionEconomy.CanMove.Should().BeTrue();

        sut.Move([At(2, 0), At(3, 0, Swamp)]);
        sut.ActionEconomy.CanMove.Should().BeFalse("only 0.5 movement is left");
    }

    [Fact]
    public void ASlow_ShouldLeaveAtMostTheLoweredMaximum_PlusTheIncrement_AlsoWhenMovingInParts()
    {
        var sut = Soldier(movement: 5);
        sut.RestoreMovement();
        var slow = new StatModification(Change.MultiplyMax, 0.6f, StatType.Movement);

        sut.Movement.Apply(slow, applyToBaseValue: false);
        sut.Movement.CurrentAmount.Should().Be(3.5f, "slowed after it was restored: 3 and the search increment");
        sut.Move([At(0, 0), At(1, 0), At(2, 0)]);
        sut.Movement.CurrentAmount.Should().Be(1.5f, "a move is spent from what was left while slowed");
        sut.Move([At(2, 0), At(3, 0)]);
        sut.ActionEconomy.CanMove.Should().BeFalse("only the search increment is left");

        sut.Movement.Remove(slow);
        sut.Movement.CurrentAmount.Should().Be(0.5f, "what the slow took doesn't come back once it moved");
    }

    [Fact]
    public void ASlowThatEndsBeforeTheUnitMoves_ShouldGiveItsMovementBack()
    {
        var sut = Soldier(movement: 5);
        var slow = new StatModification(Change.SubtractMax, 2, StatType.Movement);
        sut.RestoreMovement();
        sut.Movement.Apply(slow, applyToBaseValue: false);

        sut.Movement.Remove(slow);

        sut.Movement.CurrentAmount.Should().Be(5.5f);
    }

    [Fact]
    public void RestoringASlowedUnit_ShouldGiveTheLoweredMaximum_PlusTheIncrement()
    {
        var sut = Soldier(movement: 5);
        sut.Movement.Apply(new StatModification(Change.SubtractMax, 2, StatType.Movement), applyToBaseValue: false);

        sut.RestoreMovement();

        sut.Movement.CurrentAmount.Should().Be(3.5f);
    }

    [Fact]
    public void Move_ShouldPutTheUnitOnHighGround_WhenTheLastTileIsHighGround()
    {
        var sut = Soldier(movement: 4);
        sut.RestoreMovement();

        sut.Move([At(0, 0), At(1, 1, highGround: true)]);
        sut.IsPointOnHighGround.Should().BeTrue();

        sut.Move([At(1, 1, highGround: true), At(2, 2)]);
        sut.IsPointOnHighGround.Should().BeFalse();
    }

    [Fact]
    public void CostOf_ShouldWeighEachStepByItsGivenWeight_WhenThereAreStepWeights()
    {
        var path = new List<Tile> { At(0, 0, highGround: true), At(1, 0), At(2, 1, Swamp) };

        MovementRules.CostOf(path, [2f, 2 * MovementRules.DiagonalCost])
            .Should().BeApproximately(2f + 4 * MovementRules.DiagonalCost, 0.0001f, "a climb down, then a step");
    }

    [Fact]
    public void Climbing_ShouldTakeTheCheapestCostInEachDirection_AndNoneWhereNothingAllowsIt()
    {
        MovementRules.Climbing([]).Should().Be(LowHighGroundConnector.Default);
        MovementRules.Climbing([new ClimbingModification(null, 3), new ClimbingModification(null, 1)])
            .Should().Be(new LowHighGroundConnector(int.MaxValue, 1));
        MovementRules.Climbing([new ClimbingModification(5, null), new ClimbingModification(null, 2)])
            .Should().Be(new LowHighGroundConnector(5, 2));
    }

    [Fact]
    public void ClimbingConnectors_ShouldHaveEveryCombinationTheContentAllows_DefaultFirst()
    {
        var content = new TestContent().With(
            new Data.Buff(new BehaviourId("test-down"), "", "",
                initialModifications: [new ClimbingModification(null, 1)]),
            new Data.Buff(new BehaviourId("test-up"), "", "",
                initialModifications: [new ClimbingModification(4, null)])).Build();

        var connectors = MovementRules.ClimbingConnectors(content);

        connectors.First().Should().Be(LowHighGroundConnector.Default);
        connectors.Should().BeEquivalentTo([
            LowHighGroundConnector.Default, new LowHighGroundConnector(int.MaxValue, 1),
            new LowHighGroundConnector(4, int.MaxValue), new LowHighGroundConnector(4, 1)
        ]);
        MovementRules.ClimbingConnectors(new TestContent().Build()).Should().Equal(LowHighGroundConnector.Default);
    }
}
