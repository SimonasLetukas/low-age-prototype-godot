using FluentAssertions;
using LowAgeData.Domain.Behaviours;
using LowAgeData.Domain.Common;
using LowAgeData.Domain.Resources;

namespace LowAgeTests.Core;

public class BuildProgressTests
{
    private readonly ResourceLedger _resources = new(CoreTestData.Blueprint, [CoreTestData.Uee]);

    // Scraps are consumable (paid upfront), Celestium is non-consumable (paid by building over turns).
    private static readonly IList<Payment> Cost = [new Payment(ResourceId.Scraps, 3), new Payment(ResourceId.Celestium, 10)];
    private static readonly IList<Payment> Stockpile = [new Payment(ResourceId.Celestium, 4)];

    private BuildProgress<string> Create(int maximumHelpers = -1, params (string Helper, float Efficiency)[] helpers)
    {
        var blueprint = new Buildable(new BehaviourId("test-buildable"), "Test", "", "",
            maximumHelpers: maximumHelpers);
        var sut = new BuildProgress<string>(blueprint, _resources);
        sut.SetTotalCost(Cost);
        foreach (var (helper, efficiency) in helpers)
            sut.Helpers[helper] = efficiency;
        return sut;
    }

    [Fact]
    public void Advance_ShouldPayFromStockpile_AndGrowVitalsProportionally_UntilCompleted()
    {
        var sut = Create(helpers: ("builder", 1f));

        var first = sut.Advance(Stockpile, null, maxHealth: 50, maxShields: 0);
        first.Completed.Should().BeFalse();
        first.DeltaGainedHealth.Should().Be(20);
        sut.PaidSoFar.Should().ContainSingle().Which.Should().BeEquivalentTo(new Payment(ResourceId.Celestium, 4));

        sut.Advance(Stockpile, null, 50, 0).DeltaGainedHealth.Should().Be(20);

        var last = sut.Advance(Stockpile, null, 50, 0);
        last.Completed.Should().BeTrue();
        last.DeltaGainedHealth.Should().Be(9, "the starting 1 health is not gained again on completion");

        var afterwards = sut.Advance(Stockpile, null, 50, 0);
        afterwards.WasAlreadyComplete.Should().BeTrue();
        afterwards.DeltaGainedHealth.Should().Be(0);
    }

    [Fact]
    public void Advance_ShouldGrowShieldsToo()
    {
        var sut = Create(helpers: ("builder", 1f));

        sut.Advance(Stockpile, null, maxHealth: 50, maxShields: 10).DeltaGainedShields.Should().Be(4);
    }

    [Fact]
    public void Advance_ShouldUseTheGivenEfficiencyFactor()
    {
        var sut = Create(helpers: ("builder", 1f));

        sut.Advance(Stockpile, efficiencyFactor: 0.5f, 50, 0);

        sut.PaidSoFar.Should().ContainSingle().Which.Amount.Should().Be(2);
    }

    [Fact]
    public void TotalCost_ShouldKeepConsumables_WhileOnlyNonConsumablesAreBuilt()
    {
        var sut = Create();

        sut.TotalCost.Should().Equal(Cost);
        sut.GetRemainingCost().Should().ContainSingle().Which.Should().BeEquivalentTo(new Payment(ResourceId.Celestium, 10));
    }

    [Fact]
    public void CalculateEfficiencyFactor_ShouldAverage_WithDiminishingFurtherHelpers()
    {
        var sut = Create(helpers: [("main", 1f), ("second", 0.5f), ("third", 0.5f)]);

        sut.CalculateEfficiencyFactor([]).Should().Be(0.5833f, "(1 + 0.5 + 0.25) / 3");
        sut.CalculateEfficiencyFactor(["third"]).Should().Be(0.75f, "(1 + 0.5) / 2");
    }

    [Fact]
    public void GetRemainingProductionLength_ShouldCountSteps_OrBeMaxValue_WhenItCanNeverFinish()
    {
        var sut = Create(helpers: ("builder", 1f));

        sut.GetRemainingProductionLength(Stockpile, []).Should().Be(3);
        sut.GetRemainingProductionLength([], []).Should().Be(int.MaxValue);
        sut.GetRemainingProductionLength(Stockpile, ["builder"]).Should().Be(int.MaxValue);

        sut.Advance(Stockpile, null, 50, 0);
        sut.GetRemainingProductionLength(Stockpile, []).Should().Be(2);
    }

    [Fact]
    public void GetRemainingProductionLength_ShouldBeZero_WhenPaid()
    {
        var sut = Create(helpers: ("builder", 1f));
        sut.Advance([new Payment(ResourceId.Celestium, 10)], null, 50, 0);

        sut.GetRemainingProductionLength(Stockpile, []).Should().Be(0);
    }

    [Fact]
    public void CanAddNewHelper_ShouldRespectTheMaximum_UnlessUnlimited()
    {
        Create(maximumHelpers: 2, ("a", 1f)).CanAddNewHelper().Should().BeTrue();
        Create(maximumHelpers: 2, ("a", 1f), ("b", 1f)).CanAddNewHelper().Should().BeFalse();
        Create(maximumHelpers: -1, ("a", 1f), ("b", 1f), ("c", 1f)).CanAddNewHelper().Should().BeTrue();
    }

    [Fact]
    public void Blueprint_ShouldBeTheBuildableItWasCreatedFrom()
    {
        Create(maximumHelpers: 3).Blueprint.MaximumHelpers.Should().Be(3);
    }

    [Fact]
    public void GetAppliedIncome_ShouldBeEmpty_WithoutIncome()
    {
        Create(helpers: ("builder", 1f)).GetAppliedIncome(CoreTestData.Uee).Should().BeEmpty();
    }
}
