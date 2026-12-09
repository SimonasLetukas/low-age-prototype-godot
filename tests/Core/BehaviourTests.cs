using FluentAssertions;
using LowAgeData.Domain.Behaviours;
using LowAgeData.Domain.Common;
using EndsAt = LowAgeData.Domain.Common.Durations.EndsAt;

namespace LowAgeTests.Core;

using Behaviour = LowAgeCore.Behaviours.Behaviour;

public class BehaviourTests
{
    private static Behaviour Create(string id, bool canStack = false, bool canResetDuration = false,
        EndsAt? endsAt = null)
    {
        var blueprint = new LowAgeData.Domain.Behaviours.Buff(new BehaviourId(id), id, "", "", endsAt: endsAt ?? EndsAt.EndOf.Second.Planning,
            canStack: canStack, canResetDuration: canResetDuration);
        return new Behaviour(blueprint);
    }

    /// <summary>
    /// Adds a behaviour to an entity that already has <paramref name="existing"/> behaviours, like the game does.
    /// </summary>
    private static List<(Behaviour Existing, Behaviour.AddedOutcome Outcome)> Add(Behaviour added,
        params Behaviour[] existing)
    {
        added.InitializeStack([..existing, added]);
        added.Duration.ResetDuration();
        return existing.Select(e => (e, e.OnBehaviourAdded(added))).ToList();
    }

    [Fact]
    public void Blueprint_ShouldBeTheBehaviourItWasCreatedFrom_WithItsDuration()
    {
        var sut = Create("buff", endsAt: EndsAt.StartOf.Next.Planning);

        sut.Blueprint.Id.Should().Be(new BehaviourId("buff"));
        sut.Duration.Blueprint.Should().Be(EndsAt.StartOf.Next.Planning);
    }

    [Fact]
    public void NonStackable_ShouldBeItsOwnStack_AndEndALaterOneOfTheSameBlueprint()
    {
        var first = Create("buff");
        Add(first);

        var outcomes = Add(Create("buff"), first);

        first.Stack.Should().Equal(first);
        outcomes.Single().Outcome.Should().Be(Behaviour.AddedOutcome.AddedMustEnd);
    }

    [Fact]
    public void Stackable_ShouldStackWithAllOfTheSameBlueprint_IgnoringOthers()
    {
        var other = Create("other", canStack: true);
        var first = Create("buff", canStack: true);
        Add(other);
        Add(first, other);

        var second = Create("buff", canStack: true);
        var outcomes = Add(second, other, first);

        outcomes.Should().Equal((other, Behaviour.AddedOutcome.Ignored), (first, Behaviour.AddedOutcome.Stacked));
        first.Stack.Should().BeEquivalentTo([first, second]);
        second.Stack.Should().BeEquivalentTo([first, second]);
        other.Stack.Should().BeEquivalentTo([other]);
    }

    [Fact]
    public void MarkDestroyed_ShouldRemoveTheBehaviourFromTheOtherStacks()
    {
        var first = Create("buff", canStack: true);
        var second = Create("buff", canStack: true);
        Add(first);
        Add(second, first);

        second.MarkDestroyed();

        second.IsBeingDestroyed.Should().BeTrue();
        first.Stack.Should().BeEquivalentTo([first]);
        first.OnBehaviourAdded(Create("buff", canStack: true)).Should().Be(Behaviour.AddedOutcome.Stacked);
        second.OnBehaviourAdded(Create("buff", canStack: true)).Should().Be(Behaviour.AddedOutcome.Ignored,
            "a behaviour being destroyed ignores additions");
    }

    [Fact]
    public void ResetDurationsAfterAdded_ShouldResetTheStack_WhenAllowed()
    {
        var first = Create("buff", canStack: true, canResetDuration: true);
        Add(first);
        first.Duration.Counter.Should().Be(3, "EndOf.Second.Planning counts down at 3 planning phase ends");
        first.Duration.OnPhaseEnded(TurnPhase.Planning);
        first.Duration.Counter.Should().Be(2);

        var second = Create("buff", canStack: true, canResetDuration: true);
        Add(second, first);
        first.ResetDurationsAfterAdded();

        first.Duration.Counter.Should().Be(3);
        second.Duration.Counter.Should().Be(3);
    }

    [Fact]
    public void ResetDurationsAfterAdded_ShouldResetOnlyItself_WhenNotStackable_AndNothing_WhenNotAllowed()
    {
        var resettable = Create("buff", canResetDuration: true);
        var fixedDuration = Create("fixed");
        Add(resettable);
        Add(fixedDuration);
        resettable.Duration.OnPhaseEnded(TurnPhase.Planning);
        fixedDuration.Duration.OnPhaseEnded(TurnPhase.Planning);

        resettable.ResetDurationsAfterAdded();
        fixedDuration.ResetDurationsAfterAdded();

        resettable.Duration.Counter.Should().Be(3);
        fixedDuration.Duration.Counter.Should().Be(2);
    }
}
