using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core.Rules;

/// <summary>
/// An entity's level (decided): on high ground while any tile it occupies is high ground
/// (<see cref="LowAgeCore.Entity.IsOnHighGround"/>), whatever its point's level
/// (<see cref="LowAgeCore.Entity.IsPointOnHighGround"/>); it falls only when its last high-ground tile goes.
/// </summary>
public class EntityLevelTests : GameTestBed
{
    private static readonly Data.Unit Huge = TestBlueprints.Unit("test-huge", size: 3, vision: 4, rangedAttack: 1,
        rangedDistance: 6);

    private static readonly Data.Unit LargeArcher = TestBlueprints.Unit("test-large-archer", size: 2, vision: 4,
        rangedAttack: 1, rangedDistance: 6);

    //   0123
    // 0 PPP.    a larger unit P whose point is on the low ground at (0, 0), or on the step: one of its tiles is the
    // 1 PPP.    step / at (1, 0) (a 1×1 ascendable high ground)
    // 2 PPP.
    [Theory]
    [InlineData(2, false)]
    [InlineData(2, true)]
    [InlineData(3, false)]
    [InlineData(3, true)]
    public void ALargerUnitPartlyOnAStep_ShouldBeOnHighGround_ForItsValidators_Vision_AndTheTilesBelowIt(int size,
        bool pointOnTheStep)
    {
        var step = HighGroundStructure(new Vector2Int(1, 0), Vector2Int.One, ascendable: true);
        var unit = Placed(size == 2 ? LargeArcher : Huge, pointOnTheStep ? new Vector2Int(1, 0) : Vector2Int.Zero,
            pointOnTheStep);

        unit.IsPointOnHighGround.Should().Be(pointOnTheStep);
        unit.IsOnHighGround.Should().BeTrue("its tile on the step is high ground");
        Valid(ConditionFlag.TargetIsHighGround, unit).Should().BeTrue();
        Valid(ConditionFlag.TargetIsLowGround, unit).Should().BeFalse();
        unit.GetVision()!.Value.From.Should().OnlyContain(source => source.OnHighGround, "it sees from high ground");
        unit.GetAttackTargetTiles(AttackType.Ranged, Sut.Map!)
            .Should().NotContain(tile => tile.Position.Equals(step.PrimaryPosition) && tile.IsHighGroundTile == false,
                "the step's structure is right below it");
    }

    [Fact]
    public void ALargerUnitBesideAStep_ShouldBeOnTheLowGround()
    {
        HighGroundStructure(new Vector2Int(2, 0), Vector2Int.One, ascendable: true);
        var unit = Placed(LargeArcher, Vector2Int.Zero, false);

        unit.IsOnHighGround.Should().BeFalse();
        Valid(ConditionFlag.TargetIsLowGround, unit).Should().BeTrue();
        unit.GetVision()!.Value.From.Should().OnlyContain(source => source.OnHighGround == false);
    }

    //   0123
    // 0 .ab.    a 2×2 unit on two high grounds side by side, a and b (1×2 each, no path up), its point on a: one
    // 1 .ab.    destroyed, it stays up, unhurt (its point on the low ground below a when a went); the other destroyed,
    // 2 ....    it falls, hurt once
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TwoHighGroundsUnderAUnit_OneDestroyed_ShouldKeepItUpUnhurt_TheOther_ShouldDropItWithFallDamageOnce(
        bool itsPointsFirst)
    {
        var a = HighGroundStructure(new Vector2Int(1, 0), new Vector2Int(1, 2), ascendable: false);
        var b = HighGroundStructure(new Vector2Int(2, 0), new Vector2Int(1, 2), ascendable: false);
        var unit = LargeUnit(CoreTestData.Revelators, new Vector2Int(1, 0), onHighGround: true);
        var health = unit.Stats.Health!.CurrentAmount;
        var (first, second) = itsPointsFirst ? (a, b) : (b, a);

        first.Destroy(null);

        unit.IsOnHighGround.Should().BeTrue("the other high ground is still under it");
        unit.IsPointOnHighGround.Should().Be(itsPointsFirst is false,
            "its point is on the low ground where its high ground went, otherwise still on high ground");
        unit.Stats.Health!.CurrentAmount.Should().Be(health, "it didn't fall");
        View.Log.Should().NotContain("dropped");
        var grid = Sut.Map!.Grid;
        grid.GetOccupiedTiles(unit).Should().OnlyContain(tile => tile.IsHighGroundTile
            == tile.Position.IsInBoundsOf(second.PrimaryPosition, second.PrimaryPosition + second.Size),
            "high ground where the other stands, the low ground where the first stood");
        grid.GetTile(first.PrimaryPosition, false)!.GetOccupants().Should().Equal(unit);

        second.Destroy(null);

        unit.IsOnHighGround.Should().BeFalse("its last high ground went");
        unit.IsPointOnHighGround.Should().BeFalse();
        unit.Stats.Health!.CurrentAmount.Should().Be(health / 2, "the fall deals half its maximum vitals, once");
        View.Log.Count(entry => entry == "dropped").Should().Be(1);
        grid.GetOccupiedTiles(unit).Should().OnlyContain(tile => tile.IsHighGroundTile == false);
    }

    private LowAgeCore.Unit Placed(Data.Unit blueprint, Vector2Int at, bool pointOnHighGround)
    {
        var unit = (LowAgeCore.Unit)Sut.Entities.Create(blueprint, CoreTestData.Revelators, Guid.NewGuid());
        unit.IsPointOnHighGround = pointOnHighGround;
        unit.ForceCandidate(at, 1);
        unit.TryPlace();
        return unit;
    }

    private bool Valid(ConditionFlag flag, ITarget target)
        => ValidationHandler.Validate([new Validator([new Condition(flag)])], Sut.Resources, Sut.Research, Content)
            .With([target]).Handle().IsValid;
}
