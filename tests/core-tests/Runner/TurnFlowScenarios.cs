using FluentAssertions;
using LowAgeRunner;
using LowAgeTests.Core;
using Actor = LowAgeCore.Actor;
using Unit = LowAgeCore.Unit;
using Instant = LowAgeCore.Instant;
using Target = LowAgeCore.Target;

namespace LowAgeTests.Runner;

/// <summary>
/// Turn flow and multiplayer coordination (scenario section C, testing.md), played through the
/// headless runner: every peer's core game, the session's relay and coordinator, and the consistency check at sync
/// points.
/// </summary>
public class TurnFlowScenarios
{
    private static Peer Revelators(Session session) => session.Peer(CoreTestData.Revelators);
    private static Peer Uee(Session session) => session.Peer(CoreTestData.Uee);

    /// <summary>
    /// Each player starts with one fighter (gameplay test blueprint), close enough to see each other's (targeting needs
    /// it).
    /// </summary>
    private static ScenarioBuilder Scenario() => GameplayTestBlueprint.Scenario([GameplayTestBlueprint.Fighter])
        .WithMap("""
            00..11..
            00..11..
            ........
            ........
            """);

    private static Actor FighterOf(Peer peer, Player owner)
        => peer.Game.Entities.All.OfType<Actor>().Single(actor => actor.Player.Equals(owner));

    [Fact]
    public void Start_ShouldReachTheFirstPlanningPhase_WithEachPlayersStartingEntity_OnEveryPeer()
    {
        var session = Scenario().Start();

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
        var session = Scenario().Start();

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
        var session = Scenario().Start();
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
        var session = Scenario().Start();
        foreach (var peer in session.Peers)
        {
            var rally = (Instant)FighterOf(peer, peer.Player).GetAbility(GameplayTestBlueprint.Rally)!;
            peer.LocalPlayer.UseInstant(rally).IsValid.Should().BeTrue();
        }

        EndPlanningPhase(session);

        var planned = session.Log.OfType<AbilityExecutionRequestedEvent>()
            .Where(request => request.AbilityId.Equals(GameplayTestBlueprint.Rally)
                              || request.AbilityId.Equals(GameplayTestBlueprint.Smite))
            .Select(request => request.Id)
            .ToHashSet();
        planned.Should().HaveCount(2);
        session.Log.OfType<AbilityExecutionCompletedEvent>()
            .Count(completed => planned.Contains(completed.AbilityExecutionRequestedEventId))
            .Should().Be(4, "two peers acknowledge two executions");
        var actionPhase = session.Log.ToList().FindIndex(e => e is ActionPhaseStartedEvent { Turn: 1 });
        actionPhase.Should().BePositive();
        session.Log.ToList().FindLastIndex(e => e is AbilityExecutionCompletedEvent).Should().BeLessThan(actionPhase);
        session.Peers.Should().OnlyContain(peer => peer.Game.Turns.CurrentTurn == 2,
            "both fighters used their action on rallying, so nobody acted in the action phase");
    }

    [Fact]
    public void C6_AnExecutionWhoseSourceWasDestroyedBeforeItArrived_ShouldNotStallTheGame()
    {
        var session = Scenario().Start();
        var revelators = Revelators(session);
        var uee = Uee(session);
        var smite = (Target)FighterOf(revelators, revelators.Player).GetAbility(GameplayTestBlueprint.Smite)!;
        var ueeFighter = FighterOf(revelators, uee.Player);
        revelators.LocalPlayer.UseTarget(smite, null, ueeFighter).IsValid.Should().BeTrue();
        var rally = (Instant)FighterOf(uee, uee.Player).GetAbility(GameplayTestBlueprint.Rally)!;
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
        var session = Scenario().Start();
        var revelators = Revelators(session);
        var uee = Uee(session);
        var smite = (Target)FighterOf(revelators, revelators.Player).GetAbility(GameplayTestBlueprint.Smite)!;
        revelators.LocalPlayer.UseTarget(smite, null, FighterOf(revelators, uee.Player));
        EndPlanningPhase(session);
        PlayActionPhase(session);

        foreach (var peer in session.Peers)
            peer.Game.Entities.All.OfType<Actor>().Should().ContainSingle();
        session.Peers.Should().OnlyContain(peer => peer.Game.Turns.CurrentTurn == 2);
    }

    [Fact]
    public void C12_AnActorDestroyedWhenTheActionBeforeItsEnds_ShouldNotGetItsAction()
    {
        // The bomber acts first and its own player's builder right after it; the bomber's blast runs when its action
        // ends and destroys the builder (1 health). Its player already ended an action (the bomber's), so the
        // builder's end isn't requested for it: it must leave the queue instead
        var session = GameplayTestBlueprint.Scenario([GameplayTestBlueprint.Bomber, GameplayTestBlueprint.Builder])
            .WithMap("""
                00...11
                00...11
                """).Start();
        var revelators = Revelators(session);
        foreach (var peer in session.Peers)
        {
            var bomber = Play.EntityOf<Actor>(peer, revelators.Player, GameplayTestBlueprint.Bomber);
            var builder = Play.EntityOf<Actor>(peer, revelators.Player, GameplayTestBlueprint.Builder);
            peer.Game.SetInitiativeOrder(() => [bomber, builder]);
            builder.Stats.Health!.Apply(Change.SetCurrent, 1);
        }

        EndPlanningPhase(session);
        var bomberA = Play.EntityOf<Actor>(revelators, revelators.Player, GameplayTestBlueprint.Bomber);
        var victim = Play.EntityOf<Actor>(revelators, revelators.Player, GameplayTestBlueprint.Builder);
        revelators.Game.Turns.ActorInAction.Should().Be(bomberA);
        revelators.LocalPlayer.UseInstant((Instant)bomberA.GetAbility(GameplayTestBlueprint.Blast)!)
            .IsValid.Should().BeTrue();
        Play.EndTurnOf(session, bomberA);

        foreach (var peer in session.Peers)
        {
            peer.Game.Entities.GetById(victim.InstanceId).Should().BeNull("the blast destroyed it");
            peer.Game.Turns.ActorInAction.Should().NotBe(victim, "a destroyed actor gets no action");
            peer.Game.Turns.CurrentPhase.Should().Be(TurnPhase.Planning, "nobody else was queued to act");
            peer.Game.Turns.CurrentTurn.Should().Be(2);
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void C11_EveryPeer_ShouldHaveTheSameState_AtEverySyncPoint_WhateverTheDeliveryOrder(int deliverySeed)
    {
        var session = Scenario().WithShuffledDelivery(deliverySeed).Start();

        for (var turn = 0; turn < 3; turn++)
        {
            // In the first two turns one player rallies (their fighter sits out the action phase; the rally's
            // cooldown is longer than that), the other one's fighter acts
            if (turn < 2)
            {
                var rallying = session.Peers[turn % 2];
                var rally = (Instant)FighterOf(rallying, rallying.Player).GetAbility(GameplayTestBlueprint.Rally)!;
                rallying.LocalPlayer.UseInstant(rally).IsValid.Should().BeTrue();
            }

            EndPlanningPhase(session);
            PlayActionPhase(session);
        }

        session.Peers.Should().OnlyContain(peer => peer.Game.Turns.CurrentTurn == 4);
        session.ConsistencyChecks.Should().BeGreaterThanOrEqualTo(7,
            "turn 0's action phase, then each turn's action phase start and its actions' ends");
    }

    private static void EndPlanningPhase(Session session) => Play.EndPlanningPhase(session);

    private static void PlayActionPhase(Session session) => Play.PlayActionPhase(session);
}
