using FluentAssertions;
using LowAgeTests.Core;
using static LowAgeTests.Runner.GameplayTestBlueprint;

namespace LowAgeTests.Runner;

using Actor = LowAgeCore.Actor;
using Instant = LowAgeCore.Instant;
using Target = LowAgeCore.Target;
using Unit = LowAgeCore.Unit;

/// <summary>
/// Scenario section I (testing.md, "Scenario sections and names") (behaviours), on the gameplay test blueprint. Silence and its
/// flags are in <see cref="AbilityScenarios"/> (H8), interception in <see cref="CombatScenarios"/> (G5), placement
/// validators in <see cref="PlacementAndBuildingScenarios"/> (E2).
/// </summary>
public class BehaviourScenarios
{
    private static Player A => CoreTestData.Revelators;
    private static Player B => CoreTestData.Uee;

    [Fact]
    public void I1_I5_ABuff_ShouldChangeStatsUntilItsBoundary_ThenRevert_AndApplyItsFinalEffect()
    {
        var session = Scenario([Fighter]).WithMap("0...1").Start();
        var peerA = session.Peer(A);
        var fighter = Play.Own(peerA, Fighter);
        var attached = new List<BehaviourId>();
        fighter.BehaviourAttached += behaviour => attached.Add(behaviour.Blueprint.Id);
        peerA.LocalPlayer.UseInstant((Instant)fighter.GetAbility(Rally)!).IsValid.Should().BeTrue();

        Play.Turn(session); // turn 1: applied when the planning phase ends
        foreach (var peer in session.Peers)
            Play.EntityOf<Actor>(peer, A, Fighter).Stats.MeleeAttack!.MaxAmount.Should().Be(5);
        Play.Turn(session); // turn 2: it ends with the next action phase

        foreach (var peer in session.Peers)
        {
            var rallied = Play.EntityOf<Actor>(peer, A, Fighter);
            rallied.Stats.MeleeAttack!.MaxAmount.Should().Be(3, "the change is reverted when it ends");
            rallied.Behaviours.Should().NotContain(behaviour => behaviour.Blueprint.Id.Equals(RallyBuff));
        }

        attached.Should().ContainInOrder([RallyBuff, Greedy], "its final effect applies greed when it ends");
    }

    [Fact]
    public void I2_AStackingDebuff_ShouldCountItsStacks_AndAddItsChangeEachTime()
    {
        var session = Scenario([Fighter]).WithMap("01").Start();
        var peerA = session.Peer(A);
        var fighter = Play.Own(peerA, Fighter);
        var target = Play.EntityOf<Unit>(peerA, B, Fighter);

        // One attack a turn (the second while the first poison lasts: until the start of the second planning phase)
        for (var attack = 0; attack < 2; attack++)
        {
            if (attack > 0)
                Play.EndTurnOf(session, fighter);
            Play.UntilInAction(session, fighter);
            peerA.LocalPlayer.RequestAttack(fighter, target, AttackType.Melee).IsValid.Should().BeTrue();
            session.Run();
        }

        foreach (var peer in session.Peers)
        {
            var poisoned = Play.EntityOf<Unit>(peer, B, Fighter);
            var poisons = poisoned.Behaviours.Where(behaviour => behaviour.Blueprint.Id.Equals(Poison)).ToList();
            poisons.Should().HaveCount(2, "venom poisoned it twice: two stacks, each with its own duration");
            poisons.Should().OnlyContain(poison => poison.Stack.Count == 2, "they count each other");
            poisoned.Movement.MaxAmount.Should().Be(1, "each stack takes 1 movement");
        }
    }

    [Fact]
    public void I3_AnExtraAttack_ShouldGiveASecondAttackInTheAction_UntilItEnds()
    {
        var session = Scenario([Fighter]).WithMap("01").Start();
        var peerA = session.Peer(A);
        var fighter = (Unit)Play.Own(peerA, Fighter);
        var target = Play.EntityOf<Unit>(peerA, B, Fighter);
        fighter.Behaviours.Should().Contain(behaviour => behaviour.Blueprint.Id.Equals(FrenzyAttack), "from birth");
        Play.UntilInAction(session, fighter);

        peerA.LocalPlayer.RequestAttack(fighter, target, AttackType.Melee).IsValid.Should().BeTrue();
        session.Run();
        peerA.LocalPlayer.RequestAttack(fighter, target, AttackType.Melee).IsValid
            .Should().BeTrue("frenzy gives a second melee attack");
        session.Run();
        peerA.LocalPlayer.RequestAttack(fighter, target, AttackType.Melee).IsValid.Should().BeFalse("only one more");
        Play.EndTurnOf(session, fighter);

        for (var turn = 0; turn < 4 && fighter.Behaviours.Any(behaviour => behaviour.Blueprint.Id.Equals(FrenzyAttack));
             turn++)
            Play.Turn(session);
        foreach (var peer in session.Peers)
            Play.EntityOf<Actor>(peer, A, Fighter).Behaviours
                .Should().NotContain(behaviour => behaviour.Blueprint.Id.Equals(FrenzyAttack), "it ended");
        Play.UntilInAction(session, fighter);
        if (session.Peer(A).Game.Entities.GetById(target.InstanceId) is Unit stillThere)
        {
            peerA.LocalPlayer.RequestAttack(fighter, stillThere, AttackType.Melee).IsValid.Should().BeTrue();
            session.Run();
            peerA.LocalPlayer.RequestAttack(fighter, stillThere, AttackType.Melee).IsValid
                .Should().BeFalse("one attack again");
        }
    }

    [Fact]
    public void I4_APhaseStartTrigger_ShouldDamageAndSpreadToNeighbours_OnEveryPeer()
    {
        var session = Scenario([Leader, Fighter, Builder]).WithMap("""
            000111
            000111
            """).Start();
        var peerB = session.Peer(B);
        var leaderA = Play.EntityOf<Actor>(peerB, A, Leader);
        peerB.LocalPlayer.UseTarget((Target)Play.Own(peerB, Leader).GetAbility(Plague)!, null, leaderA).IsValid
            .Should().BeTrue();

        Play.EndPlanningPhase(session); // applied, then it triggers when the action phase starts
        Play.PlayActionPhase(session);
        Play.EndPlanningPhase(session); // the next action phase: it triggers again and spreads

        foreach (var peer in session.Peers)
        {
            var plagued = peer.Game.Entities.All.OfType<Actor>()
                .Where(actor => actor.Behaviours.Any(behaviour => behaviour.Blueprint.Id.Equals(Plagued)))
                .ToList();
            plagued.Should().Contain(actor => actor.Blueprint.Id.Equals(Leader) && actor.Player.Equals(A));
            plagued.Count.Should().BeGreaterThan(1, "it spread to the leader's neighbours");
            Play.EntityOf<Actor>(peer, A, Leader).Stats.Health!.CurrentAmount.Should().BeLessThan(15);
        }
    }

    [Fact]
    public void I4_AnOriginDestroyedTrigger_ShouldRemoveTheBehaviour_WhenItsOriginIsDestroyed()
    {
        var session = Scenario([Archer, Fighter]).WithMap("00..11").Start();
        var peerA = session.Peer(A);
        var archer = Play.Own(peerA, Archer);
        var enemy = Play.EntityOf<Unit>(peerA, B, Fighter);
        Play.UntilInAction(session, archer);
        peerA.LocalPlayer.UseTarget((Target)archer.GetAbility(Pierce)!, null, enemy).IsValid.Should().BeTrue();
        Play.EndTurnOf(session, archer);
        foreach (var peer in session.Peers)
            Play.EntityOf<Actor>(peer, B, Fighter).Behaviours
                .Should().Contain(behaviour => behaviour.Blueprint.Id.Equals(Bound), "bound to the archer");

        Play.PlayActionPhase(session);
        var peerB = session.Peer(B);
        peerB.LocalPlayer.UseTarget((Target)Play.Own(peerB, Fighter).GetAbility(Smite)!, null,
            Play.EntityOf<Actor>(peerB, A, Archer)).IsValid.Should().BeTrue();
        Play.EndPlanningPhase(session);

        foreach (var peer in session.Peers)
            Play.EntityOf<Actor>(peer, B, Fighter).Behaviours
                .Should().NotContain(behaviour => behaviour.Blueprint.Id.Equals(Bound), "its origin was destroyed");
    }

    [Fact]
    public void I4_AStockpileTrigger_ShouldRemoveTheBehaviour_WhenThePlayersResourcesChange()
    {
        var session = Scenario([Fighter]).WithMap("0...1").Start();
        var peerA = session.Peer(A);
        var fighter = Play.Own(peerA, Fighter);
        peerA.LocalPlayer.UseInstant((Instant)fighter.GetAbility(Rally)!).IsValid.Should().BeTrue();
        Play.Turn(session);
        Play.EndPlanningPhase(session);
        Play.UntilInAction(session, fighter);
        Play.PlayActionPhase(session); // turn 2's action phase ends: the rally ends and its final effect applies greed

        // Greed lasts until death: only its trigger (the next stockpile update, with the planning phase's income)
        // removes it
        foreach (var peer in session.Peers)
            Play.EntityOf<Actor>(peer, A, Fighter).Behaviours
                .Should().NotContain(behaviour => behaviour.Blueprint.Id.Equals(Greedy));
    }

    [Fact]
    public void I6_TargetFilters_AndBehaviourConditions_ShouldLimitWhatAnAbilityDoes()
    {
        var session = Scenario([Leader, Fighter]).WithMap("00..11").Start();
        var peerA = session.Peer(A);
        var fighter = Play.Own(peerA, Fighter);
        peerA.LocalPlayer.UseTarget((Target)Play.Own(peerA, Leader).GetAbility(Hex)!, null, fighter).IsValid
            .Should().BeTrue("the target is in range; the filter applies to the effect");
        Play.EndPlanningPhase(session);
        foreach (var peer in session.Peers)
            Play.EntityOf<Actor>(peer, A, Fighter).Behaviours.Should()
                .NotContain(behaviour => behaviour.Blueprint.Id.Equals(Hexed), "hex only takes enemies");
        Play.PlayActionPhase(session);

        peerA.LocalPlayer.UseInstant((Instant)fighter.GetAbility(Rally)!).IsValid.Should().BeTrue();
        Play.Turn(session);
        peerA.LocalPlayer.UseInstant((Instant)fighter.GetAbility(Focus)!).IsValid
            .Should().BeFalse("focus applies the rally buff only while the fighter doesn't have it");
    }

    [Fact]
    public void I1_AnActionBasedDuration_ShouldCountOnlyItsOwnersActions()
    {
        var session = Scenario([Archer, Fighter]).WithMap("00..11").Start();
        var peerA = session.Peer(A);
        var archer = Play.Own(peerA, Archer);
        var target = Play.EntityOf<Unit>(peerA, B, Fighter);
        Play.UntilInAction(session, archer);
        peerA.LocalPlayer.UseTarget((Target)archer.GetAbility(Drain)!, null, target).IsValid.Should().BeTrue();
        Play.EndTurnOf(session, archer); // executed when the archer's action ends: crippled until its owner's next action ends

        var game = peerA.Game;
        for (var actions = 0; actions < 20; actions++)
        {
            foreach (var peer in session.Peers)
                Crippled(Play.EntityOf<Unit>(peer, B, Fighter)).Should().BeTrue("its own action hasn't ended yet");

            if (game.Turns.CurrentPhase.Equals(TurnPhase.Planning))
            {
                Play.EndPlanningPhase(session);
                continue;
            }

            var actor = game.Turns.ActorInAction!;
            Play.EndTurnOf(session, actor);
            if (actor.Equals(target) is false)
                continue;

            foreach (var peer in session.Peers)
            {
                var fighter = Play.EntityOf<Unit>(peer, B, Fighter);
                Crippled(fighter).Should().BeFalse("its own action ended");
                fighter.Movement.MaxAmount.Should().Be(3, "the change is reverted");
            }

            return;
        }

        throw new InvalidOperationException("The crippled fighter never acted.");
    }

    [Fact]
    public void I5_NothingOfADestroyedEntity_ShouldKeepRunning()
    {
        var session = Scenario([Fighter]).WithMap("0...1").Start();
        var peerA = session.Peer(A);
        var peerB = session.Peer(B);
        var fighter = Play.Own(peerA, Fighter);
        var rally = (Instant)fighter.GetAbility(Rally)!;
        peerA.LocalPlayer.UseInstant(rally).IsValid.Should().BeTrue();
        Play.Turn(session); // rallied (until the end of the next action phase), the rally's cooldown running

        var buff = fighter.Behaviours.Single(behaviour => behaviour.Blueprint.Id.Equals(RallyBuff));
        peerB.LocalPlayer.UseTarget((Target)Play.Own(peerB, Fighter).GetAbility(Smite)!, null,
            Play.EntityOf<Actor>(peerB, A, Fighter)).IsValid.Should().BeTrue();
        Play.EndPlanningPhase(session);
        peerA.Game.Entities.GetById(fighter.InstanceId).Should().BeNull("smitten");
        var cooldown = rally.Cooldown.GetText();
        var duration = buff.Duration.GetText();
        var destroyedAt = session.Log.Count;

        Play.PlayActionPhase(session);
        Play.Turn(session);
        Play.Turn(session);

        rally.Cooldown.GetText().Should().Be(cooldown, "a destroyed actor's cooldowns don't count down");
        buff.Duration.GetText().Should().Be(duration, "a destroyed actor's behaviours don't count down");
        session.Log.Skip(destroyedAt).OfType<AbilityExecutionRequestedEvent>()
            .Should().NotContain(request => request.SourceActorId.Equals(fighter.InstanceId), "its abilities stopped");
    }

    private static bool Crippled(Actor actor) => actor.Behaviours.Any(behaviour => behaviour.Blueprint.Id.Equals(
        GameplayTestBlueprint.Crippled));
}
