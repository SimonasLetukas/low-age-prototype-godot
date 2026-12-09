using FluentAssertions;
using LowAgeData.Domain.Common;

namespace LowAgeTests.Core;

using Data = LowAgeData.Domain.Common.Durations;

public class EndsAtTests
{
    private readonly List<string> _log = [];

    private EndsAt Create(Data.EndsAt endsAt)
    {
        var duration = new EndsAt(endsAt);
        duration.Updated += d => _log.Add($"updated {d.Counter}");
        duration.Completed += _ => _log.Add("completed");
        return duration;
    }

    [Fact]
    public void New_ShouldStartCompleted_UntilReset()
    {
        var sut = Create(Data.EndsAt.StartOf.Second.Planning);

        sut.HasCompleted().Should().BeTrue();
        sut.DurationIsFullyReset().Should().BeFalse();

        sut.ResetDuration();

        sut.Counter.Should().Be(2);
        sut.HasCompleted().Should().BeFalse();
        sut.DurationIsFullyReset().Should().BeTrue();
        _log.Should().Equal("updated 2");
    }

    [Fact]
    public void Blueprint_ShouldBeTheEndsAtItWasCreatedFrom()
    {
        Create(Data.EndsAt.EndOf.Next.Action).Blueprint.Should().Be(Data.EndsAt.EndOf.Next.Action);
    }

    [Fact]
    public void StartOfPlanning_ShouldCountDownOnlyAtTheStartOfPlanningPhases()
    {
        var sut = Create(Data.EndsAt.StartOf.Second.Planning);
        sut.ResetDuration();
        _log.Clear();

        sut.OnPhaseEnded(TurnPhase.Planning);
        sut.OnPhaseStarted(TurnPhase.Action);
        sut.OnOwnerActionStarted();
        sut.Counter.Should().Be(2);

        sut.OnPhaseStarted(TurnPhase.Planning);
        sut.OnPhaseStarted(TurnPhase.Planning);
        sut.OnPhaseStarted(TurnPhase.Planning);

        sut.HasCompleted().Should().BeTrue();
        _log.Should().Equal("updated 1", "updated 0", "completed");
    }

    [Fact]
    public void EndOfThisActionPhase_ShouldCompleteAtTheEndOfTheActionPhase()
    {
        var sut = Create(Data.EndsAt.EndOf.This.ActionPhase);
        sut.ResetDuration();

        sut.OnPhaseStarted(TurnPhase.Action);
        sut.HasCompleted().Should().BeFalse();

        sut.OnPhaseEnded(TurnPhase.Action);
        sut.HasCompleted().Should().BeTrue();
    }

    [Fact]
    public void OwnerActions_ShouldCountDown_ActionDurations()
    {
        var sut = Create(Data.EndsAt.EndOf.Next.Action);
        sut.ResetDuration();

        sut.OnPhaseEnded(TurnPhase.Action);
        sut.OnOwnerActionStarted();
        sut.Counter.Should().Be(2);

        sut.OnOwnerActionEnded();
        sut.OnOwnerActionEnded();
        sut.HasCompleted().Should().BeTrue();
        _log.Should().EndWith("completed");
    }

    [Fact]
    public void Instant_ShouldCompleteOnReset_AndNeverCountDown()
    {
        var sut = Create(Data.EndsAt.Instant);

        sut.HasDuration().Should().BeFalse();
        sut.ResetDuration();

        _log.Should().Equal("updated 0", "completed");
        sut.GetCounterOrEmpty().Should().BeEmpty();
    }

    [Fact]
    public void Death_ShouldLastUntilTheOwnerIsDestroyed()
    {
        var sut = Create(Data.EndsAt.Death);
        sut.ResetDuration();

        sut.OnPhaseStarted(TurnPhase.Planning);
        sut.OnOwnerActionEnded();
        sut.HasCompleted().Should().BeFalse();
        sut.DurationIsFullyReset().Should().BeTrue();
        sut.GetCounterOrEmpty().Should().Be("D");

        sut.OnOwnerDestroyed();

        _log.Should().EndWith("completed");
    }

    [Fact]
    public void OwnerDestroyed_ShouldNotCompleteOtherDurations()
    {
        var sut = Create(Data.EndsAt.StartOf.Next.Planning);
        sut.ResetDuration();

        sut.OnOwnerDestroyed();

        _log.Should().NotContain("completed");
    }

    [Fact]
    public void GetText_ShouldDescribeTheRemainingOrFullDuration()
    {
        var sut = Create(Data.EndsAt.EndOf.Third.ActionPhase);
        sut.ResetDuration();
        sut.OnPhaseEnded(TurnPhase.Action);

        sut.GetText().Should().Be("end of 3 action phases");
        sut.GetText(current: false, capitalizeFirstLetter: true).Should().Be("End of 4 action phases");
        Create(Data.EndsAt.StartOf.Next.Action).GetText(current: false).Should().Be("start of 1 actions");
        Create(Data.EndsAt.Death).GetText().Should().Be("until death");
        Create(Data.EndsAt.Death).GetText(cooldownPhrasing: false).Should().Be("death");
    }

    [Fact]
    public void CompareTo_ShouldOrderByRemainingCounter()
    {
        var shorter = new EndsAt(Data.EndsAt.StartOf.Next.Planning);
        var longer = new EndsAt(Data.EndsAt.StartOf.Tenth.Planning);
        shorter.ResetDuration();
        longer.ResetDuration();

        new[] { longer, shorter }.Order().Should().Equal(shorter, longer);
    }
}
