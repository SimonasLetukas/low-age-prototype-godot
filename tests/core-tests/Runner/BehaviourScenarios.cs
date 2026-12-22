using FluentAssertions;
using LowAgeCommon;
using LowAgeTests.Core;
using static LowAgeTests.Runner.GameplayTestBlueprint;

namespace LowAgeTests.Runner;

using Actor = LowAgeCore.Actor;
using Doodad = LowAgeCore.Doodad;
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

    /// <summary>Faction A's archer reaches faction B's units; everyone has room to step aside.</summary>
    private const string MudField = """
        ........
        ........
        ..0011..
        ..0011..
        ........
        ........
        """;

    [Fact]
    public void I7_ADoodadLandingOnAUnit_ShouldDebuffItThroughItsNextAction_AndHurtItWhenThatStarts()
    {
        var session = Scenario([Archer, Fighter]).WithMap(MudField).Start();
        var archer = Play.EntityOf<Unit>(session.Peer(A), A, Archer);
        var fighter = Play.EntityOf<Unit>(session.Peer(B), B, Fighter);
        var damageFrom = new List<Guid>();
        session.Peer(B).Game.Entities.FinalDamageDone += (to, from, _, _) =>
        {
            if (to.Equals(fighter))
                damageFrom.Add(from.InstanceId);
        };
        Spill(session, A, fighter.PrimaryPosition);

        foreach (var seen in OnEveryPeer(session, fighter))
        {
            IsMuddied(seen).Should().BeTrue("it landed on it");
            seen.Stats.Vision!.MaxAmount.Should().Be(3, "6 - 3");
            seen.Stats.Health!.CurrentAmount.Should().Be(10, "it only hurts when its action starts");
        }

        Play.UntilInAction(session, fighter);
        foreach (var seen in OnEveryPeer(session, fighter))
        {
            seen.Stats.Health!.CurrentAmount.Should().Be(9);
            IsMuddied(seen).Should().BeTrue();
        }
        damageFrom.Should().Equal([archer.InstanceId], "the damage is the thrower's, not the doodad's");

        StepOutOfTheMud(session, fighter);
        OnEveryPeer(session, fighter).Should().OnlyContain(seen => IsMuddied(seen), "it sticks through the action");

        Play.EndTurnOf(session, fighter);
        foreach (var seen in OnEveryPeer(session, fighter))
        {
            IsMuddied(seen).Should().BeFalse("it walked out");
            seen.Stats.Vision!.MaxAmount.Should().Be(6);
        }
    }

    [Fact]
    public void I7_ADoodadsDamage_ShouldStayTheThrowers_AfterTheirDeath()
    {
        var session = Scenario([Archer, Fighter]).WithMap(MudField).Start();
        var archer = Play.EntityOf<Unit>(session.Peer(A), A, Archer);
        var fighter = Play.EntityOf<Unit>(session.Peer(B), B, Fighter);
        var damageFrom = new List<Guid>();
        foreach (var peer in session.Peers)
            peer.Game.Entities.FinalDamageDone += (to, from, _, _) =>
            {
                if (to.Equals(fighter))
                    damageFrom.Add(from.InstanceId);
            };
        Spill(session, A, fighter.PrimaryPosition);
        foreach (var seen in OnEveryPeer(session, archer).ToList())
            seen.Destroy(null);

        Play.UntilInAction(session, fighter);

        OnEveryPeer(session, fighter).Should().OnlyContain(seen => seen.Stats.Health!.CurrentAmount.Equals(9f));
        damageFrom.Should().HaveCount(session.Peers.Count).And.OnlyContain(id => id == archer.InstanceId);
    }

    [Fact]
    public void I7_AUnitStayingInADoodad_ShouldBeDebuffedAnew_WhenItsActionEnds_AndOutliveItByOneAction()
    {
        var session = Scenario([Archer, Fighter]).WithMap(MudField).Start();
        var fighter = Play.EntityOf<Unit>(session.Peer(B), B, Fighter);
        Spill(session, A, fighter.PrimaryPosition);
        Play.UntilInAction(session, fighter);
        var first = fighter.Behaviours.Single(behaviour => behaviour.Blueprint.Id.Equals(Muddied));

        Play.EndTurnOf(session, fighter);
        fighter.Behaviours.Single(behaviour => behaviour.Blueprint.Id.Equals(Muddied)).Should()
            .NotBeSameAs(first, "the first ended with its action, then it was still in the puddle");

        Play.PlayActionPhase(session);
        foreach (var peer in session.Peers)
            peer.Game.Entities.All.OfType<Doodad>().Should().BeEmpty("the puddle dried up");
        OnEveryPeer(session, fighter).Should().OnlyContain(seen => IsMuddied(seen), "the mud still sticks");

        Play.UntilInAction(session, fighter);
        fighter.Stats.Health!.CurrentAmount.Should().Be(8, "hurt at the start of two actions");
        Play.EndTurnOf(session, fighter);
        OnEveryPeer(session, fighter).Should().OnlyContain(seen => IsMuddied(seen) == false, "nothing muddies it anew");
    }

    [Fact]
    public void I8_WalkingThroughADoodad_ShouldDebuffAtOnce_OnlyForThatAction()
    {
        // The builders act after the archers (lower initiative)
        var session = Scenario([Archer, Builder]).WithMap(MudField).Start();
        var peerB = session.Peer(B);
        var builder = Play.EntityOf<Unit>(peerB, B, Builder);
        var puddle = peerB.Game.Movement.GetReach(builder).Select(point => point.Position)
            .Where(position => Math.Abs(position.X - builder.PrimaryPosition.X)
                               + Math.Abs(position.Y - builder.PrimaryPosition.Y) == 1)
            .MinBy(position => position.X);
        Spill(session, A, puddle);
        Play.UntilInAction(session, builder);
        IsMuddied(builder).Should().BeFalse("it stands next to it");

        MoveTo(session, builder, point => point.Equals(puddle));
        OnEveryPeer(session, builder).Should().OnlyContain(seen => IsMuddied(seen), "it walked into it");
        MoveTo(session, builder, point => point.Equals(puddle) is false);
        OnEveryPeer(session, builder).Should().OnlyContain(seen => IsMuddied(seen));

        Play.EndTurnOf(session, builder);
        foreach (var seen in OnEveryPeer(session, builder))
        {
            IsMuddied(seen).Should().BeFalse("its action ended outside");
            seen.Stats.Health!.CurrentAmount.Should().Be(6, "no action of its started muddied");
        }
    }

    [Fact]
    public void I8_PassingOverADoodad_ShouldDebuffAtOnce_OnlyForThatAction()
    {
        // Faction B starts in a corridor: going right, a unit passes over every tile on the way
        var session = Scenario([Archer, Builder]).WithMap("""
            00.......
            00.......
            ^^^^^^^^.
            11.......
            """).Start();
        var builder = Play.EntityOf<Unit>(session.Peer(B), B, Builder);
        var puddle = new Vector2Int(3, 3);
        Spill(session, A, puddle);
        Play.UntilInAction(session, builder);
        IsMuddied(builder).Should().BeFalse();

        MoveTo(session, builder, point => point.Equals(new Vector2Int(4, 3)));

        foreach (var seen in OnEveryPeer(session, builder))
        {
            seen.PrimaryPosition.Should().Be(new Vector2Int(4, 3), "it went past the puddle");
            IsMuddied(seen).Should().BeTrue("it walked over the puddle");
        }

        Play.EndTurnOf(session, builder);
        foreach (var seen in OnEveryPeer(session, builder))
        {
            IsMuddied(seen).Should().BeFalse("its action ended outside");
            seen.Stats.Health!.CurrentAmount.Should().Be(6, "no action of its started muddied");
        }
    }

    [Fact]
    public void I9_AGrowingDoodad_ShouldDebuffWhomItReaches_AndStayOnTheMap()
    {
        var session = Scenario([Archer, Builder]).WithMap("""
            ......
            .0011.
            .0011.
            ......
            """).Start();
        var peerA = session.Peer(A);
        var corner = new Vector2Int(0, 0);
        Spill(session, A, corner);
        var reached = peerA.Game.Entities.All.OfType<Unit>()
            .Where(unit => unit.PrimaryPosition is { X: <= 1, Y: <= 1 }).ToList();
        reached.Should().NotBeEmpty();
        reached.Should().OnlyContain(unit => IsMuddied(unit) == false, "it covers one tile so far");

        Play.PlayActionPhase(session);

        foreach (var peer in session.Peers)
        {
            var puddle = peer.Game.Entities.All.OfType<Doodad>().Single();
            puddle.OccupyingPositions.Should().BeEquivalentTo(new Area(0, 0, 2, 2).ToList(), "3×3 cut at the corner");
            puddle.OccupyingPositions.Should().OnlyContain(position => peer.Game.Map!.Grid.GetTile(position, false)!
                .GetDoodads().Contains(puddle));
        }
        foreach (var unit in peerA.Game.Entities.All.OfType<Unit>())
            OnEveryPeer(session, unit).Should().OnlyContain(seen => IsMuddied(seen) == reached.Contains(unit));
    }

    [Fact]
    public void I9_OverlappingDoodads_ShouldDebuffOnce()
    {
        var session = Scenario([Archer, Fighter]).WithMap(MudField).Start();
        var fighter = Play.EntityOf<Unit>(session.Peer(B), B, Fighter);
        var left = fighter.PrimaryPosition - new Vector2Int(1, 0);
        var right = fighter.PrimaryPosition + new Vector2Int(1, 0);
        Play.EndPlanningPhase(session);
        foreach (var archer in session.Peer(A).Game.Turns.CurrentInitiativeQueue
                     .Where(actor => actor.Blueprint.Id.Equals(Archer)).ToList())
            Spill(session, archer.Player, archer.Player.Equals(A) ? left : right); // in the order they act

        Play.PlayActionPhase(session);

        foreach (var peer in session.Peers)
        {
            peer.Game.Map!.Grid.GetTile(fighter.PrimaryPosition, false)!.GetDoodads().Should()
                .HaveCount(2, "they grew over each other");
            ((Unit)peer.Game.Entities.GetById(fighter.InstanceId)!).Behaviours
                .Count(behaviour => behaviour.Blueprint.Id.Equals(Muddied)).Should().Be(1);
        }
    }

    [Fact]
    public void I10_AUnitKilledWhenItsActionStarts_ShouldLoseItsAction_AndTheGameGoesOn()
    {
        var session = Scenario([Archer, Fighter, Builder]).WithMap(MudField).Start();
        var fighter = Play.EntityOf<Unit>(session.Peer(B), B, Fighter);
        foreach (var seen in OnEveryPeer(session, fighter).ToList())
            seen.Stats.Health!.Apply(Change.SetCurrent, 1);
        Spill(session, A, fighter.PrimaryPosition);
        Play.PlayActionPhase(session);

        Play.Turn(session);

        foreach (var peer in session.Peers)
        {
            peer.Game.Entities.GetById(fighter.InstanceId).Should().BeNull("the mud killed it");
            peer.Game.Turns.CurrentPhase.Should().Be(TurnPhase.Planning, "the others acted and the turn ended");
        }
    }

    private static bool IsMuddied(Unit unit)
        => unit.Behaviours.Any(behaviour => behaviour.Blueprint.Id.Equals(Muddied));

    private static IEnumerable<Unit> OnEveryPeer(LowAgeRunner.Session session, Unit unit)
        => session.Peers.Select(peer => (Unit)peer.Game.Entities.GetById(unit.InstanceId)!);

    /// <summary>The player's archer, once in action, spills a puddle onto the position; its action ends.</summary>
    private static void Spill(LowAgeRunner.Session session, Player player, Vector2Int position)
    {
        var peer = session.Peer(player);
        var archer = Play.EntityOf<Unit>(peer, player, Archer);
        Play.UntilInAction(session, archer);
        peer.LocalPlayer.UseTarget((Target)archer.GetAbility(GameplayTestBlueprint.Spill)!,
            peer.Game.Map!.Grid.GetTile(position, false)!, null).Message.Should().BeNullOrEmpty();
        session.Run();
        Play.EndTurnOf(session, archer);
    }

    private static void MoveTo(LowAgeRunner.Session session, Unit unit, Func<Vector2Int, bool> where)
    {
        var peer = session.Peer(unit.Player);
        var target = peer.Game.Movement.GetMoveTargets(unit).First(point => where(point.Position)
                                                                             && point.Position != unit.PrimaryPosition);
        peer.LocalPlayer.RequestMove(unit, target).Message.Should().BeNullOrEmpty();
        session.Run();
    }

    private static void StepOutOfTheMud(LowAgeRunner.Session session, Unit unit) => MoveTo(session, unit, position
        => session.Peer(unit.Player).Game.Map!.Grid.GetTile(position, false)!.GetDoodads().Any() is false);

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
