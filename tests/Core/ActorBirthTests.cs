using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core;

using Ability = LowAgeCore.Ability;

/// <summary>
/// Completing core entities: placed without a cost, or built; an actor's birth.
/// </summary>
public class ActorBirthTests
{
    private readonly ResourceLedger _resources = new(CoreTestData.Blueprint, [CoreTestData.Uee]);
    private readonly EntityRegistry _registry = new();

    private static Data.Structure StructureWithHealth() => CoreTestData.Blueprint.Entities.Structures.First(s =>
        s.Statistics.OfType<Data.CombatStat>().Any(stat => stat.CombatType.Equals(StatType.Health)));

    private (LowAgeCore.Actor Actor, Buildable<Ability> Progress) BeingBuilt()
    {
        var actor = (LowAgeCore.Actor)_registry.Create(StructureWithHealth(), CoreTestData.Uee, Guid.NewGuid());
        var progress = new Buildable<Ability>(new Data.Buildable(new BehaviourId("test-buildable"), "", "", ""),
            _resources);
        actor.ApplyBehaviour(progress, null, false);
        progress.SetTotalCost([new Payment(ResourceId.Celestium, 4)]);
        actor.CreationProgress = progress;
        actor.ForceCandidate(Vector2Int.Zero, 1);
        return (actor, progress);
    }

    [Fact]
    public void Placing_WithoutCost_ShouldCompleteTheEntity()
    {
        var entity = _registry.Create(StructureWithHealth(), CoreTestData.Uee, Guid.NewGuid());
        entity.Lifecycle.RemoveCost();
        entity.ForceCandidate(Vector2Int.Zero, 1);
        var completed = 0;
        entity.Completed += _ => completed++;

        entity.TryPlace();

        entity.Lifecycle.IsCompleted.Should().BeTrue();
        completed.Should().Be(1);
    }

    [Fact]
    public void Placing_WithCost_ShouldWaitForTheBuild()
    {
        var (actor, _) = BeingBuilt();

        actor.TryPlace();

        actor.Lifecycle.IsCompleted.Should().BeFalse();
    }

    [Fact]
    public void CompletingTheBuild_ShouldGiveBirthToTheActor()
    {
        var (actor, progress) = BeingBuilt();
        actor.TryPlace();
        var detached = new List<LowAgeCore.Behaviour>();
        actor.BehaviourDetached += detached.Add;
        var completed = 0;
        actor.Completed += _ => completed++;
        for (var i = 0; i < 10 && actor.Lifecycle.IsCompleted is false; i++)
            progress.UpdateProgress([new Payment(ResourceId.Celestium, 2)], 1f);

        actor.Lifecycle.IsCompleted.Should().BeTrue();
        completed.Should().Be(1);
        detached.Should().Equal(progress);
        actor.Behaviours.Should().NotContain(progress);
        actor.CreationProgress.Should().BeNull();
        actor.Stats.Health!.CurrentAmount.Should().BeGreaterThan(0, "the vitals grew with the progress");
    }
}
