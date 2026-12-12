using FluentAssertions;
using LowAgeRunner;
using LowAgeTests.Core;
using Actor = LowAgeCore.Actor;
using Unit = LowAgeCore.Unit;
using Instant = LowAgeCore.Instant;
using Target = LowAgeCore.Target;

namespace LowAgeTests.Runner;

/// <summary>
/// Turn flow and multiplayer coordination (catalogue section C of the headless runner plan), played through the
/// headless runner: every peer's core game, the session's relay and coordinator, and the consistency check at sync
/// points.
/// </summary>
public class TurnFlowScenarios
{
    private static Peer Revelators(Session session) => session.Peer(CoreTestData.Revelators);
    private static Peer Uee(Session session) => session.Peer(CoreTestData.Uee);

    private static Actor FighterOf(Peer peer, Player owner)
        => peer.Game.Entities.All.OfType<Actor>().Single(actor => actor.Player.Equals(owner));

    [Fact]
    public void Start_ShouldReachTheFirstPlanningPhase_WithEachPlayersStartingEntity_OnEveryPeer()
    {
        var session = RunnerContent.Scenario().Start();

        foreach (var peer in session.Peers)
        {
            peer.Game.Turns.CurrentTurn.Should().Be(1);
            peer.Game.Turns.CurrentPhase.Should().Be(TurnPhase.Planning);
            peer.Game.Entities.All.OfType<Actor>().Should().HaveCount(2)
                .And.OnlyContain(actor => actor.Lifecycle.IsCompleted);
        }

        session.IsSettled.Should().BeTrue();
        session.ConsistencyChecks.Should().BeGreaterThan(0, "turn 0's action phase is a sync point");
    }

    [Fact]
    public void C2_ThePlanningPhase_ShouldEndOnlyWhenEveryPlayerEndedIt_AndEndingItAgainDoesNothing()
    {
        var session = RunnerContent.Scenario().Start();

        Revelators(session).LocalPlayer.EndTurn();
        Revelators(session).LocalPlayer.EndTurn();
        session.Run();

        session.Peers.Should().OnlyContain(peer => peer.Game.Turns.CurrentPhase.Equals(TurnPhase.Planning));
        session.Log.OfType<PlanningPhaseEndedRequestEvent>().Count(e => e.Turn == 1).Should().Be(1);

        Uee(session).LocalPlayer.EndTurn();
        session.Run();

        session.Peers.Should().OnlyContain(peer => peer.Game.Turns.CurrentPhase.Equals(TurnPhase.Action));
    }

    [Fact]
    public void C5_OnlyTheOwnerOfTheActorInAction_ShouldEndItsAction_Once()
    {
        var session = RunnerContent.Scenario().Start();
        EndPlanningPhase(session);
        var actorInAction = Revelators(session).Game.Turns.ActorInAction!;
        var owner = session.Peer(actorInAction.Player);
        var other = session.Peers.Single(peer => peer != owner);

        other.LocalPlayer.EndTurn().IsValid.Should().BeFalse();
        var otherFighter = (Unit)FighterOf(other, other.Player);
        other.LocalPlayer.RequestMove(otherFighter, other.LocalPlayer.GetAvailableMoves(otherFighter).Last())
            .Message.Should().Be("It is not your turn!");
        owner.LocalPlayer.EndTurn().IsValid.Should().BeTrue();
        owner.LocalPlayer.EndTurn();
        session.Run();

        session.Log.OfType<ActionEndedRequestEvent>().Should().ContainSingle();
        session.Peers.Should().OnlyContain(peer => peer.Game.Turns.ActorInAction!.Player.Equals(other.Player),
            "the other player's actor acts next");
    }

    [Fact]
    public void C6_PlanningAbilities_ShouldExecuteOnEveryPeer_BeforeTheActionPhaseStarts()
    {
        var session = RunnerContent.Scenario().Start();
        foreach (var peer in session.Peers)
        {
            var rally = (Instant)FighterOf(peer, peer.Player).GetAbility(RunnerContent.Rally.Id)!;
            peer.LocalPlayer.UseInstant(rally).IsValid.Should().BeTrue();
        }

        EndPlanningPhase(session);

        session.Log.OfType<AbilityExecutionRequestedEvent>().Should().HaveCount(2);
        session.Log.OfType<AbilityExecutionCompletedEvent>().Should().HaveCount(4, "two peers acknowledge two executions");
        var actionPhase = session.Log.ToList().FindIndex(e => e is ActionPhaseStartedEvent { Turn: 1 });
        actionPhase.Should().BePositive();
        session.Log.ToList().FindLastIndex(e => e is AbilityExecutionCompletedEvent).Should().BeLessThan(actionPhase);
        session.Peers.Should().OnlyContain(peer => peer.Game.Turns.CurrentTurn == 2,
            "both fighters used their action on rallying, so nobody acted in the action phase");
    }

    [Fact]
    public void C6_AnExecutionWhoseSourceWasDestroyedBeforeItArrived_ShouldNotStallTheGame()
    {
        var session = RunnerContent.Scenario().Start();
        var revelators = Revelators(session);
        var uee = Uee(session);
        var smite = (Target)FighterOf(revelators, revelators.Player).GetAbility(RunnerContent.Smite.Id)!;
        var ueeFighter = FighterOf(revelators, uee.Player);
        revelators.LocalPlayer.UseTarget(smite, null, ueeFighter).IsValid.Should().BeTrue();
        var rally = (Instant)FighterOf(uee, uee.Player).GetAbility(RunnerContent.Rally.Id)!;
        uee.LocalPlayer.UseInstant(rally).IsValid.Should().BeTrue();

        EndPlanningPhase(session);

        session.Peers.Should().OnlyContain(peer => peer.Game.Entities.All.OfType<Actor>().Count() == 1,
            "the smite destroyed the UEE fighter before its rally was executed");
        session.Log.OfType<ActionPhaseStartedEvent>().Should().Contain(e => e.Turn == 1,
            "every peer acknowledged the skipped rally, so the action phase started");
        session.Peers.Should().OnlyContain(peer => peer.Game.Turns.CurrentTurn == 2);
    }

    [Fact]
    public void C8_ATurnWhereNoActorCanAct_ShouldGoStraightToTheNextPlanningPhase()
    {
        var session = RunnerContent.Scenario().Start();
        var revelators = Revelators(session);
        var uee = Uee(session);
        var smite = (Target)FighterOf(revelators, revelators.Player).GetAbility(RunnerContent.Smite.Id)!;
        revelators.LocalPlayer.UseTarget(smite, null, FighterOf(revelators, uee.Player));
        EndPlanningPhase(session);
        PlayActionPhase(session);

        foreach (var peer in session.Peers)
            peer.Game.Entities.All.OfType<Actor>().Should().ContainSingle();
        session.Peers.Should().OnlyContain(peer => peer.Game.Turns.CurrentTurn == 2);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void C11_EveryPeer_ShouldHaveTheSameState_AtEverySyncPoint_WhateverTheDeliveryOrder(int deliverySeed)
    {
        var session = RunnerContent.Scenario().WithShuffledDelivery(deliverySeed).Start();

        for (var turn = 0; turn < 3; turn++)
        {
            // One player rallies (their fighter sits out the action phase), the other one's fighter acts
            var rallying = session.Peers[turn % 2];
            var rally = (Instant)FighterOf(rallying, rallying.Player).GetAbility(RunnerContent.Rally.Id)!;
            rallying.LocalPlayer.UseInstant(rally).IsValid.Should().BeTrue();

            EndPlanningPhase(session);
            PlayActionPhase(session);
        }

        session.Peers.Should().OnlyContain(peer => peer.Game.Turns.CurrentTurn == 4);
        session.ConsistencyChecks.Should().BeGreaterThanOrEqualTo(7,
            "turn 0's action phase, then each turn's action phase start and its action's end");
    }

    private static void EndPlanningPhase(Session session)
    {
        foreach (var peer in session.Peers)
            peer.LocalPlayer.EndTurn();
        session.Run();
    }

    /// <summary>Each actor in action's owner ends its action until the next planning phase.</summary>
    private static void PlayActionPhase(Session session)
    {
        for (var actions = 0; actions < 100; actions++)
        {
            var peer = session.Peers[0];
            if (peer.Game.Turns.CurrentPhase.Equals(TurnPhase.Planning))
                return;

            var actor = peer.Game.Turns.ActorInAction!;
            session.Peer(actor.Player).LocalPlayer.EndTurn();
            session.Run();
        }

        throw new InvalidOperationException("The action phase didn't end.");
    }
}
