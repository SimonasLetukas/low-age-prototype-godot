using FluentAssertions;

namespace LowAgeTests.Core;

public class EntityLifecycleTests
{
    private readonly EntityLifecycle _sut = new();

    [Fact]
    public void New_ShouldBeInPlacement_WithCost_AndNotPlaceable()
    {
        _sut.State.Should().Be(EntityLifecycleState.InPlacement);
        _sut.CanBePlaced.Should().BeFalse();
        _sut.HasCost.Should().BeTrue();
        _sut.IsBeingDestroyed.Should().BeFalse();
    }

    [Fact]
    public void TryBecomeCandidate_ShouldRejectInvalidPlacement()
    {
        _sut.StartPlacement();

        _sut.TryBecomeCandidate().Should().Be(EntityLifecycle.CandidateResult.InvalidPlacement);
        _sut.State.Should().Be(EntityLifecycleState.InPlacement);
    }

    [Fact]
    public void TryBecomeCandidate_ShouldAccept_ValidPlacement_OnlyOnce()
    {
        _sut.StartPlacement();
        _sut.SetPlacementValidity(true);

        _sut.TryBecomeCandidate().Should().Be(EntityLifecycle.CandidateResult.Accepted);
        _sut.IsCandidate.Should().BeTrue();
        _sut.TryBecomeCandidate().Should().Be(EntityLifecycle.CandidateResult.NotInPlacement);
    }

    [Fact]
    public void IsReadyToBePlaced_ShouldRequireCandidateOrValidLocation()
    {
        _sut.IsReadyToBePlaced.Should().BeFalse();

        _sut.SetPlacementValidity(true);
        _sut.IsReadyToBePlaced.Should().BeTrue();

        _sut.StartPlacement();
        _sut.ForceCandidate();
        _sut.IsReadyToBePlaced.Should().BeTrue();
        _sut.CanBePlaced.Should().BeTrue();
    }

    [Fact]
    public void Flow_ShouldEndCompleted()
    {
        _sut.ForceCandidate();
        _sut.MarkPlaced();
        _sut.State.Should().Be(EntityLifecycleState.Placed);
        _sut.IsCompleted.Should().BeFalse();

        _sut.MarkCompleted();
        _sut.IsCompleted.Should().BeTrue();
    }

    [Fact]
    public void TryBeginDestroy_ShouldSucceedOnlyOnce()
    {
        _sut.TryBeginDestroy().Should().BeTrue();
        _sut.TryBeginDestroy().Should().BeFalse();
        _sut.IsBeingDestroyed.Should().BeTrue();
    }

    [Fact]
    public void RemoveCost_ShouldClearHasCost()
    {
        _sut.RemoveCost();

        _sut.HasCost.Should().BeFalse();
    }
}
