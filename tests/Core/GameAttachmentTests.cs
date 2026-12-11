using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core;

using Game = LowAgeCore.Game;

/// <summary>
/// Core objects attached to the game: durations counting down, behaviours' game work.
/// </summary>
[Collection(SharedRandomCollection.Name)]
public class GameAttachmentTests : GameTestBed
{
    [Fact]
    public void AttachedEndsAt_ShouldCountDownWithPhases_AndEndOnItsOwnersDestruction()
    {
        var owner = PlacedUnit(CoreTestData.Uee);
        var countdown = new LowAgeCore.EndsAt(Data.EndsAt.EndOf.Next.Planning);
        countdown.ResetDuration();
        countdown.Attach(Sut.Notifications, owner);
        var untilDeath = new LowAgeCore.EndsAt(Data.EndsAt.Death);
        untilDeath.Attach(Sut.Notifications, owner);
        var completed = 0;
        untilDeath.Completed += _ => completed++;

        Sut.Apply(new PlanningPhaseEndedResponseEvent { CancelledCandidateEntities = [] }, Host);
        var afterFirstPlanning = countdown.Counter;
        afterFirstPlanning.Should().Be(1, "the end of the first planning phase counted down");

        countdown.Detach();
        Sut.Apply(new ActionPhaseStartedEvent { Turn = 1 }, Host);
        Sut.Apply(new PlanningPhaseEndedResponseEvent { CancelledCandidateEntities = [] }, Host);
        countdown.Counter.Should().Be(afterFirstPlanning, "a detached duration no longer counts down");

        owner.Destroy(null);
        completed.Should().Be(1, "it ends on its owner's death");
    }

    [Fact]
    public void BehaviourOnAGamesEntity_ShouldDoItsGameWork_AndEndWithItsOwner()
    {
        var owner = PlacedUnit(CoreTestData.Uee);
        var income = new LowAgeCore.Income(new Data.Income(new BehaviourId("test-income"), "", "", "", 
            [new ResourceModification(3, ResourceId.Scraps)]));
        var extraAttack = new LowAgeCore.ExtraAttack(new Data.ExtraAttack(new BehaviourId("test-extra-attack"), "", 
            "", "", [AttackType.Ranged]));
        var untilDeath = new LowAgeCore.Buff(new Data.Buff(new BehaviourId("test-buff"), "", "", ""));
        var rangedActions = owner.ActionEconomy.Config.MaxRangedAttackActions;
        var ended = new List<LowAgeCore.Behaviour>();
        untilDeath.Ended += ended.Add;

        owner.ApplyBehaviour(income, null, false);
        owner.ApplyBehaviour(extraAttack, null, false);
        owner.ApplyBehaviour(untilDeath, null, false);

        income.Provider.Should().NotBeNull("its income provider is registered");
        income.Provider!.EntityId.Should().Be(owner.InstanceId);
        owner.ActionEconomy.Config.MaxRangedAttackActions.Should().Be(rangedActions + 1);

        owner.Destroy(null);

        ended.Should().Equal(untilDeath);
    }
}
