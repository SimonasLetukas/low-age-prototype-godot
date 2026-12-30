using FluentAssertions;
using LowAgeCommon;
using LowAgeRunner;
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
        peerA.LocalPlayer.UseTarget((Target)Play.Own(peerA, Leader).GetAbility(Hex)!, null, fighter).Message
            .Should().Be(LowAgeCore.AbilityValidator.EffectsFindTargets.NothingToActOn.Message,
                "in range, but its only effect's filter takes enemies: it would do nothing");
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
    public void I1_AUnitSlowedBeforeItsAction_ShouldNotGetFurther_EitherAtOnceOrInParts()
    {
        var session = Scenario([Archer], [Builder]).WithMap("""
            00..11......
            00..11......
            """).Start();
        var peerA = session.Peer(A);
        var peerB = session.Peer(B);
        var archer = Play.Own(peerA, Archer);
        var builder = (Unit)Play.Own(peerB, Builder);
        var full = builder.Movement.MaxAmount;
        Play.UntilInAction(session, archer);
        peerA.LocalPlayer.UseTarget((Target)archer.GetAbility(Drain)!, null,
            Play.EntityOf<Unit>(peerA, B, Builder)).IsValid.Should().BeTrue();
        Play.EndTurnOf(session, archer);
        Play.UntilInAction(session, builder);

        foreach (var peer in session.Peers)
        {
            var slowed = Play.EntityOf<Unit>(peer, B, Builder);
            slowed.Movement.MaxAmount.Should().Be(full - 1, "slowed after its movement was restored for the phase");
            slowed.Movement.CurrentAmount.Should().BeLessThan(full, "what it has left is slowed too");
        }

        var moved = 0;
        while (builder.ActionEconomy.CanMove && moved < 10)
        {
            var next = builder.PrimaryPosition + new LowAgeCommon.Vector2Int(1, 0);
            var step = peerB.Game.Movement.GetMoveTargets(builder).FirstOrDefault(point => point.Position.Equals(next));
            if (step is null)
                break;

            peerB.LocalPlayer.RequestMove(builder, step).IsValid.Should().BeTrue();
            session.Run();
            moved++;
        }

        moved.Should().Be(full - 1, "tile by tile it gets no further than in one move");
    }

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
    public void I7_ADoodadGrowingInStages_ShouldGrowAroundWhereItLanded_ATurnEach_ReachingWhoeverItGrowsOnto()
    {
        var content = Content([Archer], [Fighter]);
        var spread = new BehaviourId("test-puddle-spread");
        var settled = content.Behaviours.OfType<Data.Buff>().Single(buff => buff.Id.Equals(PuddleSettled));
        content.Effects.Add(new Data.ApplyBehaviour(new EffectId("test-puddle-spreads"), [spread], target: Location.Self));
        content.Behaviours[content.Behaviours.IndexOf(settled)] = new Data.Buff(PuddleSettled, "Settled", "",
            initialModifications: settled.InitialModifications, finalEffects: [new EffectId("test-puddle-spreads")],
            endsAt: settled.EndsAt);
        content.Behaviours.Add(new Data.Buff(spread, "Spread", "", initialModifications: [new SizeModification(Change.SetMax, 5)],
            finalEffects: settled.FinalEffects, endsAt: Data.EndsAt.EndOf.This.ActionPhase));
        var session = new ScenarioBuilder(content).WithPlayers(CoreTestData.Revelators, CoreTestData.Uee).WithMap("""
            0........
            .........
            .........
            .........
            .....1...
            .........
            .........
            """).Start();
        var fighter = Play.EntityOf<Unit>(session.Peer(B), B, Fighter);
        fighter.PrimaryPosition.Should().Be(new LowAgeCommon.Vector2Int(5, 4));
        Spill(session, A, new LowAgeCommon.Vector2Int(3, 3));

        Play.PlayActionPhase(session);
        PuddleShouldCover(2, 2, 3);
        IsMuddied(fighter).Should().BeFalse("two tiles from where it landed");

        Play.Turn(session);
        PuddleShouldCover(1, 1, 5);
        OnEveryPeer(session, fighter).Should().OnlyContain(seen => IsMuddied(seen), "the last stage reaches it");

        Play.Turn(session);
        session.Peers.Should().OnlyContain(peer => peer.Game.Entities.All.OfType<Doodad>().Any() == false, "it dried up");
        return;

        void PuddleShouldCover(int x, int y, int size)
        {
            foreach (var peer in session.Peers)
            {
                var puddle = peer.Game.Entities.All.OfType<Doodad>().Single();
                puddle.PrimaryPosition.Should().Be(new LowAgeCommon.Vector2Int(x, y));
                puddle.Size.Should().Be(new LowAgeCommon.Vector2Int(size, size));
            }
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

    private const string TrailMap = """
        .........
        .0.......
        .........
        .........
        .......1.
        """;

    [Fact]
    public void I11_TheCart_ShouldLeaveAnEmberOnEveryTileItMovesOff_NoneWhileItStays()
    {
        var session = Scenario([Hauler]).WithMap(TrailMap).Start();
        var peerA = session.Peer(A);
        var hauler = Play.EntityOf<Unit>(peerA, A, Hauler);
        Play.UntilInAction(session, hauler);
        var start = hauler.PrimaryPosition;

        Move(session, hauler, start + new Vector2Int(3, 0));
        foreach (var peer in session.Peers)
            EmberPositions(peer).Should().BeEquivalentTo([start, start + new Vector2Int(1, 0)],
                "the cart moved off these two tiles, one behind the hauler");

        Move(session, hauler, start + new Vector2Int(2, 1));
        foreach (var peer in session.Peers)
        {
            EmberPositions(peer).Should().HaveCount(2, "the cart stayed while the hauler went round it");
            Play.EntityOf<Unit>(peer, A, Hauler).Stats.Health!.CurrentAmount.Should()
                .Be(8, "a move never burns the hauler with the embers it leaves");
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void I28_DoodadsOfDifferentTypes_ShouldShareATile_WhicheverComesFirst_EachDoingItsPart(bool isPuddleFirst)
    {
        var session = Scenario([Hauler, Archer, Scout, Builder], [Brute]).WithMap(TrailMap)
            .WithOptions(new GameOptions(DeterministicInitiative: true, UseLineOfSight: false)).Start();
        var peerA = session.Peer(A);
        var hauler = Play.EntityOf<Unit>(peerA, A, Hauler);
        var start = hauler.PrimaryPosition;
        if (isPuddleFirst)
        {
            Spill(session, A, start);
            foreach (var peer in session.Peers)
                CoveringTypes(peer, start).Should().BeEquivalentTo([Puddle], "spilled under the cart, which occupies it");
        }

        Play.UntilInAction(session, hauler);
        Move(session, hauler, start + new Vector2Int(3, 0));
        Play.EndTurnOf(session, hauler);
        if (isPuddleFirst is false)
            Spill(session, A, start);

        foreach (var peer in session.Peers)
        {
            CoveringTypes(peer, start).Should().BeEquivalentTo([Puddle, Ember]);
            EmberPositions(peer).Should().OnlyHaveUniqueItems("one ember per tile all the same");
        }

        // Acting before the hauler does again (its embers go then): after it, or between the archer and it
        var next = Play.EntityOf<Unit>(peerA, A, isPuddleFirst ? Builder : Scout);
        Play.UntilInAction(session, next);
        var health = next.Stats.Health!.CurrentAmount;
        Move(session, next, start);

        foreach (var seen in OnEveryPeer(session, next))
        {
            IsMuddied(seen).Should().BeTrue("by the puddle");
            seen.Stats.Health!.CurrentAmount.Should().BeLessThanOrEqualTo(health - 2, "by the ember");
        }
    }

    private static List<DoodadId> CoveringTypes(LowAgeRunner.Peer peer, Vector2Int at) => peer.Game.Map!.Grid
        .GetTile(at, false)!.GetDoodads().Select(doodad => (DoodadId)doodad.Blueprint.Id).ToList();

    [Fact]
    public void I12_GoingOntoOrOverAnEmber_ShouldHurt_CreditedToTheHauler_OnceThroughTheHaulerAndItsCart()
    {
        var session = Scenario([Hauler]).WithMap(TrailMap).Start();
        var peerA = session.Peer(A);
        var hauler = Play.EntityOf<Unit>(peerA, A, Hauler);
        Play.UntilInAction(session, hauler);
        var start = hauler.PrimaryPosition;
        start.X.Should().BeGreaterThan(0, "the hauler walks back past where it started");
        Move(session, hauler, start + new Vector2Int(2, 0));
        EmberPositions(peerA).Should().BeEquivalentTo([start]);
        var damage = new List<(LowAgeCore.Entity Target, Actor Source, int Amount)>();
        peerA.Game.Entities.FinalDamageDone += (target, source, amount, _) => damage.Add((target, source, amount));

        Move(session, hauler, start + new Vector2Int(-1, 0));

        damage.Should().Equal([(hauler, hauler, 2)], "the hauler passed over the ember and its cart was dragged onto " +
                                                       "it in the same move: hurt once, by the hauler's own ember");
        foreach (var peer in session.Peers)
        {
            CartOf(peer).PrimaryPosition.Should().Be(start, "dragged onto the ember");
            Play.EntityOf<Unit>(peer, A, Hauler).Stats.Health!.CurrentAmount.Should().Be(8 - 2);
        }
    }

    [Fact]
    public void I13_AnEmberAppearingUnderAUnit_ShouldHurtItOnlyAtTheStartOfItsAction_AndGoAtTheHaulersNext()
    {
        var session = Scenario([Hauler, Fighter]).WithMap(TrailMap).Start();
        var peerA = session.Peer(A);
        var hauler = Play.EntityOf<Unit>(peerA, A, Hauler);
        var fighter = Play.EntityOf<Unit>(peerA, A, Fighter);
        var start = hauler.PrimaryPosition;
        var underTheTrail = start + new Vector2Int(1, 0);
        Play.UntilInAction(session, fighter);
        Move(session, fighter, underTheTrail);
        Play.EndTurnOf(session, fighter);
        Play.UntilInAction(session, hauler);

        Move(session, hauler, start + new Vector2Int(4, 0));
        foreach (var peer in session.Peers)
        {
            EmberPositions(peer).Should().Contain(underTheTrail, "the cart was dragged over the fighter, its ally");
            Play.EntityOf<Unit>(peer, A, Fighter).Stats.Health!.CurrentAmount.Should().Be(10, "not when it appears");
        }

        Play.EndTurnOf(session, hauler);
        Play.UntilInAction(session, fighter);
        foreach (var peer in session.Peers)
        {
            Play.EntityOf<Unit>(peer, A, Fighter).Stats.Health!.CurrentAmount.Should().Be(10 - 2,
                "it started its action on the ember");
            EmberPositions(peer).Should().NotBeEmpty("embers go at the start of the hauler's action, not the fighter's");
        }

        Play.EndTurnOf(session, fighter);
        Play.UntilInAction(session, hauler);
        foreach (var peer in session.Peers)
            EmberPositions(peer).Should().BeEmpty("gone at the start of the hauler's next action");
    }

    [Fact]
    public void I12_AUnitWalkingAlongTheTrail_ShouldBeHurtByEveryEmberItGoesOntoOrOver()
    {
        var session = Scenario([Hauler, Fighter]).WithMap(TrailMap).Start();
        var peerA = session.Peer(A);
        var hauler = Play.EntityOf<Unit>(peerA, A, Hauler);
        var fighter = Play.EntityOf<Unit>(peerA, A, Fighter);
        var start = hauler.PrimaryPosition;
        start.X.Should().BeGreaterThan(0, "the fighter waits on the hauler's left");
        Play.UntilInAction(session, fighter);
        Move(session, fighter, start + new Vector2Int(-1, 0));
        Play.EndTurnOf(session, fighter);
        Play.UntilInAction(session, hauler);
        Move(session, hauler, start + new Vector2Int(4, 0));
        EmberPositions(peerA).Should().BeEquivalentTo(
            [start, start + new Vector2Int(1, 0), start + new Vector2Int(2, 0)]);
        Play.EndTurnOf(session, hauler);

        Play.UntilInAction(session, fighter);
        var before = fighter.Stats.Health!.CurrentAmount;
        Move(session, fighter, start + new Vector2Int(2, 0));

        foreach (var peer in session.Peers)
            Play.EntityOf<Unit>(peer, A, Fighter).Stats.Health!.CurrentAmount.Should().Be(before - 3 * 2,
                "it passed over two embers and stopped on a third: each hurts it");
    }

    [Fact]
    public void I14_TheCart_ShouldLeaveEmbersOnHighGround()
    {
        var session = Scenario([Tower, Hauler]).WithMap("""
            .........
            .000.....
            .000.....
            .000.111.
            .....111.
            .....111.
            .........
            """).Start();
        var peerA = session.Peer(A);
        var hauler = Play.EntityOf<Unit>(peerA, A, Hauler);
        var towerTiles = Play.EntityOf<LowAgeCore.Structure>(peerA, A, Tower).OccupyingPositions.ToHashSet();

        for (var turn = 0; turn < 6 && CartOf(peerA).IsPointOnHighGround is false; turn++)
        {
            Play.UntilInAction(session, hauler);
            var cart = CartOf(peerA);
            var targets = peerA.Game.Movement.GetMoveTargets(hauler)
                .Where(point => point.Position.Equals(hauler.PrimaryPosition) is false).ToList();
            var target = targets.Where(point => point.IsHighGround && towerTiles.Contains(point.Position))
                             .MaxBy(point => Distance(point.Position, cart.PrimaryPosition))
                         ?? targets.MinBy(point => towerTiles.Min(tile => Distance(point.Position, tile)))!;
            peerA.LocalPlayer.RequestMove(hauler, target).Message.Should().BeNullOrEmpty();
            session.Run();
            Play.EndTurnOf(session, hauler);
        }

        CartOf(peerA).IsPointOnHighGround.Should().BeTrue("the cart followed the hauler onto the tower");
        Play.UntilInAction(session, hauler);
        var down = peerA.Game.Movement.GetMoveTargets(hauler).Where(point => point.IsLowGround)
            .MaxBy(point => Distance(point.Position, CartOf(peerA).PrimaryPosition))!;
        peerA.LocalPlayer.RequestMove(hauler, down).Message.Should().BeNullOrEmpty("the hauler walks back down");
        session.Run();

        foreach (var peer in session.Peers)
        {
            var onHighGround = EmbersOf(peer).Where(ember => ember.IsPointOnHighGround).ToList();
            onHighGround.Should().NotBeEmpty("the cart moved off a high ground tile");
            foreach (var ember in onHighGround)
                peer.Game.Map!.Grid.GetTile(ember.PrimaryPosition, true)!.GetDoodads().Should().Contain(ember);
        }
    }

    [Fact]
    public void I15_TheEmbers_ShouldGoWithTheHauler()
    {
        var session = Scenario([Hauler, Fighter]).WithMap(TrailMap).Start();
        var peerA = session.Peer(A);
        var peerB = session.Peer(B);
        var hauler = Play.EntityOf<Unit>(peerA, A, Hauler);
        Play.UntilInAction(session, hauler);
        Move(session, hauler, hauler.PrimaryPosition + new Vector2Int(3, 0));
        EmberPositions(peerA).Should().NotBeEmpty();
        Play.EndTurnOf(session, hauler);

        var smite = (Target)Play.Own(peerB, Fighter).GetAbility(Smite)!;
        Play.PlayActionPhase(session);
        peerB.LocalPlayer.UseTarget(smite, null, peerB.Game.Entities.GetById(hauler.InstanceId)).Message
            .Should().BeNullOrEmpty();
        Play.EndPlanningPhase(session);

        foreach (var peer in session.Peers)
        {
            peer.Game.Entities.GetById(hauler.InstanceId).Should().BeNull();
            EmbersOf(peer).Should().BeEmpty("the embers go when the hauler, their chain's origin, is destroyed");
        }
    }

    [Fact]
    public void I16_AUnitKilledByEmbersOnItsMove_ShouldDieOnTheFirst_EndItsAction_AndTheNextActionStart()
    {
        var session = Scenario([Hauler, Fighter]).WithMap(TrailMap).Start();
        var peerA = session.Peer(A);
        var hauler = Play.EntityOf<Unit>(peerA, A, Hauler);
        var fighter = Play.EntityOf<Unit>(peerA, A, Fighter);
        var start = hauler.PrimaryPosition;
        start.X.Should().BeGreaterThan(0, "the fighter waits on the hauler's left");
        Play.UntilInAction(session, fighter);
        Move(session, fighter, start + new Vector2Int(-1, 0));
        Play.EndTurnOf(session, fighter);
        Play.UntilInAction(session, hauler);
        Move(session, hauler, start + new Vector2Int(4, 0));
        Play.EndTurnOf(session, hauler);
        Play.UntilInAction(session, fighter);
        var diedAt = new Dictionary<LowAgeRunner.Peer, Vector2Int>();
        foreach (var peer in session.Peers)
        {
            Play.EntityOf<Unit>(peer, A, Fighter).Stats.Health!.Apply(Change.SetCurrent, 2);
            peer.Game.Entities.EntityDestroyed += (entity, _, _) =>
            {
                if (entity.InstanceId == fighter.InstanceId)
                    diedAt[peer] = entity.PrimaryPosition;
            };
        }

        Move(session, fighter, start + new Vector2Int(2, 0));

        foreach (var peer in session.Peers)
        {
            peer.Game.Entities.GetById(fighter.InstanceId).Should().BeNull("the first ember it went over killed it");
            diedAt[peer].Should().Be(start, "it died on the first ember, where the cart started, going no further");
            peer.Game.Map!.Grid.GetTile(start + new Vector2Int(2, 0), false)!.GetOccupants().Should()
                .NotContain(fighter, "it never got to its move's end");
            peer.Game.Turns.ActorInAction.Should().NotBeNull().And.NotBe(fighter,
                "its action ended at once and the next actor's started, without anyone ending it");
            peer.Game.Turns.CurrentInitiativeQueue.Should().NotContain(fighter);
        }

        Play.UntilInAction(session, hauler);
        foreach (var peer in session.Peers)
            EmberPositions(peer).Should().BeEmpty("the game went on: gone at the start of the hauler's next action");
    }

    [Fact]
    public void I17_ALargerCart_ShouldBeCreatedOverItsHauler_AndLeaveEmbersOnEveryTileOfItsFootprintItMovesOff()
    {
        var session = Scenario([Ox]).WithMap("""
            ............
            .00.........
            .00.........
            ............
            ..........11
            ..........11
            """).Start();
        var peerA = session.Peer(A);
        var ox = Play.EntityOf<Unit>(peerA, A, Ox);
        var start = ox.PrimaryPosition;
        foreach (var peer in session.Peers)
            WagonOf(peer).OccupyingPositions.Should().BeEquivalentTo(Play.EntityOf<Unit>(peer, A, Ox)
                .OccupyingPositions, "created around the ox's centre, a wagon of its size covers it");

        Play.UntilInAction(session, ox);
        Move(session, ox, start + new Vector2Int(5, 0));

        foreach (var peer in session.Peers)
        {
            var wagon = WagonOf(peer).OccupyingPositions;
            wagon.Should().OnlyContain(position => position.Y == start.Y || position.Y == start.Y + 1,
                "it followed the ox along its rows");
            var swept = Enumerable.Range(start.X, wagon.Max(position => position.X) - start.X + 1)
                .SelectMany(x => new[] { new Vector2Int(x, start.Y), new Vector2Int(x, start.Y + 1) });
            EmberPositions(peer).Should().BeEquivalentTo(swept.Except(wagon),
                "an ember on every tile of its footprint it moved off, on both of its rows");
            EmberPositions(peer).Should().Contain(position => position.Y == start.Y + 1,
                "its second row leaves embers too, not only the row of its primary position");
        }
    }

    [Fact]
    public void I18_AUnitDecaying_ShouldLoseOneMoreHealthAtTheEndOfEachOfItsActions_AndNothingBetween()
    {
        var session = Scenario([Grub], [Fighter]).WithMap("0...1").Start();
        var grub = Play.EntityOf<Unit>(session.Peer(A), A, Grub);
        var expectedHealth = 7;

        for (var action = 1; action <= 3; action++)
        {
            Play.UntilInAction(session, grub);
            foreach (var seen in OnEveryPeer(session, grub))
                seen.Stats.Health!.CurrentAmount.Should().Be(expectedHealth,
                    "nothing hurts it at its birth, at other actors' actions, at phase ends or at its action's start");

            Play.EndTurnOf(session, grub);
            expectedHealth -= action;
            foreach (var seen in OnEveryPeer(session, grub))
            {
                seen.Stats.Health!.CurrentAmount.Should().Be(expectedHealth, $"its action {action} ended");
                Stacked(seen, Decaying).Should().Be(action, "a decay more after each of its actions");
                Stacked(seen, Withering).Should().Be(1, "the withering renews itself");
            }
        }
    }

    [Fact]
    public void I18_AUnitDecaying_ShouldDieAtTheEndOfTheActionTheDecayReachesItsHealth_AndTheGameGoesOn()
    {
        // The marker stays on the map, so the grub's death doesn't leave its player without entities (a loss)
        var session = Scenario([Grub, Marker], [Fighter]).WithMap("00...1").Start();
        var grub = Play.EntityOf<Unit>(session.Peer(A), A, Grub);
        var attachedAfterDeath = 0;
        var startedAfterDeath = 0;
        var destroyed = false;
        grub.Destroyed += (_, _, _) => destroyed = true;
        grub.BehaviourAttached += _ => attachedAfterDeath += destroyed ? 1 : 0;
        grub.BehaviourStarted += _ => startedAfterDeath += destroyed ? 1 : 0;

        for (var action = 1; action <= 3; action++)
        {
            Play.UntilInAction(session, grub);
            Play.EndTurnOf(session, grub);
        }

        Play.UntilInAction(session, grub);
        grub.Stats.Health!.CurrentAmount.Should().Be(1, "1, 2 and 3 taken at its first three actions' ends");
        Play.EndTurnOf(session, grub);

        foreach (var peer in session.Peers)
        {
            peer.Game.Entities.GetById(grub.InstanceId).Should().BeNull("4 more at the end of its fourth action");
            peer.Game.Turns.ActorInAction.Should().NotBe(grub, "its action ended as usual");
        }

        destroyed.Should().BeTrue();
        attachedAfterDeath.Should().Be(0, "its debuffs' renewals apply nothing to it once it is dead");
        startedAfterDeath.Should().Be(0, "the decay that killed it as it started ended with it");
        Play.PlayActionPhase(session);
        Play.Turn(session);
        session.Peers[0].Game.Turns.CurrentPhase.Should().Be(TurnPhase.Planning, "the game goes on");
    }

    [Fact]
    public void I18_AUnitDecaying_ShouldDecayOnInAContinuedSave()
    {
        var session = Scenario([Grub], [Fighter]).WithMap("0...1").Start();
        var peerA = session.Peer(A);
        var grub = Play.EntityOf<Unit>(peerA, A, Grub);
        for (var action = 1; action <= 2; action++)
        {
            Play.UntilInAction(session, grub);
            Play.EndTurnOf(session, grub);
        }

        var save = LowAgeCore.Save.Of(peerA.Game, LowAgeRunner.SaveReplay.Serializer.Serialize, "test",
            DateTimeOffset.UtcNow);
        var continued = Scenario([Grub], [Fighter]).WithMap("0...1").Continuing(save).Start();
        var continuedGrub = Play.EntityOf<Unit>(continued.Peer(A), A, Grub);
        continuedGrub.Stats.Health!.CurrentAmount.Should().Be(4, "1 and 2 taken before the save");
        Stacked(continuedGrub, Decaying).Should().Be(2);

        Play.UntilInAction(continued, continuedGrub);
        Play.EndTurnOf(continued, continuedGrub);
        foreach (var seen in OnEveryPeer(continued, continuedGrub))
            seen.Stats.Health!.CurrentAmount.Should().Be(1, "3 more at the end of its third action");
    }

    private static int Stacked(Unit unit, BehaviourId behaviour)
        => unit.Behaviours.Count(each => each.Blueprint.Id.Equals(behaviour));

    private static Doodad WagonOf(LowAgeRunner.Peer peer) => peer.Game.Entities.All.OfType<Doodad>()
        .Single(doodad => doodad.Blueprint.Id.Equals(Wagon) && doodad.Player.Equals(A));

    private static int Distance(Vector2Int a, Vector2Int b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));

    private static List<Doodad> EmbersOf(LowAgeRunner.Peer peer) => peer.Game.Entities.All.OfType<Doodad>()
        .Where(doodad => doodad.Blueprint.Id.Equals(Ember) && doodad.Lifecycle.IsBeingDestroyed is false).ToList();

    private static List<Vector2Int> EmberPositions(LowAgeRunner.Peer peer)
        => EmbersOf(peer).Select(ember => ember.PrimaryPosition).ToList();

    private static Doodad CartOf(LowAgeRunner.Peer peer) => peer.Game.Entities.All.OfType<Doodad>()
        .Single(doodad => doodad.Blueprint.Id.Equals(Cart) && doodad.Player.Equals(A));

    /// <summary>The unit moves to the low ground tile, one of its move targets.</summary>
    private static void Move(LowAgeRunner.Session session, Unit unit, Vector2Int to)
    {
        var peer = session.Peer(unit.Player);
        var target = peer.Game.Movement.GetMoveTargets(unit)
            .FirstOrDefault(point => point.Position.Equals(to) && point.IsLowGround);
        target.Should().NotBeNull($"{to} is a move target of {unit}");
        peer.LocalPlayer.RequestMove(unit, target!).Message.Should().BeNullOrEmpty();
        session.Run();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void I19_APuddleReachingEitherOfAPair_ShouldMuddyBothOnce_EachHurtAtTheStartOfItsOwnAction_NothingShared(
        bool onTheLeechsTile)
    {
        var session = Scenario([Leech, Archer], [Tusker]).WithMap(MudField).Start();
        var peerA = session.Peer(A);
        var leech = Play.EntityOf<Unit>(peerA, A, Leech);
        var tusker = Play.EntityOf<Unit>(peerA, B, Tusker);
        MovementAndVisionScenarios.SeizeBeside(session, leech, tusker);
        OnEveryPeer(session, tusker).Should().OnlyContain(seen => seen.GetAbility(Fade)!.Disabled,
            "a seized unit uses no planning-phase ability");

        var spilledOn = onTheLeechsTile
            ? leech.PrimaryPosition
            : tusker.OccupyingPositions.MaxBy(position => Distance(position, leech.PrimaryPosition));
        var leechHealth = leech.Stats.Health!.CurrentAmount;
        var tuskerHealth = tusker.Stats.Health!.CurrentAmount;
        var tuskerHurt = new List<(Guid To, float LeechHealth)>();
        peerA.Game.Entities.FinalDamageDone += (to, _, _, _) =>
            tuskerHurt.Add((to.InstanceId, Seen(peerA, leech).Stats.Health!.CurrentAmount));
        Spill(session, A, spilledOn);
        foreach (var peer in session.Peers)
        {
            IsMuddied(Seen(peer, leech)).Should().BeTrue(onTheLeechsTile
                ? "the puddle landed on it" : "the puddle reached only the tusker's far tile, shared with its leech");
            IsMuddied(Seen(peer, tusker)).Should().BeTrue();
            Seen(peer, leech).Behaviours.Count(behaviour => behaviour.Blueprint.Id.Equals(Muddied)).Should().Be(1);
        }

        Play.UntilInAction(session, leech);
        tuskerHurt.First().Should().Be((tusker.InstanceId, leechHealth),
            "the tusker's own mud, when its action started (skipped, it can neither attack nor move), not shared");
        foreach (var peer in session.Peers)
        {
            Seen(peer, leech).Stats.Health!.CurrentAmount.Should().Be(leechHealth - 1, "its own mud, at its start");
            Seen(peer, tusker).Stats.Health!.CurrentAmount.Should().Be(tuskerHealth - 1);
        }
    }

    [Fact]
    public void I19_ALeech_ShouldOnlyMoveWithItsPreysMovement_ThePreyAttackingAnyTeamButNotMove_EachFreeAfter()
    {
        var session = Scenario([Leech, Archer], [Bomber, Builder]).WithMap(MudField).Start();
        var peerA = session.Peer(A);
        var peerB = session.Peer(B);
        var leech = Play.EntityOf<Unit>(peerA, A, Leech);
        var bomber = Play.EntityOf<Unit>(peerA, B, Bomber);
        MovementAndVisionScenarios.SeizeBeside(session, leech, bomber);

        foreach (var peer in session.Peers)
        {
            var seizing = Seen(peer, leech);
            var seized = Seen(peer, bomber);
            seizing.Movement.MaxAmount.Should().Be(2, "the bomber's maximum movement, copied");
            seizing.ActionEconomy.AttacksDisabled.Should().BeTrue("the leech can't attack");
            seizing.GetAbility(Latch)!.Disabled.Should().BeTrue("nor use abilities, its passives included");
            seized.ActionEconomy.MovementDisabled.Should().BeTrue("the seized unit doesn't move");
            seized.GetAbility(Blast)!.Disabled.Should().BeTrue("nor uses an action-phase ability");
        }

        Play.EndTurnOf(session, Play.EntityOf<Unit>(peerA, A, Leech));
        var theirBomber = Play.EntityOf<Unit>(peerB, B, Bomber);
        var builder = Play.EntityOf<Unit>(peerB, B, Builder);
        CombatScenarios.Approach(session, builder, theirBomber);
        Play.EndTurnOf(session, builder);
        Play.UntilInAction(session, theirBomber);
        theirBomber.ActionEconomy.CanMove.Should().BeFalse("it doesn't move in its action");
        peerB.LocalPlayer.RequestAttack(theirBomber, Play.EntityOf<Unit>(peerB, A, Leech), AttackType.Melee).IsValid
            .Should().BeFalse("it never attacks the leech on it");
        var builderHealth = builder.Stats.Health!.CurrentAmount;
        peerB.LocalPlayer.RequestAttack(theirBomber, builder, AttackType.Melee).Message.Should()
            .BeNullOrEmpty("it attacks any team, its own player's units too");
        session.Run();
        OnEveryPeer(session, builder).Should().OnlyContain(seen => seen.Stats.Health!.CurrentAmount < builderHealth);
        Play.EndTurnOf(session, theirBomber);

        var archer = Play.EntityOf<Unit>(peerA, A, Archer);
        for (var turn = 0; turn < 8 && peerA.Game.Entities.GetById(bomber.InstanceId) is not null; turn++)
        {
            Play.UntilInAction(session, archer);
            var target = peerA.Game.Entities.GetById(bomber.InstanceId)!;
            if (peerA.Game.Combat.ValidateAttack(archer, target, AttackType.Ranged).IsValid)
                peerA.LocalPlayer.RequestAttack(archer, target, AttackType.Ranged).IsValid.Should().BeTrue();
            session.Run();
            Play.EndTurnOf(session, archer);
        }

        foreach (var peer in session.Peers)
        {
            peer.Game.Entities.GetById(bomber.InstanceId).Should().BeNull("the archer killed the bomber");
            var freed = Seen(peer, leech);
            freed.Behaviours.Should().BeEmpty();
            freed.Movement.MaxAmount.Should().Be(4, "its own movement, given back");
            freed.ActionEconomy.AttacksDisabled.Should().BeFalse();
            freed.GetAbility(Latch)!.Disabled.Should().BeFalse();
        }
    }

    #region Custom areas around a rotatable structure (the palisade: an aura at one end, spikes at the other)

    /// <summary>Faction A's builder (0, 0), drover (0, 1) and fighters (0, 2) and (1, 0); faction B far away.</summary>
    private const string PalisadeField = """
        000.........
        000.........
        000.........
        ............
        ............
        ............
        .........111
        .........111
        """;

    private static readonly Vector2Int PalisadeAt = new(2, 2);

    private static LowAgeRunner.Session PalisadeScenario()
        => Scenario([Builder, Drover, Fighter, Fighter], [Fighter]).WithMap(PalisadeField).Start();

    /// <summary>
    /// A's builder walks to (2, 4) (from where it reaches every turned palisade's tiles, away from the other units' ways), then
    /// places a palisade at (2, 2), turned clockwise the number of times (placed at once).
    /// </summary>
    private static void BuildPalisade(LowAgeRunner.Session session, int turns)
    {
        var peerA = session.Peer(A);
        var builder = Play.EntityOf<Unit>(peerA, A, Builder);
        var spot = new Vector2Int(2, 4);
        for (var turn = 0; turn < 3 && builder.PrimaryPosition.Equals(spot) is false; turn++)
        {
            Play.UntilInAction(session, builder);
            Move(session, builder, peerA.Game.Movement.GetMoveTargets(builder).Where(point => point.IsLowGround)
                .MinBy(point => Math.Abs(point.Position.X - spot.X) + Math.Abs(point.Position.Y - spot.Y))!.Position);
            Play.PlayActionPhase(session);
        }

        builder.PrimaryPosition.Should().Be(spot);

        var construct = (LowAgeCore.Build)Play.Own(peerA, Builder).GetAbility(Construct)!;
        var preview = peerA.LocalPlayer.BeginPlacement(construct, Palisade);
        for (var turn = 0; turn < turns; turn++)
            preview.Rotate();
        preview.MoveTo(PalisadeAt).Should().BeTrue("the palisade fits there");
        peerA.LocalPlayer.ConfirmPlacement(preview).IsValid.Should().BeTrue();
        session.Run();
    }

    private static HashSet<Vector2Int> Tiles(int x0, int y0, int x1, int y1)
        => (from x in Enumerable.Range(x0, x1 - x0 + 1) from y in Enumerable.Range(y0, y1 - y0 + 1)
            select new Vector2Int(x, y)).ToHashSet();

    public static IEnumerable<object[]> PalisadeAreasByTurns() =>
    [
        // Unturned (2×1 at (2, 2)): the aura around the first tile, the spikes around the second
        [0, Tiles(1, 1, 2, 3), Tiles(3, 1, 4, 3)],
        // A quarter turn (1×2): the aura above, the spikes below
        [1, Tiles(1, 1, 3, 2), Tiles(1, 3, 3, 4)],
        // Half a turn: the ends swapped
        [2, Tiles(3, 1, 4, 3), Tiles(1, 1, 2, 3)],
        // Three quarters: the aura below, the spikes above
        [3, Tiles(1, 3, 3, 4), Tiles(1, 1, 3, 2)]
    ];

    [Theory]
    [MemberData(nameof(PalisadeAreasByTurns))]
    public void I21_ATurnedStructuresCustomAreas_ShouldTurnWithIt_OnEveryPeer(int turns, HashSet<Vector2Int> aura,
        HashSet<Vector2Int> spikes)
    {
        var session = PalisadeScenario();
        BuildPalisade(session, turns);
        Play.EndPlanningPhase(session);

        foreach (var peer in session.Peers)
        {
            var palisade = Play.EntityOf<Actor>(peer, A, Palisade);
            ((LowAgeCore.Passive)palisade.GetAbility(Guard)!).GetTargetPositions().Should().BeEquivalentTo(aura);
            ((LowAgeCore.Passive)palisade.GetAbility(Spikes)!).GetTargetPositions().Should().BeEquivalentTo(spikes);
        }

        var fighter = Play.EntityOf<Unit>(session.Peer(A), A, Fighter, new Vector2Int(0, 2));
        Play.UntilInAction(session, fighter);
        Move(session, fighter, new Vector2Int(1, 2));
        foreach (var peer in session.Peers)
            IsGuarded(Seen(peer, fighter)).Should().Be(aura.Contains(new Vector2Int(1, 2)), "only in the aura");
    }

    [Fact]
    public void I21_AUnitInAStructuresAura_ShouldBeGuardedUntilItLeaves_AndAUnitByItsSpikesHurtAtEachActionPhaseStart()
    {
        var session = PalisadeScenario();
        BuildPalisade(session, 0);
        var peerA = session.Peer(A);
        var guarded = Play.EntityOf<Unit>(peerA, A, Fighter, new Vector2Int(0, 2));
        var spiked = Play.EntityOf<Unit>(peerA, A, Fighter, new Vector2Int(1, 0));

        Play.UntilInAction(session, guarded);
        Move(session, guarded, new Vector2Int(1, 2));
        foreach (var peer in session.Peers)
            IsGuarded(Seen(peer, guarded)).Should().BeTrue("guarded as it enters");

        Play.UntilInAction(session, spiked);
        Move(session, spiked, new Vector2Int(3, 1));
        Play.PlayActionPhase(session);
        Play.EndPlanningPhase(session);
        foreach (var peer in session.Peers)
        {
            Seen(peer, spiked).Stats.Health!.CurrentAmount.Should().Be(8, "spiked when the action phase starts");
            IsGuarded(Seen(peer, spiked)).Should().BeFalse("by the spikes, not the aura");
            Seen(peer, guarded).Stats.Health!.CurrentAmount.Should().Be(10);
        }

        var save = LowAgeCore.Save.Of(peerA.Game, LowAgeRunner.SaveReplay.Serializer.Serialize, "test",
            DateTimeOffset.UtcNow);
        var continued = Scenario([Builder, Drover, Fighter, Fighter], [Fighter]).WithMap(PalisadeField)
            .Continuing(save).Start();
        var continuedGuarded = Seen(continued.Peer(A), guarded);
        IsGuarded(continuedGuarded).Should().BeTrue("still in the aura in the continued game");
        Play.UntilInAction(continued, continuedGuarded);
        Move(continued, continuedGuarded, new Vector2Int(0, 2));
        foreach (var peer in continued.Peers)
            IsGuarded(Seen(peer, guarded)).Should().BeFalse("it left the aura");

        Play.PlayActionPhase(continued);
        Play.EndPlanningPhase(continued);
        foreach (var peer in continued.Peers)
            Seen(peer, spiked).Stats.Health!.CurrentAmount.Should().Be(6, "spiked again");
    }

    [Fact]
    public void I21_AUnitCarriedIntoAnAura_ShouldBeGuardedAtOnce()
    {
        var session = PalisadeScenario();
        var peerA = session.Peer(A);
        var drover = Play.EntityOf<Unit>(peerA, A, Drover, new Vector2Int(0, 1));
        var hitched = Play.EntityOf<Unit>(peerA, A, Fighter, new Vector2Int(0, 2));
        BuildPalisade(session, 0);
        peerA.LocalPlayer.UseTarget((Target)drover.GetAbility(Hitch)!, null, hitched).IsValid.Should().BeTrue();

        Play.UntilInAction(session, drover);
        Move(session, drover, new Vector2Int(3, 1));
        foreach (var peer in session.Peers)
        {
            Seen(peer, hitched).PrimaryPosition.Should().Be(new Vector2Int(2, 1), "dragged a tile behind, into the aura");
            IsGuarded(Seen(peer, hitched)).Should().BeTrue("carried in, guarded at once");
            IsGuarded(Seen(peer, drover)).Should().BeFalse("the drover stands by the spikes");
        }
    }

    private static bool IsGuarded(Unit unit) => unit.Behaviours.Any(behaviour => behaviour.Blueprint.Id.Equals(Guarded));

    #endregion

    private const string ReinforceField = """
        00..11
        00..11
        """;

    [Fact]
    public void I20_ABuffEndingWhenItsOriginIsInterrupted_ShouldGoWithoutItsFinalChange_WhenItsOriginIsSilenced()
    {
        var session = Scenario([Builder, Bomber, Archer, Marker]).WithMap(ReinforceField).Start();
        var peerA = session.Peer(A);
        var peerB = session.Peer(B);
        var builder = Play.Own(peerA, Builder);
        var reinforce = (Target)builder.GetAbility(Reinforce)!;
        var marker = Play.EntityOf<Actor>(peerA, A, Marker);
        peerA.LocalPlayer.UseTarget(reinforce, null, marker).IsValid.Should().BeTrue();
        Play.EndPlanningPhase(session);
        foreach (var peer in session.Peers)
            Play.EntityOf<Actor>(peer, A, Marker).Behaviours
                .Should().Contain(behaviour => behaviour.Blueprint.Id.Equals(Reinforced));

        var bomber = Play.Own(peerB, Bomber);
        Play.UntilInAction(session, bomber);
        peerB.LocalPlayer.UseTarget((Target)bomber.GetAbility(Hush)!, null, Play.EntityOf<Unit>(peerB, A, Builder))
            .IsValid.Should().BeTrue();
        Play.EndTurnOf(session, bomber);

        foreach (var peer in session.Peers)
        {
            Play.EntityOf<Actor>(peer, A, Builder).AbilitiesDisabled.Should().BeTrue("hushed");
            Play.EntityOf<Actor>(peer, A, Marker).Behaviours.Should()
                .NotContain(behaviour => behaviour.Blueprint.Id.Equals(Reinforced), "its origin was interrupted");
        }

        reinforce.FocusQueue.Should().BeEmpty("silencing cancels the looping reinforcement");
        Play.PlayActionPhase(session);
        foreach (var peer in session.Peers)
            Play.EntityOf<Actor>(peer, A, Marker).Stats.Health!.MaxAmount.Should().Be(5, "the reinforcement never landed");
    }

    [Fact]
    public void I20_ABuffEndingWhenItsOriginIsInterrupted_ShouldStayWhenItsOriginIsOnlyDamaged()
    {
        var session = Scenario([Builder, Bomber, Archer, Marker]).WithMap(ReinforceField).Start();
        var peerA = session.Peer(A);
        var peerB = session.Peer(B);
        var builder = Play.Own(peerA, Builder);
        peerA.LocalPlayer.UseTarget((Target)builder.GetAbility(Reinforce)!, null, Play.EntityOf<Actor>(peerA, A, Marker))
            .IsValid.Should().BeTrue();
        Play.EndPlanningPhase(session);

        var archer = Play.Own(peerB, Archer);
        Play.UntilInAction(session, archer);
        peerB.LocalPlayer.UseTarget((Target)archer.GetAbility(Pierce)!, null, Play.EntityOf<Unit>(peerB, A, Builder))
            .IsValid.Should().BeTrue();
        Play.EndTurnOf(session, archer);
        Play.EntityOf<Actor>(peerA, A, Builder).Stats.Health!.CurrentAmount.Should().BeLessThan(6, "pierced");
        Play.PlayActionPhase(session);

        foreach (var peer in session.Peers)
            Play.EntityOf<Actor>(peer, A, Marker).Stats.Health!.MaxAmount.Should().Be(6, "damage doesn't interrupt");
    }

    #region A formation (the hoplite: an aura for its own kind, never itself)

    /// <summary>Faction A's fighter at (1, 0); faction B's three hoplites in a row at (4, 0), (5, 0) and (6, 0).</summary>
    private const string RowField = """
        .0..111.
        ........
        ........
        """;

    private static LowAgeRunner.Session RowScenario() => Scenario([Fighter], [Hoplite, Hoplite, Hoplite])
        .WithMap(RowField).Start();

    private static Unit HopliteAt(LowAgeRunner.Peer peer, int x, int y)
        => Play.EntityOf<Unit>(peer, B, Hoplite, new Vector2Int(x, y));

    private static int InFormation(Unit unit) => unit.Behaviours.Count(behaviour => behaviour.Blueprint.Id.Equals(
        GameplayTestBlueprint.InFormation));

    [Fact]
    public void I22_UnitsInFormation_ShouldEachBeBuffedOnce_FromThePlanningPhaseThroughTheActionPhase_OnEveryPeer()
    {
        var session = RowScenario();
        Play.Turn(session);

        foreach (var peer in session.Peers)
        foreach (var x in new[] { 4, 5, 6 })
        {
            InFormation(HopliteAt(peer, x, 0)).Should().Be(1, "next to another hoplite, buffed once however many");
            HopliteAt(peer, x, 0).Stats.RangedArmour!.MaxAmount.Should().Be(3, "+2 from the planning phase's start");
        }

        Play.EndPlanningPhase(session);
        foreach (var peer in session.Peers)
        foreach (var x in new[] { 4, 5, 6 })
            HopliteAt(peer, x, 0).Stats.RangedArmour!.MaxAmount.Should()
                .Be(3, "still buffed when the action phase starts, before any action ended");
    }

    [Fact]
    public void I22_AUnitLeavingTheFormation_ShouldLoseItsBuff_AndOneItLeftAloneTooAtOnce()
    {
        var session = RowScenario();
        Play.Turn(session);
        var peerB = session.Peer(B);

        var end = HopliteAt(peerB, 6, 0);
        Play.UntilInAction(session, end);
        Move(session, end, new Vector2Int(7, 2));
        foreach (var peer in session.Peers)
        {
            InFormation(Seen(peer, end)).Should().Be(0, "alone once it left");
            Seen(peer, end).Stats.RangedArmour!.MaxAmount.Should().Be(1);
            InFormation(HopliteAt(peer, 5, 0)).Should().Be(1, "still next to (4, 0)");
        }

        Play.EndTurnOf(session, end);
        var middle = HopliteAt(peerB, 5, 0);
        Play.UntilInAction(session, middle);
        Move(session, middle, new Vector2Int(5, 2));
        foreach (var peer in session.Peers)
        {
            InFormation(Seen(peer, middle)).Should().Be(0, "the one it left stops buffing it at once");
            InFormation(HopliteAt(peer, 4, 0)).Should().Be(0, "its own formation leaves the one it left at once too");
            HopliteAt(peer, 4, 0).Stats.RangedArmour!.MaxAmount.Should().Be(1);
        }
    }

    /// <summary>Faction A's hoplite at (3, 0); faction B's hoplites at (3, 1) and (4, 1).</summary>
    private const string CornerField = """
        ...0...
        ...11..
        .......
        """;

    [Fact]
    public void I22_TheFormation_ShouldCountCorners_ButNotAnEnemysUnitsOfItsKind()
    {
        var session = Scenario([Hoplite], [Hoplite, Hoplite]).WithMap(CornerField).Start();
        Play.Turn(session);
        foreach (var peer in session.Peers)
            InFormation(Play.EntityOf<Unit>(peer, A, Hoplite)).Should().Be(0, "its neighbours are enemies");

        var stepping = HopliteAt(session.Peer(B), 4, 1);
        Play.UntilInAction(session, stepping);
        Move(session, stepping, new Vector2Int(4, 2));
        Play.PlayActionPhase(session);

        foreach (var peer in session.Peers)
        {
            InFormation(HopliteAt(peer, 3, 1)).Should().Be(1, "a corner is adjacent");
            InFormation(HopliteAt(peer, 4, 2)).Should().Be(1, "a corner is adjacent");
            InFormation(Play.EntityOf<Unit>(peer, A, Hoplite)).Should().Be(0, "still only enemies next to it");
        }
    }

    /// <summary>Faction A's leader at (0, 0) and fighter at (0, 1); faction B's hoplites at (2, 0) and (3, 0).</summary>
    private const string PairField = """
        0.11
        0...
        """;

    [Fact]
    public void I22_ASilencedUnit_ShouldGiveNoFormation_ButStillBeBuffedByTheOthers()
    {
        var session = Scenario([Leader, Fighter], [Hoplite, Hoplite]).WithMap(PairField).Start();
        Play.Turn(session);
        var peerA = session.Peer(A);

        peerA.LocalPlayer.UseTarget((Target)Play.Own(peerA, Leader).GetAbility(Hex)!, null,
            HopliteAt(peerA, 2, 0)).IsValid.Should().BeTrue();
        Play.EndPlanningPhase(session);

        foreach (var peer in session.Peers)
        {
            HopliteAt(peer, 2, 0).AbilitiesDisabled.Should().BeTrue("hexed");
            InFormation(HopliteAt(peer, 2, 0)).Should().Be(1, "the other's formation still buffs it");
            InFormation(HopliteAt(peer, 3, 0)).Should().Be(0, "a silenced hoplite gives no formation");
        }
    }

    [Fact]
    public void I22_TheFormation_ShouldEndForTheSurvivor_WhenTheOtherDies()
    {
        var session = Scenario([Leader, Fighter], [Hoplite, Hoplite]).WithMap(PairField).Start();
        Play.Turn(session);
        var peerA = session.Peer(A);
        foreach (var peer in session.Peers)
            InFormation(HopliteAt(peer, 3, 0)).Should().Be(1);

        peerA.LocalPlayer.UseTarget((Target)Play.Own(peerA, Fighter).GetAbility(Smite)!, null,
            HopliteAt(peerA, 2, 0)).IsValid.Should().BeTrue("A smites a hoplite");
        Play.EndPlanningPhase(session);

        foreach (var peer in session.Peers)
        {
            peer.Game.Entities.All.OfType<Unit>().Count(unit => unit.Blueprint.Id.Equals(Hoplite)).Should().Be(1);
            InFormation(HopliteAt(peer, 3, 0)).Should().Be(0, "alone once the other died");
        }
    }

    /// <summary>Faction B's mound and two hoplites; faction A's fighter far away.</summary>
    private const string MoundPairField = """
        ..............
        .0............
        ..............
        .......1111...
        .......1111...
        .......1111...
        ..............
        ..............
        """;

    [Fact]
    public void I22_TheFormation_ShouldHold_BetweenAUnitOnHighGroundAndOneNextToItBelow()
    {
        var session = Scenario([Fighter], [Mound, Hoplite, Hoplite]).WithMap(MoundPairField).Start();
        var peerB = session.Peer(B);
        var mound = Play.Own(peerB, Mound);
        var moundTiles = mound.OccupyingPositions.ToHashSet();
        var hoplites = peerB.Game.Entities.All.OfType<Unit>().Where(unit => unit.Blueprint.Id.Equals(Hoplite))
            .OrderBy(unit => unit.InstanceId).ToList();
        var (climber, below) = (hoplites[0], hoplites[1]);

        static int Chebyshev(Vector2Int a, Vector2Int b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));
        bool AtTheMoundsEdge(Vector2Int position) => moundTiles.Contains(position)
            && moundTiles.Count(tile => Chebyshev(tile, position) <= 1) < 9;
        for (var turn = 0; turn < 6 && (climber.IsPointOnHighGround && AtTheMoundsEdge(climber.PrimaryPosition)) is false;
             turn++)
        {
            Play.UntilInAction(session, climber);
            var targets = peerB.Game.Movement.GetMoveTargets(climber).ToList();
            var target = targets.FirstOrDefault(point => point.IsHighGround && AtTheMoundsEdge(point.Position))
                         ?? targets.MinBy(point => Chebyshev(point.Position, mound.PrimaryPosition))!;
            peerB.LocalPlayer.RequestMove(climber, target).Message.Should().BeNullOrEmpty();
            session.Run();
            Play.EndTurnOf(session, climber);
        }

        climber.IsPointOnHighGround.Should().BeTrue("it climbed its mound");
        bool NextToTheClimberBelow(Vector2Int position) => moundTiles.Contains(position) is false
                                                           && Chebyshev(position, climber.PrimaryPosition) == 1;
        for (var turn = 0; turn < 6 && NextToTheClimberBelow(below.PrimaryPosition) is false; turn++)
        {
            Play.UntilInAction(session, below);
            var targets = peerB.Game.Movement.GetMoveTargets(below)
                .Where(point => point.IsLowGround && point.Position.Equals(below.PrimaryPosition) is false).ToList();
            var target = targets.FirstOrDefault(point => NextToTheClimberBelow(point.Position))
                         ?? targets.MinBy(point => Chebyshev(point.Position, climber.PrimaryPosition))!;
            peerB.LocalPlayer.RequestMove(below, target).Message.Should().BeNullOrEmpty();
            session.Run();
            Play.EndTurnOf(session, below);
        }

        NextToTheClimberBelow(below.PrimaryPosition).Should().BeTrue("it stands next to the climber, below it");
        Play.PlayActionPhase(session);
        foreach (var peer in session.Peers)
        {
            Seen(peer, climber).IsPointOnHighGround.Should().BeTrue();
            InFormation(Seen(peer, climber)).Should().Be(1, "the highest tile next to it holds the other");
            InFormation(Seen(peer, below)).Should().Be(1, "the highest tile next to it holds the climber");
        }
    }

    [Fact]
    public void I22_AContinuedGame_ShouldKeepTheFormation_AndGoOnWithIt()
    {
        var session = RowScenario();
        Play.Turn(session);
        var save = LowAgeCore.Save.Of(session.Peer(B).Game, LowAgeRunner.SaveReplay.Serializer.Serialize, "test",
            DateTimeOffset.UtcNow);

        var continued = Scenario([Fighter], [Hoplite, Hoplite, Hoplite]).WithMap(RowField).Continuing(save).Start();
        foreach (var peer in continued.Peers)
        foreach (var x in new[] { 4, 5, 6 })
            InFormation(HopliteAt(peer, x, 0)).Should().Be(1, "in the continued game too");

        var end = HopliteAt(continued.Peer(B), 6, 0);
        Play.UntilInAction(continued, end);
        Move(continued, end, new Vector2Int(7, 2));
        foreach (var peer in continued.Peers)
            InFormation(Seen(peer, end)).Should().Be(0, "the formation goes on acting in the continued game");
    }

    #endregion

    #region Auras acting on a move as it happens (before the doodads it enters act)

    /// <summary>Faction A's archer at (3, 0); faction B's hoplites at (3, 2) and (4, 2).</summary>
    private const string PuddleFormationField = """
        ...0....
        ........
        ...11...
        ........
        ........
        """;

    private static LowAgeRunner.Session PuddleFormationScenario() => Scenario([Archer], [Hoplite, Hoplite])
        .WithMap(PuddleFormationField)
        .WithOptions(new GameOptions(UseLineOfSight: false, ResearchEnabled: true, DeterministicInitiative: true))
        .Start();

    /// <summary>On every peer: whether the unit was in formation each time it was muddied.</summary>
    private static List<bool> InFormationWhenMuddied(LowAgeRunner.Session session, Unit unit)
    {
        var seen = new List<bool>();
        foreach (var peer in session.Peers)
        {
            var peersUnit = Seen(peer, unit);
            peersUnit.BehaviourAttached += behaviour =>
            {
                if (behaviour.Blueprint.Id.Equals(Muddied))
                    seen.Add(InFormation(peersUnit) > 0);
            };
        }

        return seen;
    }

    [Fact]
    public void I23_AUnitLeavingAnAuraOntoADoodad_ShouldBeOutOfTheAuraWhenTheDoodadActs_OnEveryPeer()
    {
        var session = PuddleFormationScenario();
        Play.Turn(session);
        var leaving = HopliteAt(session.Peer(B), 4, 2);
        var muddied = InFormationWhenMuddied(session, leaving);

        Spill(session, A, new Vector2Int(5, 3));
        Play.UntilInAction(session, leaving);
        Move(session, leaving, new Vector2Int(5, 3));

        muddied.Should().HaveCount(session.Peers.Count, "muddied as it stepped into the puddle, on every peer")
            .And.OnlyContain(inFormation => inFormation == false, "it left the formation before the puddle acted");
        foreach (var peer in session.Peers)
            InFormation(HopliteAt(peer, 3, 2)).Should().Be(0, "the one it left is alone at once");
    }

    [Fact]
    public void I23_AUnitEnteringAnAuraOntoADoodad_ShouldBeInTheAuraWhenTheDoodadActs_OnEveryPeer()
    {
        var session = PuddleFormationScenario();
        Play.Turn(session);
        var entering = HopliteAt(session.Peer(B), 4, 2);
        Play.UntilInAction(session, entering);
        Move(session, entering, new Vector2Int(6, 2));
        Play.PlayActionPhase(session);
        foreach (var peer in session.Peers)
            InFormation(Seen(peer, entering)).Should().Be(0, "apart");
        Play.PlayActionPhase(session);

        var muddied = InFormationWhenMuddied(session, entering);
        Spill(session, A, new Vector2Int(4, 3));
        Play.UntilInAction(session, entering);
        Move(session, entering, new Vector2Int(4, 3));

        muddied.Should().HaveCount(session.Peers.Count, "muddied as it stepped into the puddle, on every peer")
            .And.OnlyContain(inFormation => inFormation, "it was in formation (a corner) before the puddle acted");
    }

    #endregion

    #region A mark consumed by another kind's attack (the spotter, like the Marksman's Critical Mark)

    /// <summary>
    /// Without initiative rolls, so the actions come in a known order: the spotter's first, then the archer's, the
    /// hoplite's and the builder's.
    /// </summary>
    private static LowAgeRunner.ScenarioBuilder MarkScenario(IList<EntityId> a, IList<EntityId> b,
        bool allowSameTeamCombat = false)
        => Scenario(a, b).WithOptions(new GameOptions(AllowSameTeamCombat: allowSameTeamCombat,
            DeterministicInitiative: true, UseLineOfSight: false, ResearchEnabled: true));

    /// <summary>Faction A's hoplite at (2, 1); faction B's units at (1, 2), (2, 2) and (3, 2), each next to it.</summary>
    private const string MarkField = """
        .....
        ..0..
        .111.
        .....
        """;

    private static bool IsSpotted(LowAgeRunner.Peer peer, LowAgeCore.Entity entity)
        => peer.Game.Entities.GetById(entity.InstanceId)!.Behaviours
            .Any(behaviour => behaviour.Blueprint.Id.Equals(Spotted));

    /// <summary>The attacker's player requests the attack, with the attacker and the target as its own peer sees them.</summary>
    private static void Attack(LowAgeRunner.Session session, Actor attacker, LowAgeCore.Entity target,
        AttackType attackType)
    {
        var peer = session.Peer(attacker.Player);
        peer.LocalPlayer.RequestAttack((Actor)peer.Game.Entities.GetById(attacker.InstanceId)!,
            peer.Game.Entities.GetById(target.InstanceId)!, attackType).Message.Should().BeNullOrEmpty();
        session.Run();
    }

    /// <summary>The spotter's ranged attack marks the unit, on every peer; then its action ends.</summary>
    private static void Spot(LowAgeRunner.Session session, Unit spotter, Unit target)
    {
        Play.UntilInAction(session, spotter);
        Attack(session, spotter, target, AttackType.Ranged);
        foreach (var peer in session.Peers)
            IsSpotted(peer, target).Should().BeTrue("the spotter's ranged hit marks the enemy unit it hits");
        Play.EndTurnOf(session, spotter);
    }

    /// <summary>The damage each peer's actor takes from now on: by whom, how much and of which type.</summary>
    private static Dictionary<LowAgeRunner.Peer, List<(Guid By, int Amount, DamageType Type)>> DamageTo(
        LowAgeRunner.Session session, Actor actor)
    {
        var hurt = session.Peers.ToDictionary(peer => peer, _ => new List<(Guid By, int Amount, DamageType Type)>());
        foreach (var peer in session.Peers)
            peer.Game.Entities.FinalDamageDone += (to, by, amount, type) =>
            {
                if (to.InstanceId.Equals(actor.InstanceId))
                    hurt[peer].Add((by.InstanceId, amount, type));
            };
        return hurt;
    }

    /// <summary>Faction A's hoplite and market at (2, 1) and (3, 1); faction B's spotter at (2, 2), next to both.</summary>
    private const string SpotField = """
        ......
        ..00..
        ..1...
        ......
        """;

    [Fact]
    public void I24_ASpottersRangedHit_ShouldMarkTheEnemyUnitItHits_NotAStructure_NorWithAMeleeHit_OnEveryPeer()
    {
        var session = MarkScenario([Hoplite, Market], [Spotter]).WithMap(SpotField).Start();
        var peerB = session.Peer(B);
        var spotter = Play.EntityOf<Unit>(peerB, B, Spotter);
        var hoplite = Play.EntityOf<Unit>(peerB, A, Hoplite);
        var market = Play.EntityOf<Actor>(peerB, A, Market);

        Play.UntilInAction(session, spotter);
        Attack(session, spotter, hoplite, AttackType.Melee);
        foreach (var peer in session.Peers)
            IsSpotted(peer, hoplite).Should().BeFalse("a melee hit marks nothing");

        Play.EndTurnOf(session, spotter);
        Play.UntilInAction(session, spotter);
        Attack(session, spotter, market, AttackType.Ranged);
        foreach (var peer in session.Peers)
            IsSpotted(peer, market).Should().BeFalse("only units are marked");

        Play.EndTurnOf(session, spotter);
        Spot(session, spotter, hoplite);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void I24_AnotherKindsAttack_ShouldConsumeTheMark_ItsDamageAfterTheHit_DealtByTheSpotter_AsPreviewed(
        bool ranged)
    {
        var session = MarkScenario([Hoplite], [Spotter, Archer, Builder]).WithMap(MarkField).Start();
        var peerB = session.Peer(B);
        var spotter = Play.EntityOf<Unit>(peerB, B, Spotter);
        var attacker = Play.EntityOf<Unit>(peerB, B, ranged ? Archer : Builder);
        var hoplite = Play.EntityOf<Unit>(peerB, A, Hoplite);
        var attackType = ranged ? AttackType.Ranged : AttackType.Melee;
        Spot(session, spotter, hoplite);

        Play.UntilInAction(session, attacker);
        var health = hoplite.Stats.Health!.CurrentAmount;
        var preview = hoplite.Vitals.PreviewAttack(attacker, attackType)[0].Damage;
        preview.Should().Be(3, "1 from the hit (its armour) and 2 from the mark (3 melee minus its melee armour)");
        var hurt = DamageTo(session, hoplite);
        Attack(session, attacker, hoplite, attackType);

        foreach (var peer in session.Peers)
        {
            IsSpotted(peer, hoplite).Should().BeFalse("another kind's attack consumed it");
            Seen(peer, hoplite).Stats.Health!.CurrentAmount.Should().Be(health - preview, "as previewed");
            hurt[peer].Should().Equal(new (Guid By, int Amount, DamageType Type)[]
                {
                    (attacker.InstanceId, 1, ranged ? DamageType.Ranged : DamageType.Melee),
                    (spotter.InstanceId, 2, DamageType.Melee)
                }, "the hit first, then the mark's melee damage, dealt by the spotter");
        }
    }

    [Fact]
    public void I24_AnotherSpottersHit_ShouldNotConsumeTheMark_AndASpottersHitInTheNextTurnRenewsIt()
    {
        var session = MarkScenario([Hoplite], [Spotter, Spotter]).WithMap(MarkField).Start();
        var peerB = session.Peer(B);
        var spotters = peerB.Game.Entities.All.OfType<Unit>()
            .Where(unit => unit.Player.Equals(B) && unit.Blueprint.Id.Equals(Spotter)).ToList();
        var hoplite = Play.EntityOf<Unit>(peerB, A, Hoplite);
        Spot(session, spotters[0], hoplite);

        var health = hoplite.Stats.Health!.CurrentAmount;
        Play.UntilInAction(session, spotters[1]);
        Attack(session, spotters[1], hoplite, AttackType.Ranged);
        foreach (var peer in session.Peers)
        {
            IsSpotted(peer, hoplite).Should().BeTrue("a spotter's attack doesn't consume a spotter's mark");
            Seen(peer, hoplite).Stats.Health!.CurrentAmount.Should().Be(health - 1, "only its hit");
        }

        Play.PlayActionPhase(session);
        Spot(session, spotters[0], hoplite);
        Play.PlayActionPhase(session);
        foreach (var peer in session.Peers)
            IsSpotted(peer, hoplite).Should().BeTrue("renewed in the second turn, past the end it had");

        Play.Turn(session);
        foreach (var peer in session.Peers)
            IsSpotted(peer, hoplite).Should().BeFalse("gone with the action phase after the one it was renewed in");
    }

    [Fact]
    public void I24_AnUnconsumedMark_ShouldLastUntilTheEndOfTheNextActionPhase()
    {
        var session = MarkScenario([Hoplite], [Spotter]).WithMap(MarkField).Start();
        var peerB = session.Peer(B);
        var hoplite = Play.EntityOf<Unit>(peerB, A, Hoplite);
        Spot(session, Play.EntityOf<Unit>(peerB, B, Spotter), hoplite);

        Play.PlayActionPhase(session);
        foreach (var peer in session.Peers)
            IsSpotted(peer, hoplite).Should().BeTrue("it lasts through the next action phase");

        Play.Turn(session);
        foreach (var peer in session.Peers)
            IsSpotted(peer, hoplite).Should().BeFalse();
    }

    [Fact]
    public void I24_AnAbilitysDamage_ShouldNotConsumeTheMark()
    {
        var session = MarkScenario([Hoplite], [Spotter, Archer]).WithMap(MarkField).Start();
        var peerB = session.Peer(B);
        var archer = Play.EntityOf<Unit>(peerB, B, Archer);
        var hoplite = Play.EntityOf<Unit>(peerB, A, Hoplite);
        Spot(session, Play.EntityOf<Unit>(peerB, B, Spotter), hoplite);

        var health = hoplite.Stats.Health!.CurrentAmount;
        Play.UntilInAction(session, archer);
        peerB.LocalPlayer.UseTarget((Target)archer.GetAbility(Pierce)!, null, hoplite).IsValid.Should().BeTrue();
        Play.EndTurnOf(session, archer);

        foreach (var peer in session.Peers)
        {
            Seen(peer, hoplite).Stats.Health!.CurrentAmount.Should().BeLessThan(health, "the ability hurt it");
            IsSpotted(peer, hoplite).Should().BeTrue("an ability's damage is no attack");
        }
    }

    [Fact]
    public void I24_AHitSharedThroughABody_ShouldNotConsumeTheMark_AnAttackAimedAtTheMarkedUnitDoes()
    {
        var session = MarkScenario([Leech, Archer, Spotter], [Tusker], allowSameTeamCombat: true)
            .WithMap(MudField).Start();
        var peerA = session.Peer(A);
        var leech = Play.EntityOf<Unit>(peerA, A, Leech);
        var archer = Play.EntityOf<Unit>(peerA, A, Archer);
        var tusker = Play.EntityOf<Unit>(peerA, B, Tusker);
        MovementAndVisionScenarios.SeizeBeside(session, leech, tusker);
        Play.EndTurnOf(session, leech);
        Spot(session, Play.EntityOf<Unit>(peerA, A, Spotter), tusker);

        var health = tusker.Stats.Health!.CurrentAmount;
        Play.UntilInAction(session, archer);
        Attack(session, archer, leech, AttackType.Ranged);
        foreach (var peer in session.Peers)
        {
            Seen(peer, tusker).Stats.Health!.CurrentAmount.Should().Be(health - 2, "its leech's hit is shared with it");
            IsSpotted(peer, tusker).Should().BeTrue("a hit shared with it is no attack on it");
        }

        Play.EndTurnOf(session, archer);
        Play.UntilInAction(session, archer);
        Attack(session, archer, tusker, AttackType.Ranged);
        foreach (var peer in session.Peers)
            IsSpotted(peer, tusker).Should().BeFalse("an attack aimed at it consumes it");
    }

    [Fact]
    public void I24_AHitKillingTheMarkedUnit_ShouldDealNothingMore()
    {
        var session = MarkScenario([Builder], [Spotter, Fighter]).WithMap(MarkField).Start();
        var peerB = session.Peer(B);
        var spotter = Play.EntityOf<Unit>(peerB, B, Spotter);
        var fighter = Play.EntityOf<Unit>(peerB, B, Fighter);
        var builder = Play.EntityOf<Unit>(peerB, A, Builder);
        Spot(session, spotter, builder);

        Play.UntilInAction(session, fighter);
        builder.Stats.Health!.CurrentAmount.Should().Be(4, "6, less the spotter's hit");
        var hurt = DamageTo(session, builder);
        Attack(session, fighter, builder, AttackType.Melee);

        foreach (var peer in session.Peers)
        {
            peer.Game.Entities.GetById(builder.InstanceId).Should().BeNull("the hit destroyed it");
            hurt[peer].Should().Equal(new (Guid By, int Amount, DamageType Type)[]
                {
                    (fighter.InstanceId, 1, DamageType.Pure), (fighter.InstanceId, 3, DamageType.Melee)
                }, "its venom (requested before the attack) and its hit, nothing from the spotter");
        }
    }

    /// <summary>Faction A's hoplite, builder and bomber at (1, 1) to (3, 1); faction B's spotter and archer below.</summary>
    private const string HushField = """
        .....
        .000.
        .11..
        .....
        """;

    [Fact]
    public void I24_ASilencedSpotter_ShouldMarkNothing_ItsMarkStillConsumed()
    {
        var session = MarkScenario([Hoplite, Builder, Bomber], [Spotter, Archer]).WithMap(HushField).Start();
        var peerA = session.Peer(A);
        var spotter = Play.EntityOf<Unit>(peerA, B, Spotter);
        var archer = Play.EntityOf<Unit>(peerA, B, Archer);
        var hoplite = Play.EntityOf<Unit>(peerA, A, Hoplite);
        var builder = Play.EntityOf<Unit>(peerA, A, Builder);
        var bomber = Play.EntityOf<Unit>(peerA, A, Bomber);
        Spot(session, spotter, hoplite);

        Play.UntilInAction(session, bomber);
        peerA.LocalPlayer.UseTarget((Target)bomber.GetAbility(Hush)!, null, spotter).IsValid.Should().BeTrue();
        session.Run();
        Play.EndTurnOf(session, bomber);
        Play.UntilInAction(session, spotter);
        Attack(session, spotter, builder, AttackType.Ranged);
        foreach (var peer in session.Peers)
            IsSpotted(peer, builder).Should().BeFalse("a silenced spotter's hit marks nothing");

        Play.EndTurnOf(session, spotter);
        var health = hoplite.Stats.Health!.CurrentAmount;
        Play.UntilInAction(session, archer);
        Attack(session, archer, hoplite, AttackType.Ranged);
        foreach (var peer in session.Peers)
        {
            IsSpotted(peer, hoplite).Should().BeFalse("its mark is still consumed");
            Seen(peer, hoplite).Stats.Health!.CurrentAmount.Should().Be(health - 3, "the hit and the mark's damage");
        }
    }

    [Fact]
    public void I24_AContinuedGame_ShouldKeepTheMark_AndConsumeIt()
    {
        var session = MarkScenario([Hoplite], [Spotter, Archer]).WithMap(MarkField).Start();
        var peerB = session.Peer(B);
        Spot(session, Play.EntityOf<Unit>(peerB, B, Spotter), Play.EntityOf<Unit>(peerB, A, Hoplite));
        var save = LowAgeCore.Save.Of(peerB.Game, LowAgeRunner.SaveReplay.Serializer.Serialize, "test",
            DateTimeOffset.UtcNow);

        var continued = MarkScenario([Hoplite], [Spotter, Archer]).WithMap(MarkField).Continuing(save).Start();
        var hoplite = Play.EntityOf<Unit>(continued.Peer(B), A, Hoplite);
        var archer = Play.EntityOf<Unit>(continued.Peer(B), B, Archer);
        foreach (var peer in continued.Peers)
            IsSpotted(peer, hoplite).Should().BeTrue("in the continued game too");

        var health = hoplite.Stats.Health!.CurrentAmount;
        Play.UntilInAction(continued, archer);
        Attack(continued, archer, hoplite, AttackType.Ranged);
        foreach (var peer in continued.Peers)
        {
            IsSpotted(peer, hoplite).Should().BeFalse("consumed in the continued game");
            Seen(peer, hoplite).Stats.Health!.CurrentAmount.Should().Be(health - 3);
        }
    }

    #endregion

    #region Leadership (I25)

    private static LowAgeRunner.ScenarioBuilder LeadScenario(IList<EntityId> a, IList<EntityId> b, string map)
        => Scenario(a, b).WithOptions(new GameOptions(DeterministicInitiative: true, UseLineOfSight: false,
            ResearchEnabled: true)).WithMap(map);

    /// <summary>
    /// Faction A's two units at (1, 0) and (1, 1), next to each other; faction B's at (6, 1): 5 tiles from either (one
    /// tile beyond a ranged attack of 4).
    /// </summary>
    private const string LeadRow = """
        .0......
        .0....1.
        ........
        """;

    /// <summary>
    /// Faction A's three units at (0, 0), (1, 0) and (0, 1), each next to the others; faction B's at (6, 1).
    /// </summary>
    private const string LeadCorner = """
        00......
        0.....1.
        ........
        """;

    private static Actor SeenActor(LowAgeRunner.Peer peer, LowAgeCore.Entity entity)
        => (Actor)peer.Game.Entities.GetById(entity.InstanceId)!;

    private static bool IsLed(LowAgeRunner.Peer peer, LowAgeCore.Entity unit)
        => SeenActor(peer, unit).Behaviours.Any(behaviour => behaviour.Blueprint.Id.Equals(Inspired));

    /// <summary>On every peer, the unit is led (its ranged attack reaching one tile beyond its own 4) or not.</summary>
    private static void ShouldBeLed(LowAgeRunner.Session session, LowAgeCore.Entity unit, bool led, string because)
    {
        foreach (var peer in session.Peers)
        {
            IsLed(peer, unit).Should().Be(led, because);
            SeenActor(peer, unit).Stats.RangedAttack!.MaximumDistance.Should().Be(led ? 5 : 4, because);
        }
    }

    /// <summary>In its action, the captain leads the unit (accepted), then its action ends.</summary>
    private static void Lead(LowAgeRunner.Session session, Actor captain, Actor led)
    {
        Play.UntilInAction(session, captain);
        var peer = session.Peer(captain.Player);
        peer.LocalPlayer.UseTarget((Target)captain.GetAbility(Inspire)!, null, led).Message.Should().BeNullOrEmpty();
        session.Run();
        Play.EndTurnOf(session, captain);
    }

    private static bool AreNextToEachOther(Vector2Int first, Vector2Int second)
        => Math.Max(Math.Abs(first.X - second.X), Math.Abs(first.Y - second.Y)) <= 1;

    [Fact]
    public void I25_ALedUnit_ShouldReachOneTileFarther_InItsNextAction_ThenNot_OnEveryPeer_AlsoInAContinuedGame()
    {
        var session = LeadScenario([Captain, Archer], [Fighter], LeadRow).Start();
        var peerA = session.Peer(A);
        var captain = Play.Own(peerA, Captain);
        var archer = Play.Own(peerA, Archer);
        ShouldBeLed(session, archer, false, "not led yet");

        Play.UntilInAction(session, captain);
        peerA.LocalPlayer.UseTarget((Target)captain.GetAbility(Inspire)!, null, archer).Message
            .Should().BeNullOrEmpty();
        session.Run();
        captain.ActionEconomy.CanMove.Should().BeFalse("leading is its action");
        captain.ActionEconomy.CanMeleeAttack.Should().BeFalse("leading is its action");
        Play.EndTurnOf(session, captain);
        ShouldBeLed(session, archer, true, "led by the captain next to it");

        var save = LowAgeCore.Save.Of(peerA.Game, LowAgeRunner.SaveReplay.Serializer.Serialize, "test",
            DateTimeOffset.UtcNow);
        var continued = LeadScenario([Captain, Archer], [Fighter], LeadRow).Continuing(save).Start();
        var continuedPeer = continued.Peer(A);
        var continuedArcher = Play.Own(continuedPeer, Archer);
        var fighter = Play.EntityOf<Unit>(continuedPeer, B, Fighter);
        ShouldBeLed(continued, continuedArcher, true, "in the continued game too");

        Play.UntilInAction(continued, continuedArcher);
        continuedPeer.LocalPlayer.LegalAttacks(continuedArcher)
            .Should().Contain((fighter, AttackType.Ranged), "5 tiles away: one tile beyond its own reach");
        var health = fighter.Stats.Health!.CurrentAmount;
        Attack(continued, continuedArcher, fighter, AttackType.Ranged);
        foreach (var peer in continued.Peers)
            SeenActor(peer, fighter).Stats.Health!.CurrentAmount.Should().BeLessThan(health);

        Play.EndTurnOf(continued, continuedArcher);
        ShouldBeLed(continued, continuedArcher, false, "the bonus ends with its next action");
    }

    [Fact]
    public void I25_AUnitLedAfterItsAction_ShouldReachFartherInTheNextActionPhase_ASpotterMarkingFromThere()
    {
        var session = LeadScenario([Captain, Spotter], [Fighter], LeadRow).Start();
        var peerA = session.Peer(A);
        var spotter = Play.Own(peerA, Spotter);
        var fighter = Play.EntityOf<Unit>(peerA, B, Fighter);
        Lead(session, Play.Own(peerA, Captain), spotter); // the spotter acts first: its action is over already

        Play.PlayActionPhase(session);
        ShouldBeLed(session, spotter, true, "until the end of its next action, in the next action phase");

        Play.UntilInAction(session, spotter);
        Attack(session, spotter, fighter, AttackType.Ranged);
        foreach (var peer in session.Peers)
            IsSpotted(peer, fighter).Should().BeTrue("its hit from one tile farther marks as any");

        Play.EndTurnOf(session, spotter);
        ShouldBeLed(session, spotter, false, "its next action ended");
    }

    [Fact]
    public void I25_ALead_ShouldStay_WhileTheLedUnitMovesStayingAdjacent_AndBeLost_WhenItStepsAway()
    {
        var session = LeadScenario([Captain, Archer], [Fighter], LeadRow).Start();
        var peerA = session.Peer(A);
        var captain = Play.Own(peerA, Captain);
        var archer = (Unit)Play.Own(peerA, Archer);
        Lead(session, captain, archer);

        Play.UntilInAction(session, archer);
        var alongside = peerA.Game.Movement.GetMoveTargets(archer).First(point => point.IsLowGround
            && point.Position.Equals(archer.PrimaryPosition) is false
            && AreNextToEachOther(point.Position, captain.PrimaryPosition));
        peerA.LocalPlayer.RequestMove(archer, alongside).Message.Should().BeNullOrEmpty();
        session.Run();
        ShouldBeLed(session, archer, true, "it moved, still next to the captain");

        var away = peerA.Game.Movement.GetMoveTargets(archer).First(point => point.IsLowGround
            && AreNextToEachOther(point.Position, captain.PrimaryPosition) is false);
        peerA.LocalPlayer.RequestMove(archer, away).Message.Should().BeNullOrEmpty();
        session.Run();
        ShouldBeLed(session, archer, false, "it stepped away from the captain");
    }

    [Fact]
    public void I25_ALead_ShouldBeLost_WhenTheLeaderIsDestroyed_BeforeTheLedUnitsAction()
    {
        var session = LeadScenario([Captain, Spotter, Fighter], [Fighter], LeadCorner).Start();
        var peerA = session.Peer(A);
        var captain = Play.Own(peerA, Captain);
        var spotter = Play.Own(peerA, Spotter);
        Lead(session, captain, spotter);
        Play.PlayActionPhase(session);
        ShouldBeLed(session, spotter, true, "led until its next action ends");

        peerA.LocalPlayer.UseTarget((Target)Play.Own(peerA, Fighter).GetAbility(Smite)!, null, captain).Message
            .Should().BeNullOrEmpty();
        Play.EndPlanningPhase(session);
        foreach (var peer in session.Peers)
            peer.Game.Entities.GetById(captain.InstanceId).Should().BeNull("smitten");
        ShouldBeLed(session, spotter, false, "its leader is no longer on the map");
    }

    [Fact]
    public void I25_ASilencedLeader_ShouldNotLead_ButItsLeadStays()
    {
        var session = LeadScenario([Captain, Spotter], [Leader], LeadRow).Start();
        var peerA = session.Peer(A);
        var peerB = session.Peer(B);
        var captain = Play.Own(peerA, Captain);
        var spotter = Play.Own(peerA, Spotter);
        Lead(session, captain, spotter);
        Play.PlayActionPhase(session);

        peerB.LocalPlayer.UseTarget((Target)Play.Own(peerB, Leader).GetAbility(Hex)!, null,
            peerB.Game.Entities.GetById(captain.InstanceId)).Message.Should().BeNullOrEmpty();
        Play.EndPlanningPhase(session);
        foreach (var peer in session.Peers)
            SeenActor(peer, captain).Behaviours.Should().Contain(behaviour => behaviour.Blueprint.Id.Equals(Hexed));
        ShouldBeLed(session, spotter, true, "silencing stops abilities, not what they started");

        Play.UntilInAction(session, captain);
        peerA.LocalPlayer.UseTarget((Target)captain.GetAbility(Inspire)!, null, spotter).IsValid
            .Should().BeFalse("a silenced captain can't lead");
    }

    [Fact]
    public void I25_ASecondLead_ShouldChangeNothing()
    {
        var session = LeadScenario([Captain, Captain, Spotter], [Fighter], LeadCorner).Start();
        var peerA = session.Peer(A);
        var captains = peerA.Game.Entities.All.OfType<Actor>()
            .Where(actor => actor.Player.Equals(A) && actor.Blueprint.Id.Equals(Captain)).ToList();
        var spotter = Play.Own(peerA, Spotter);
        Play.UntilInAction(session, captains[0]);
        var first = peerA.Game.Turns.ActorInAction!;
        Lead(session, first, spotter);
        Lead(session, captains.Single(captain => captain.Equals(first) is false), spotter);

        ShouldBeLed(session, spotter, true, "led once: 5, not 6");
        foreach (var peer in session.Peers)
            SeenActor(peer, spotter).Behaviours.Single(behaviour => behaviour.Blueprint.Id.Equals(Inspired))
                .Applied!.SourceEntityOrNull!.InstanceId.Should().Be(first.InstanceId, "the first lead stays");
    }

    [Fact]
    public void I25_ALeadAimedAtATile_ShouldBeRefused_ThenTheAdjacentUnitLed()
    {
        var session = LeadScenario([Captain, Archer], [Fighter], LeadRow).Start();
        var peerA = session.Peer(A);
        var captain = Play.Own(peerA, Captain);
        var archer = Play.Own(peerA, Archer);
        var inspire = (Target)captain.GetAbility(Inspire)!;
        Play.UntilInAction(session, captain);

        peerA.LocalPlayer.UseTarget(inspire, peerA.Game.Map!.Grid.GetTile(new Vector2Int(2, 0), false), null)
            .Should().Be(AbilityValidator.EffectsFindTargets.NothingToActOn, "an empty tile is no unit to lead");
        peerA.LocalPlayer.UseTarget(inspire, peerA.Game.Map!.Grid.GetTileOf(archer), null).IsValid
            .Should().BeFalse("the tile alone, not the unit on it, is aimed at");
        captain.ActionEconomy.CanUseAbilityAction.Should().BeTrue("a refused lead takes nothing");

        peerA.LocalPlayer.UseTarget(inspire, null, archer).Message.Should().BeNullOrEmpty();
        session.Run();
        Play.EndTurnOf(session, captain);
        ShouldBeLed(session, archer, true, "led by the captain next to it");
    }

    /// <summary>
    /// A lead whose source is the hauler stays while only the hauler's cart is next to the led unit: the cart counts as
    /// the hauler, for the source search's filter and for "no actor found" alike. Applied and looked at on one peer's
    /// game (no test unit both leads and has something standing for it).
    /// </summary>
    [Fact]
    public void I25_ALead_ShouldStay_WhileWhatStandsForItsSourceIsAdjacent()
    {
        var session = LeadScenario([Hauler, Archer], [Fighter], """
            ........
            .0......
            .0....1.
            ........
            """).Start();
        var peerA = session.Peer(A);
        var game = peerA.Game;
        var hauler = (Unit)Play.Own(peerA, Hauler);
        var archer = Play.Own(peerA, Archer);
        var cart = game.Entities.All.OfType<Doodad>().Single(doodad => doodad.Blueprint.Id.Equals(Cart));
        cart.PrimaryPosition.Should().Be(hauler.PrimaryPosition, "the cart starts on its hauler's tile");
        AreNextToEachOther(hauler.PrimaryPosition, archer.PrimaryPosition).Should().BeTrue();

        Play.UntilInAction(session, hauler);
        var cartTile = cart.PrimaryPosition;
        var away = game.Movement.GetMoveTargets(hauler).First(point => point.IsLowGround
            && AreNextToEachOther(point.Position, cartTile) && point.Position.Equals(cartTile) is false
            && AreNextToEachOther(point.Position, archer.PrimaryPosition) is false);
        peerA.LocalPlayer.RequestMove(hauler, away).Message.Should().BeNullOrEmpty();
        session.Run();
        cart.PrimaryPosition.Should().Be(cartTile, "the cart stays next to the archer");

        var lead = new LowAgeCore.EffectChain(game.Effects, new EffectId("test-inspired-apply"), [archer], A, hauler);
        lead.ValidateLast().IsValid.Should().BeTrue();
        lead.ExecuteLast();
        game.GameEventTriggers.Update();
        IsLed(peerA, archer).Should().BeTrue("its source's cart is next to it");
    }

    [Fact]
    public void I25_ALedGrenadiersShell_ShouldReachOneTileFarther_SplashingAroundIt()
    {
        var session = LeadScenario([Captain, Grenadier], [Fighter, Fighter], """
            .0....1.
            .0....1.
            ........
            """).Start();
        var peerA = session.Peer(A);
        var grenadier = Play.Own(peerA, Grenadier);
        var fighters = peerA.Game.Entities.All.OfType<Unit>().Where(unit => unit.Player.Equals(B)).ToList();
        Lead(session, Play.Own(peerA, Captain), grenadier); // the grenadier acts first: its action is over already
        Play.PlayActionPhase(session);

        Play.UntilInAction(session, grenadier);
        var health = fighters.ToDictionary(fighter => fighter.InstanceId,
            fighter => fighter.Stats.Health!.CurrentAmount);
        Attack(session, grenadier, fighters.MinBy(fighter => fighter.PrimaryPosition.Y)!, AttackType.Ranged);
        foreach (var peer in session.Peers)
        foreach (var fighter in fighters)
            SeenActor(peer, fighter).Stats.Health!.CurrentAmount
                .Should().BeLessThan(health[fighter.InstanceId], "the shell's target and the unit next to it");
    }

    #endregion

    #region Health Kit (I26)

    /// <summary>
    /// Faction B's core, captain and fighter at the top left; faction A's fighter, grenadier and bomber below.
    /// </summary>
    private const string AidField = """
        11........
        11........
        11........
        ..........
        ..........
        000.......
        ..........
        """;

    internal static LowAgeRunner.ScenarioBuilder AidScenario() => Scenario([Fighter, Grenadier, Bomber],
            [GameplayTestBlueprint.Core, Captain, Fighter])
        .WithOptions(new GameOptions(DeterministicInitiative: true, UseLineOfSight: false, ResearchEnabled: true))
        .WithMap(AidField);

    /// <summary>
    /// The captain, the fighter of its player and the enemy fighter, as faction B's peer sees them, once both fighters
    /// walked next to the captain (each in its action), in the planning phase after.
    /// </summary>
    internal static (Actor Captain, Actor Own, Actor Enemy) GatherAroundTheCaptain(LowAgeRunner.Session session)
    {
        var peerB = session.Peer(B);
        var captain = Play.EntityOf<Actor>(peerB, B, Captain);
        foreach (var player in new[] { B, A })
        {
            var peer = session.Peer(player);
            var fighter = Play.EntityOf<Unit>(peer, player, Fighter);
            for (var turn = 0;
                 turn < 4 && AreNextToEachOther(fighter.PrimaryPosition, captain.PrimaryPosition) is false; turn++)
            {
                Play.UntilInAction(session, fighter);
                var toward = peer.Game.Movement.GetMoveTargets(fighter).Where(point => point.IsLowGround)
                    .MinBy(point => Math.Max(Math.Abs(point.Position.X - captain.PrimaryPosition.X),
                        Math.Abs(point.Position.Y - captain.PrimaryPosition.Y)))!;
                peer.LocalPlayer.RequestMove(fighter, toward).Message.Should().BeNullOrEmpty();
                session.Run();
                Play.EndTurnOf(session, fighter);
            }
        }

        if (peerB.Game.Turns.CurrentPhase.Equals(TurnPhase.Action))
            Play.PlayActionPhase(session);
        var own = Play.EntityOf<Actor>(peerB, B, Fighter);
        var enemy = Play.EntityOf<Actor>(peerB, A, Fighter);
        AreNextToEachOther(captain.PrimaryPosition, own.PrimaryPosition).Should().BeTrue();
        AreNextToEachOther(captain.PrimaryPosition, enemy.PrimaryPosition).Should().BeTrue();
        return (captain, own, enemy);
    }

    /// <summary>
    /// In its action, faction A's grenadier shells the captain, hurting it and every unit next to it, then the action
    /// phase is played out up to the next planning phase's start.
    /// </summary>
    internal static void ShellTheCaptain(LowAgeRunner.Session session)
    {
        var peerA = session.Peer(A);
        var grenadier = Play.EntityOf<Unit>(peerA, A, Grenadier);
        Play.UntilInAction(session, grenadier);
        Attack(session, grenadier, Play.EntityOf<Actor>(peerA, B, Captain), AttackType.Ranged);
        Play.EndTurnOf(session, grenadier);
    }

    internal static Dictionary<Guid, float> HealthOf(LowAgeRunner.Peer peer, params Actor[] actors)
        => actors.ToDictionary(actor => actor.InstanceId, actor => SeenActor(peer, actor).Stats.Health!.CurrentAmount);

    /// <summary>On every peer, each actor's health changed by the amount given since it was recorded.</summary>
    internal static void HealthShouldBe(LowAgeRunner.Session session, Dictionary<Guid, float> before,
        params (Actor Actor, int Change, string Because)[] expected)
    {
        foreach (var peer in session.Peers)
        foreach (var (actor, change, because) in expected)
            SeenActor(peer, actor).Stats.Health!.CurrentAmount.Should().Be(before[actor.InstanceId] + change, because);
    }

    [Fact]
    public void I26_AtEachPlanningPhasesStart_ShouldHealTheOwnUnitsNextToIt_UpToTheirMaximum_NotEnemiesNorItself()
    {
        var session = AidScenario().Start();
        var peerB = session.Peer(B);
        var (captain, own, enemy) = GatherAroundTheCaptain(session);
        MovementAndVisionScenarios.GainResearch(session, B, Medicine);
        ShellTheCaptain(session);
        var hurt = HealthOf(peerB, captain, own, enemy);
        hurt[own.InstanceId].Should().BeLessThan(own.Stats.Health!.MaxAmount - 1, "the shell hurt it by more than 1");

        Play.PlayActionPhase(session);
        HealthShouldBe(session, hurt, (own, 1, "the fighter next to it heals 1"),
            (captain, 0, "not itself"), (enemy, 0, "not an enemy"));

        var save = LowAgeCore.Save.Of(peerB.Game, LowAgeRunner.SaveReplay.Serializer.Serialize, "test",
            DateTimeOffset.UtcNow);
        var continued = AidScenario().Continuing(save).Start();
        Play.Turn(continued);
        HealthShouldBe(continued, hurt, (own, 2, "again at the next planning phase's start, in a continued game"),
            (captain, 0, "not itself"), (enemy, 0, "not an enemy"));

        for (var turn = 0; turn < 5; turn++)
            Play.Turn(continued);
        foreach (var peer in continued.Peers)
            SeenActor(peer, own).Stats.Health!.CurrentAmount
                .Should().Be(own.Stats.Health!.MaxAmount, "up to its maximum");
    }

    [Fact]
    public void I26_WhenTheCaptainDies_ShouldHealNobody_NeitherThenNorAfter()
    {
        var session = AidScenario().Start();
        var peerB = session.Peer(B);
        var (captain, own, _) = GatherAroundTheCaptain(session);
        MovementAndVisionScenarios.GainResearch(session, B, Medicine);
        ShellTheCaptain(session);
        Play.PlayActionPhase(session);
        var healed = HealthOf(peerB, own);

        peerB.LocalPlayer.UseTarget((Target)own.GetAbility(Smite)!, null, captain).Message.Should().BeNullOrEmpty();
        Play.EndPlanningPhase(session);
        foreach (var peer in session.Peers)
            peer.Game.Entities.GetById(captain.InstanceId).Should().BeNull("smitten");
        HealthShouldBe(session, healed, (own, 0, "its death heals nobody"));

        Play.PlayActionPhase(session);
        HealthShouldBe(session, healed, (own, 0, "nor does anything after it"));
    }

    [Fact]
    public void I26_AUnitNextToTheCaptainByWhatStandsForIt_ShouldBeHealedThroughIt_OnceWhenBothAre()
    {
        var session = Scenario([Fighter], [GameplayTestBlueprint.Core, Captain, Hauler])
            .WithOptions(new GameOptions(AllowSameTeamCombat: true, DeterministicInitiative: true,
                UseLineOfSight: false, ResearchEnabled: true))
            .WithMap(AidField).Start();
        var peerB = session.Peer(B);
        var captain = (Unit)Play.EntityOf<Actor>(peerB, B, Captain);
        var hauler = (Unit)Play.EntityOf<Actor>(peerB, B, Hauler);
        LowAgeCore.Doodad Cart() => peerB.Game.Entities.All.OfType<LowAgeCore.Doodad>()
            .Single(doodad => doodad.Blueprint.Id.Equals(GameplayTestBlueprint.Cart));
        Cart().PrimaryPosition.Should().Be(hauler.PrimaryPosition, "the cart starts on its hauler's tile");

        for (var turn = 0;
             turn < 4 && AreNextToEachOther(captain.PrimaryPosition, hauler.PrimaryPosition) is false; turn++)
        {
            Play.UntilInAction(session, captain);
            var toward = peerB.Game.Movement.GetMoveTargets(captain).Where(point => point.IsLowGround)
                .MinBy(point => Math.Max(Math.Abs(point.Position.X - hauler.PrimaryPosition.X),
                    Math.Abs(point.Position.Y - hauler.PrimaryPosition.Y)))!;
            peerB.LocalPlayer.RequestMove(captain, toward).Message.Should().BeNullOrEmpty();
            session.Run();
            Play.EndTurnOf(session, captain);
        }

        for (var hits = 0; hits < 2; hits++)
        {
            Play.UntilInAction(session, captain);
            Attack(session, captain, hauler, AttackType.Melee);
            Play.EndTurnOf(session, captain);
        }

        if (peerB.Game.Turns.CurrentPhase.Equals(TurnPhase.Action))
            Play.PlayActionPhase(session);
        var hurt = HealthOf(peerB, hauler);
        hurt[hauler.InstanceId].Should().Be(hauler.Stats.Health!.MaxAmount - 2, "hit twice");
        MovementAndVisionScenarios.GainResearch(session, B, Medicine);
        HealthShouldBe(session, hurt, (hauler, 1, "found with its cart, healed once"));

        Play.UntilInAction(session, hauler);
        var cartTile = Cart().PrimaryPosition;
        var besideTheCart = peerB.Game.Movement.GetMoveTargets(hauler).First(point => point.IsLowGround
            && AreNextToEachOther(point.Position, cartTile) && point.Position.Equals(cartTile) is false
            && AreNextToEachOther(point.Position, captain.PrimaryPosition) is false);
        peerB.LocalPlayer.RequestMove(hauler, besideTheCart).Message.Should().BeNullOrEmpty();
        session.Run();
        Play.EndTurnOf(session, hauler);
        Cart().PrimaryPosition.Should().Be(cartTile, "the cart stays next to the captain");
        AreNextToEachOther(hauler.PrimaryPosition, captain.PrimaryPosition).Should().BeFalse();

        Play.PlayActionPhase(session);
        HealthShouldBe(session, hurt, (hauler, 2, "next to the captain only by its cart, healed through it"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void I26_ASilencedCaptain_OrAUnitThatCantBeHealed_ShouldHealNobody(bool silenceTheCaptain)
    {
        var session = AidScenario().Start();
        var peerA = session.Peer(A);
        var peerB = session.Peer(B);
        var (captain, own, _) = GatherAroundTheCaptain(session);
        MovementAndVisionScenarios.GainResearch(session, B, Medicine);
        ShellTheCaptain(session);

        var bomber = Play.EntityOf<Unit>(peerA, A, Bomber);
        Play.UntilInAction(session, bomber);
        peerA.LocalPlayer.UseTarget((Target)bomber.GetAbility(Hush)!, null,
                peerA.Game.Entities.GetById((silenceTheCaptain ? captain : own).InstanceId)).Message
            .Should().BeNullOrEmpty();
        session.Run();
        Play.EndTurnOf(session, bomber);
        var hurt = HealthOf(peerB, own);

        Play.PlayActionPhase(session);
        HealthShouldBe(session, hurt, (own, 0, silenceTheCaptain
            ? "a silenced captain heals nobody"
            : "a unit that can't be healed isn't"));
    }

    #endregion

    #region I27 A machine manned by its crew

    private static ValidationResult ManIt(LowAgeRunner.Peer peer, Unit mechanic, Unit machine)
        => peer.LocalPlayer.UseTarget((Target)mechanic.GetAbility(Man)!, null, machine);

    /// <summary>On every peer: how many man the machine, and whether it is still disabled for want of its crew.</summary>
    private static void CrewShouldBe(LowAgeRunner.Session session, Unit machine, BehaviourId crew, int count,
        bool disabled)
    {
        foreach (var peer in session.Peers)
        {
            var seen = Seen(peer, machine);
            seen.Behaviours.Single(behaviour => behaviour.Blueprint.Id.Equals(crew)).Count.Should().Be(count);
            seen.FullyDisabled.Should().Be(disabled);
        }
    }

    //   0123456789
    // 4 ....MRRM..    three mechanics M assemble a rig R that 2 man, a fourth beside it: refused while it is assembled,
    // 5 ....MRRM..    then two man it and leave; a third is refused, keeping its action; the rig acts from the next
    //                 action phase on
    [Fact]
    public void I27_AMachine_ShouldSitOutTheActionPhases_UntilItsCrewManIt_EachOneLeavingTheGame()
    {
        EntityId[] units = [Mechanic, Mechanic, Mechanic, Mechanic];
        var session = PlacementAndBuildingScenarios.MechanicScenario(units).Start();
        var peerA = session.Peer(A);
        var mechanics = PlacementAndBuildingScenarios.Mechanics(peerA);
        Vector2Int[] spots = [new(4, 4), new(4, 5), new(7, 4), new(7, 5)];
        foreach (var (mechanic, spot) in mechanics.Zip(spots))
            Fortifications.WalkTo(session, mechanic, spot, highGround: false);
        Play.PlayActionPhase(session);
        var preview = peerA.LocalPlayer.BeginPlacement(PlacementAndBuildingScenarios.AssembleOf(mechanics[0]), Rig);
        preview.MoveTo(new Vector2Int(5, 4)).Should().BeTrue();
        peerA.LocalPlayer.ConfirmPlacement(preview).Message.Should().BeNullOrEmpty();
        var rig = (Unit)preview.Entity;
        foreach (var helper in mechanics.Skip(1).Take(2))
            peerA.LocalPlayer.HelpBuild(PlacementAndBuildingScenarios.AssembleOf(helper), rig).Message.Should()
                .BeNullOrEmpty();

        Play.UntilInAction(session, mechanics[3]);
        ManIt(peerA, mechanics[3], rig).Message.Should().Be("Target is not yet completed.");
        Play.PlayActionPhase(session);
        Play.EndPlanningPhase(session);
        CrewShouldBe(session, rig, RigCrew, 0, disabled: true);

        var started = new List<Guid>();
        session.Peers[0].Game.Turns.AfterInitiativeActionStarted += actor => started.Add(actor.InstanceId);
        Play.PlayActionPhase(session);
        started.Should().NotContain(rig.InstanceId, "nobody mans it");
        ManIt(peerA, mechanics[0], rig).IsValid.Should().BeFalse("only in its action");

        Play.UntilInAction(session, mechanics[0]);
        ManIt(peerA, mechanics[0], rig).Message.Should().BeNullOrEmpty();
        session.Run();
        Play.EndTurnOf(session, mechanics[0]);
        CrewShouldBe(session, rig, RigCrew, 1, disabled: true);
        ShouldHaveLeft(session, mechanics[0]);

        var save = LowAgeCore.Save.Of(peerA.Game, LowAgeRunner.SaveReplay.Serializer.Serialize, "test",
            DateTimeOffset.UtcNow);
        var continued = PlacementAndBuildingScenarios.MechanicScenario(units).Continuing(save).Start();
        CrewShouldBe(continued, rig, RigCrew, 1, disabled: true);
        peerA = continued.Peer(A);
        var (second, third) = (Seen(peerA, mechanics[1]), Seen(peerA, mechanics[2]));

        started.Clear();
        continued.Peers[0].Game.Turns.AfterInitiativeActionStarted += actor => started.Add(actor.InstanceId);
        Play.UntilInAction(continued, second);
        ManIt(peerA, second, Seen(peerA, rig)).Message.Should().BeNullOrEmpty();
        continued.Run();
        Play.EndTurnOf(continued, second);
        CrewShouldBe(continued, rig, RigCrew, 2, disabled: false);
        ShouldHaveLeft(continued, second);
        started.Clear();
        Play.PlayActionPhase(continued);
        started.Should().NotContain(rig.InstanceId, "the order of this action phase was rolled without it");

        Play.UntilInAction(continued, third);
        ManIt(peerA, third, Seen(peerA, rig)).Message.Should().Be("Could not find Unmanned which must exist.");
        third.ActionEconomy.AbilityActions.Should().BeGreaterThan(0, "refused, it keeps its action");
        Play.PlayActionPhase(continued);
        started.Should().Contain(rig.InstanceId, "manned, it acts from the next action phase on");
        CrewShouldBe(continued, rig, RigCrew, 2, disabled: false);
    }

    //   0123456789
    // 4 ...ssRB...    steps s up to a rampart R next to a belfry B with a turret: one mechanic on the rampart, one below
    // 5 ......m...    the belfry (m): only the one up next to the turret mans it
    [Fact]
    public void I27_AMachineOnATower_ShouldBeManned_OnlyFromUpNextToIt()
    {
        var session = PlacementAndBuildingScenarios.MechanicScenario(Mechanic, Mechanic, Mechanic).Start();
        var peerA = session.Peer(A);
        Fortifications.RaiseSteps(peerA, new Vector2Int(3, 4), new Vector2Int(4, 4));
        Fortifications.RaiseOn(peerA, Rampart, new Vector2Int(5, 4));
        Fortifications.RaiseOn(peerA, Belfry, new Vector2Int(6, 4));
        Play.EndPlanningPhase(session);
        var mechanics = PlacementAndBuildingScenarios.Mechanics(peerA);
        var (up, below) = (mechanics[0], mechanics[1]);
        Fortifications.WalkTo(session, up, new Vector2Int(5, 4), highGround: true);
        Fortifications.WalkTo(session, below, new Vector2Int(6, 5), highGround: false);
        Play.PlayActionPhase(session);
        var preview = peerA.LocalPlayer.BeginPlacement(PlacementAndBuildingScenarios.AssembleOf(up), Turret);
        preview.MoveTo(new Vector2Int(6, 4)).Should().BeTrue();
        peerA.LocalPlayer.ConfirmPlacement(preview).Message.Should().BeNullOrEmpty();
        var turret = (Unit)preview.Entity;
        Play.Turn(session);
        CrewShouldBe(session, turret, TurretCrew, 0, disabled: true);

        Play.UntilInAction(session, below);
        ManIt(peerA, below, turret).IsValid.Should().BeFalse("its crowbar doesn't reach up there");
        Play.UntilInAction(session, up);
        ManIt(peerA, up, turret).Message.Should().BeNullOrEmpty();
        session.Run();
        Play.EndTurnOf(session, up);

        CrewShouldBe(session, turret, TurretCrew, 1, disabled: false);
        ShouldHaveLeft(session, up);
        Play.UntilInAction(session, turret);
    }

    //   01234567
    // 0 0...11.1    A's mechanic walks up to the other player's rig: an ally's is manned, an enemy's isn't
    // 1 ....11.1
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void I27_AnotherPlayersMachine_ShouldBeManned_OnlyWhenTheyAreAnAlly(bool allied)
    {
        var other = new Player
        {
            Id = B.Id, StableId = B.StableId, Name = B.Name, Faction = B.Faction, Ready = true,
            Team = allied ? A.Team : B.Team
        };
        var session = new LowAgeRunner.ScenarioBuilder(Content([Mechanic], [Rig, Fighter])).WithPlayers(A, other)
            .WithOptions(new GameOptions(UseLineOfSight: false, ResearchEnabled: true)).WithMap("""
            0...11.1
            ....11.1
            ........
            """).Start();
        var peerA = session.Peer(A);
        var mechanic = Play.EntityOf<Unit>(peerA, A, Mechanic);
        var rig = Play.EntityOf<Unit>(peerA, other, Rig);
        Play.EndPlanningPhase(session);
        Fortifications.WalkTo(session, mechanic, rig.PrimaryPosition + new Vector2Int(-1, 0), highGround: false);
        Play.UntilInAction(session, mechanic);

        var result = ManIt(peerA, mechanic, rig);
        session.Run();

        if (allied)
        {
            result.Message.Should().BeNullOrEmpty();
            Play.EndTurnOf(session, mechanic);
            CrewShouldBe(session, rig, RigCrew, 1, disabled: true);
            ShouldHaveLeft(session, mechanic);
            return;
        }

        result.Message.Should().Be("Not a valid target for this ability.");
        mechanic.ActionEconomy.AbilityActions.Should().BeGreaterThan(0, "refused, it keeps its action");
        CrewShouldBe(session, rig, RigCrew, 0, disabled: true);
    }

    private static void ShouldHaveLeft(LowAgeRunner.Session session, Unit mechanic)
    {
        foreach (var peer in session.Peers)
            peer.Game.Entities.GetById(mechanic.InstanceId).Should().BeNull("it mans the machine");
    }

    #endregion

    private static Unit Seen(LowAgeRunner.Peer peer, Unit unit) => (Unit)peer.Game.Entities.GetById(unit.InstanceId)!;

    /// <summary>A's dynamo and yard at the left, B's fighter (acting before A's units) in reach of what is raised.</summary>
    internal const string CurrentField = """
        ............
        .00......1..
        .00......1..
        ............
        ............
        """;

    /// <summary>
    /// A raises a mast as far right as the current reaches, then a structure only the mast reaches; both are complete
    /// when the action phase starts.
    /// </summary>
    /// <param name="size">The structure's size (1×1 unless given), none of it on the dynamo's current.</param>
    internal static (Vector2Int Mast, Vector2Int Beyond) RaiseALine(Session session, EntityId beyond,
        Vector2Int? size = null)
    {
        var peerA = session.Peer(A);
        var ofTheDynamo = CurrentOf(peerA).ToHashSet();
        var mastAt = Free(peerA, ofTheDynamo).MaxBy(at => at.X * 100 - at.Y);
        Fortifications.RaiseOn(peerA, Mast, mastAt);
        Play.Turn(session);
        var tiles = IterateVector2Int.Positions(size?.X ?? 1, size?.Y ?? 1).ToList();
        var beyondAt = Free(peerA, CurrentOf(peerA).Except(ofTheDynamo))
            .Where(at => tiles.All(offset => Free(peerA, [at + offset]).Any() && ofTheDynamo.Contains(at + offset) is false))
            .MinBy(at => at.X * 100 - at.Y);
        Fortifications.RaiseOn(peerA, beyond, tiles.Select(offset => beyondAt + offset).ToArray());
        Play.EndPlanningPhase(session);
        return (mastAt, beyondAt);
    }

    private static IReadOnlySet<Vector2Int> CurrentOf(Peer peer) => peer.Game.Map!.Grid.MaskedPositions(Current, A.Team);

    private static IEnumerable<Vector2Int> Free(Peer peer, IEnumerable<Vector2Int> positions) => positions
        .Where(at => peer.Game.Map!.Grid.GetHighestTile(at) is { } tile && tile.IsOccupied() is false
                                                                        && tile.IsVisibleTo(A));

    /// <summary>B's fighter goes up to A's mast, which is about to fall, and fells it in its action.</summary>
    internal static void FellTheMastInAnActionPhase(Session session) => FellInAnActionPhase(session, Mast);

    /// <summary>B's fighter goes up to A's structure, which is about to fall, and fells it in its action.</summary>
    internal static void FellInAnActionPhase(Session session, EntityId structure)
    {
        var peerB = session.Peer(B);
        var fighter = (Unit)Play.Own(peerB, Fighter);
        for (var turn = 0; turn < 8; turn++)
        {
            Play.UntilInAction(session, fighter);
            foreach (var peer in session.Peers)
                Play.EntityOf<Actor>(peer, A, structure).Stats.Health!.Apply(Change.SetCurrent, 1);
            var target = Play.EntityOf<Actor>(peerB, A, structure);
            if (peerB.LocalPlayer.RequestAttack(fighter, target, AttackType.Melee).IsValid is false)
                peerB.LocalPlayer.RequestMove(fighter, peerB.Game.Movement.GetMoveTargets(fighter)
                    .MinBy(point => Math.Abs(point.Position.X - target.PrimaryPosition.X) * 10
                                    + Math.Abs(point.Position.Y - target.PrimaryPosition.Y))!).IsValid.Should().BeTrue();
            session.Run();
            if (peerB.Game.Entities.All.Any(entity => entity.Blueprint.Id.Equals(structure)) is false)
                return;

            Play.EndTurnOf(session, fighter);
        }

        throw new InvalidOperationException($"{structure} never fell.");
    }

    /// <summary>The same on every peer: A's entity's health and whether its abilities are disabled.</summary>
    private static void ShouldBe(Session session, EntityId blueprint, int health, bool starved, string because)
    {
        foreach (var peer in session.Peers)
        {
            var actor = Play.EntityOf<Actor>(peer, A, blueprint);
            actor.Stats.Health!.CurrentAmount.Should().Be(health, because);
            actor.Abilities.Select(ability => (ability.Blueprint.Id, ability.Disabled)).Should()
                .Equal(actor.Abilities.Select(ability => (ability.Blueprint.Id, starved)), because);
        }
    }

    [Fact]
    public void I29_AStructureLosingItsCurrentInAnActionPhase_ShouldPlanOnceMore_ThenBeHurtAndStarvedEachTurn_UntilItIsBack()
    {
        var session = Scenario([Yard, Dynamo], [Fighter]).WithMap(CurrentField).Start();
        var (mast, _) = RaiseALine(session, Kiln);
        ShouldBe(session, Kiln, 10, false, "the mast reaches it");
        FellTheMastInAnActionPhase(session);
        ShouldBe(session, Kiln, 10, false, "nothing happens before an action phase starts");
        Play.PlayActionPhase(session);
        var pulse = (Instant)Play.Own(session.Peer(A), Kiln).GetAbility(Pulse)!;
        session.Peer(A).LocalPlayer.UseInstant(pulse).Message.Should().BeNullOrEmpty("it plans once more");

        Play.EndPlanningPhase(session);
        ShouldBe(session, Kiln, 7, true, "the action phase started without current");
        Play.EntityOf<Actor>(session.Peer(B), A, Kiln).Stats.Shields!.CurrentAmount.Should().Be(6, "past its shields");
        Play.PlayActionPhase(session);
        ShouldBe(session, Kiln, 7, true, "through the planning phase too");

        session.Peer(A).LocalPlayer.UseInstant(pulse).Message.Should().Be("Ability is disabled.");
        Play.EndPlanningPhase(session);
        ShouldBe(session, Kiln, 4, true, "again each turn");
        Play.PlayActionPhase(session);
        Fortifications.RaiseOn(session.Peer(A), Mast, mast);
        Play.EndPlanningPhase(session);
        ShouldBe(session, Kiln, 4, false, "the current is back before the action phase starts");
        Play.Turn(session);
        Play.EndPlanningPhase(session);
        ShouldBe(session, Kiln, 4, false, "and stays");

        FellTheMastInAnActionPhase(session);
        Play.PlayActionPhase(session);
        Play.EndPlanningPhase(session);
        ShouldBe(session, Kiln, 1, true, "it depends on it as before");
    }

    [Fact]
    public void I29_AMastCutOff_ShouldFallInTheSecondActionPhase_InAContinuedGameToo()
    {
        ScenarioBuilder Field() => Scenario([Yard, Dynamo, Fighter], [Fighter]).WithMap(CurrentField);
        var session = Field().Start();
        var peerA = session.Peer(A);
        var (first, second) = RaiseALine(session, Mast);
        Play.PlayActionPhase(session);
        peerA.LocalPlayer.UseTarget((Target)Play.Own(peerA, Fighter).GetAbility(Smite)!, null,
            Play.EntityOf<Actor>(peerA, A, Mast, first)).Message.Should().BeNullOrEmpty();

        Play.EndPlanningPhase(session);
        ShouldBe(session, Mast, 2, true, "cut off as the planned actions ran, it is hurt as the action phase starts");
        Play.PlayActionPhase(session);

        var save = LowAgeCore.Save.Of(peerA.Game, LowAgeRunner.SaveReplay.Serializer.Serialize, "test",
            DateTimeOffset.UtcNow);
        foreach (var going in new[] { session, Field().Continuing(save).Start() })
        {
            Play.EntityOf<Actor>(going.Peer(A), A, Mast).PrimaryPosition.Should().Be(second);
            ShouldBe(going, Mast, 2, true, "until the next action phase");
            Play.EndPlanningPhase(going);
            foreach (var peer in going.Peers)
                peer.Game.Entities.All.Should().NotContain(entity => entity.Blueprint.Id.Equals(Mast));
        }
    }

    [Fact]
    public void I29_AUnitDependingOnAMask_ShouldBeHurtOnceATurn_AndHaveItsAbilitiesBackAsItComesOntoIt()
    {
        var session = Scenario([Yard, Dynamo, Tram], [Fighter]).WithMap(CurrentField).Start();
        var peerA = session.Peer(A);
        var tram = (Unit)Play.Own(peerA, Tram);
        var (_, beyond) = RaiseALine(session, Rampart);
        while (tram.PrimaryPosition.X < beyond.X || CurrentOf(peerA).Contains(tram.PrimaryPosition) is false)
        {
            Play.UntilInAction(session, tram);
            var target = peerA.Game.Movement.GetMoveTargets(tram)
                .Where(point => CurrentOf(peerA).Contains(point.Position)).MaxBy(point => point.Position.X)!;
            peerA.LocalPlayer.RequestMove(tram, target).Message.Should().BeNullOrEmpty();
            session.Run();
            Play.EndTurnOf(session, tram);
        }

        ShouldBe(session, Tram, 10, false, "on the mast's current");
        FellTheMastInAnActionPhase(session);
        Play.UntilInAction(session, tram);
        ShouldBe(session, Tram, 10, false, "it still acts this turn");
        Play.PlayActionPhase(session);

        Play.EndPlanningPhase(session);
        ShouldBe(session, Tram, 7, true, "the next action phase started");
        Play.UntilInAction(session, tram);
        ShouldBe(session, Tram, 7, true, "once a turn");

        for (var turn = 0; turn < 4 && CurrentOf(peerA).Contains(tram.PrimaryPosition) is false; turn++)
        {
            tram.Stats.Health!.CurrentAmount.Should().BeGreaterThan(0);
            peerA.LocalPlayer.RequestMove(tram, peerA.Game.Movement.GetMoveTargets(tram)
                .MinBy(point => CurrentOf(peerA).Contains(point.Position) ? point.Position.X : 100 + point.Position.X)!);
            session.Run();
            if (CurrentOf(peerA).Contains(tram.PrimaryPosition) is false)
                Play.EndTurnOf(session, tram);
        }

        ShouldBe(session, Tram, 7, false, "back on the dynamo's current, at once");
    }

    [Fact]
    public void I30_WhatSwitchesWithAMask_ShouldSwitchAtOnce()
    {
        var session = Scenario([Yard, Dynamo, Fighter], [Fighter]).WithMap(CurrentField).Start();
        var peerA = session.Peer(A);
        var (mast, _) = RaiseALine(session, Kiln);
        void ShouldBeHot(bool hot, string because)
        {
            foreach (var peer in session.Peers)
            {
                var kiln = Play.EntityOf<Actor>(peer, A, Kiln);
                kiln.Stats.MeleeArmour!.MaxAmount.Should().Be(hot ? 3 : 1, because);
                kiln.Behaviours.Where(each => new[] { StokeCold, StokeIncome, StokeArmour }.Contains(each.Blueprint.Id))
                    .Select(each => each.Blueprint.Id).Should()
                    .BeEquivalentTo(hot ? new[] { StokeIncome, StokeArmour } : [StokeCold], because);
            }
        }

        ShouldBeHot(true, "complete on current");
        var material = Play.Stockpile(peerA, A, Material);
        Play.PlayActionPhase(session);
        Play.Stockpile(peerA, A, Material).Should().Be(material + 2);

        peerA.LocalPlayer.UseTarget((Target)Play.Own(peerA, Fighter).GetAbility(Smite)!, null,
            Play.EntityOf<Actor>(peerA, A, Mast)).Message.Should().BeNullOrEmpty();
        Play.EndPlanningPhase(session);
        ShouldBeHot(false, "the mast is gone");
        Play.PlayActionPhase(session);
        Play.Stockpile(peerA, A, Material).Should().Be(material + 2, "no income without current");

        Fortifications.RaiseOn(peerA, Mast, mast);
        Play.EndPlanningPhase(session);
        ShouldBeHot(true, "the current is back");
    }

    [Fact]
    public void I31_MastsInReach_ShouldEachGiveBackAShield_AsAPlanningPhaseStarts_NotOverTheMaximum_NorWithoutCurrent()
    {
        var session = Scenario([Dynamo, Mast, Mast, Kiln, Fighter]).WithMap(Fortifications.FortField).Start();
        var peerA = session.Peer(A);
        void SetShields(int amount)
        {
            foreach (var peer in session.Peers)
            foreach (var player in new[] { A, B })
                Play.EntityOf<Actor>(peer, player, Kiln).Stats.Shields!.Apply(Change.SetCurrent, amount);
        }
        void ShieldsShouldBe(int amount, string because)
        {
            foreach (var peer in session.Peers)
                Play.EntityOf<Actor>(peer, A, Kiln).Stats.Shields!.CurrentAmount.Should().Be(amount, because);
        }

        var kiln = Play.EntityOf<Actor>(peerA, A, Kiln);
        var inReach = peerA.Game.Entities.All.Count(entity => entity.Player.Equals(A) && entity.Blueprint.Id.Equals(Mast)
            && new Circle(3).ToPositions(entity, peerA.Game.Map!.Size).Contains(kiln.PrimaryPosition));
        inReach.Should().Be(2);

        SetShields(1);
        Play.EndPlanningPhase(session);
        ShieldsShouldBe(1, "not as an action phase starts");
        Play.PlayActionPhase(session);
        ShieldsShouldBe(3, "one from each mast");
        SetShields(5);
        Play.Turn(session);
        ShieldsShouldBe(6, "its maximum");

        peerA.LocalPlayer.UseTarget((Target)Play.Own(peerA, Fighter).GetAbility(Smite)!, null,
            Play.EntityOf<Actor>(peerA, A, Dynamo)).Message.Should().BeNullOrEmpty();
        SetShields(1);
        Play.Turn(session);
        ShieldsShouldBe(1, "the masts' abilities are disabled");
    }

    [Fact]
    public void I32_MovementGivenForAnActionPhase_ShouldBeUsableAtOnce_NotAddUp_AndBeGoneAfterIt()
    {
        var session = Scenario([Dynamo, Chapel, Chapel, Fighter]).WithMap(Fortifications.FortField).Start();
        var peerA = session.Peer(A);
        var fighter = (Unit)Play.Own(peerA, Fighter);
        Play.Turn(session);
        fighter.Movement.MaxAmount.Should().Be(3);
        var reach = peerA.Game.Movement.GetReach(fighter).Count();

        for (var turn = 0; turn < 3; turn++)
        {
            Play.EndPlanningPhase(session);
            Play.UntilInAction(session, fighter);
            foreach (var peer in session.Peers)
            {
                var movement = Play.EntityOf<Unit>(peer, A, Fighter).Movement;
                movement.MaxAmount.Should().Be(5, "3 and 2 of a chapel's, two of them don't add up");
                movement.CurrentAmount.Should().Be(5 + MovementRules.SearchIncrement, "to be moved with at once");
            }

            peerA.Game.Movement.GetReach(fighter).Count().Should().BeGreaterThan(reach);
            var from = fighter.PrimaryPosition;
            for (var moves = 0; turn == 2 && moves < 9 && peerA.Game.Movement.GetMoveTargets(fighter)
                     .MaxBy(point => (Math.Abs(point.Position.X - from.X) + Math.Abs(point.Position.Y - from.Y), point.Id))
                     is { } to && peerA.LocalPlayer.RequestMove(fighter, to).IsValid; moves++)
                session.Run();
            if (turn == 2)
                foreach (var peer in session.Peers)
                    Play.EntityOf<Unit>(peer, A, Fighter).Movement.CurrentAmount.Should().BeLessThan(1, "it is spent");
            Play.PlayActionPhase(session);
            foreach (var peer in session.Peers)
                Play.EntityOf<Unit>(peer, A, Fighter).Movement.MaxAmount.Should().Be(3, "given back");
        }
    }

    /// <summary>The wardens whose field covers the unit, the same on every peer.</summary>
    private static List<Guid> CoveringWardens(Session session, Unit unit)
    {
        var covering = session.Peers.Select(peer => Seen(peer, unit).Behaviours
            .Where(behaviour => behaviour.Blueprint.Id.Equals(Shielded))
            .Select(behaviour => behaviour.BelongsTo!.InstanceId).Order().ToList()).ToList();
        covering.Should().AllSatisfy(each => each.Should().Equal(covering[0]));
        return covering[0];
    }

    private static void Move(Session session, Unit unit, Func<MultipurposePathfinding.Point, bool> to)
    {
        var peer = session.Peer(unit.Player);
        Play.UntilInAction(session, unit);
        peer.LocalPlayer.RequestMove(unit, peer.Game.Movement.GetMoveTargets(unit).First(to)).IsValid.Should().BeTrue();
        session.Run();
    }

    private static int DistanceTo(Unit warden, LowAgeCommon.Vector2Int at)
        => MultipurposePathfinding.Follower.FootprintDistance(at, 1, warden.PrimaryPosition, warden.Size.X);

    [Fact]
    public void I33_AField_ShouldCoverTheUnitsStandingInItFromTheFirstPhase_NeverItsOwnWarden()
    {
        var session = Scenario([Crusher], [Fighter, Warden, Warden]).WithMap(CombatScenarios.WardenField).Start();
        var peerB = session.Peer(B);
        var wardens = CombatScenarios.Wardens(peerB);
        Play.EndPlanningPhase(session);

        CoveringWardens(session, Play.EntityOf<Unit>(peerB, B, Fighter)).Should()
            .Equal(wardens.Select(warden => warden.InstanceId).Order());
        CoveringWardens(session, wardens[0]).Should().Equal(wardens[1].InstanceId);
        CoveringWardens(session, wardens[1]).Should().Equal(wardens[0].InstanceId);
        CoveringWardens(session, Play.EntityOf<Unit>(peerB, A, Crusher)).Should().BeEmpty("an enemy");
    }

    [Fact]
    public void I33_LeavingOneField_ShouldEndItsCover_WhileTheOthersStays_WhoeverMoves()
    {
        var session = Scenario([Crusher], [Fighter, Warden, Warden]).WithMap(CombatScenarios.WardenField).Start();
        var peerB = session.Peer(B);
        var fighter = Play.EntityOf<Unit>(peerB, B, Fighter);
        var wardens = CombatScenarios.Wardens(peerB);
        var (staying, leaving) = (wardens[0], wardens[1]);
        Play.EndPlanningPhase(session);

        Move(session, leaving, point => MultipurposePathfinding.Follower.FootprintDistance(fighter.PrimaryPosition, 1,
            point.Position, 2) > 2);
        CoveringWardens(session, fighter).Should().Equal(staying.InstanceId);

        for (var turn = 0; turn < 4 && CoveringWardens(session, fighter).Count > 0; turn++)
        {
            Move(session, fighter, point => DistanceTo(staying, point.Position) == peerB.Game.Movement
                .GetMoveTargets(fighter).Max(target => DistanceTo(staying, target.Position)));
            Play.EndTurnOf(session, fighter);
        }

        CoveringWardens(session, fighter).Should().BeEmpty("out of both");
        Play.PlayActionPhase(session);
        Play.EndPlanningPhase(session);
        CoveringWardens(session, fighter).Should().BeEmpty();
    }

    [Fact]
    public void I33_AWardenThatCantUseItsAbilities_OrIsGone_ShouldCoverNobody()
    {
        var session = Scenario([Crusher, Leader], [Fighter, Warden, Warden]).WithMap(CombatScenarios.WardenField).Start();
        var (peerA, peerB) = (session.Peer(A), session.Peer(B));
        var fighter = Play.EntityOf<Unit>(peerB, B, Fighter);
        var wardens = CombatScenarios.Wardens(peerB);
        Play.EndPlanningPhase(session);
        CoveringWardens(session, fighter).Should().HaveCount(2);
        CombatScenarios.Approach(session, Play.EntityOf<Unit>(peerA, A, Crusher), fighter);
        Play.PlayActionPhase(session);

        peerA.LocalPlayer.UseTarget((Target)Play.Own(peerA, Crusher).GetAbility(Smite)!, null,
            peerA.Game.Entities.GetById(wardens[0].InstanceId)).Message.Should().BeNullOrEmpty();
        Play.EndPlanningPhase(session);
        CoveringWardens(session, fighter).Should().Equal(wardens[1].InstanceId);

        foreach (var peer in session.Peers)
            Seen(peer, wardens[1]).ApplyBehaviour(LowAgeCore.Behaviour.Create(peer.Game.Content.Behaviours
                .First(each => each.Id.Equals(RigUnmanned))), null, false);
        CoveringWardens(session, fighter).Should().BeEmpty("fully disabled, as a machine nobody operates");
    }

    /// <summary>The unit entrenches: at the end of its action, the bulwark is there.</summary>
    private static void EntrenchBy(Session session, Unit unit)
    {
        Play.UntilInAction(session, unit);
        session.Peer(unit.Player).LocalPlayer.UseInstant((Instant)unit.GetAbility(Entrench)!).Message.Should()
            .BeNullOrEmpty();
        Play.EndTurnOf(session, unit);
    }

    /// <summary>What the unit's ranged armour is raised by, the same on every peer.</summary>
    private static int ArmourOf(Session session, Unit unit)
    {
        var armour = session.Peers.Select(peer => (int)(Seen(peer, unit).Stats.RangedArmour!.MaxAmount - unit.Blueprint.Statistics
            .OfType<Data.CombatStat>().Single(stat => stat.CombatType.Equals(StatType.RangedArmour)).MaxAmount)).Distinct();
        return armour.Should().ContainSingle().Which;
    }

    private static List<Doodad> Bulwarks(Peer peer) => peer.Game.Entities.All.OfType<Doodad>()
        .Where(doodad => doodad.Blueprint.Id.Equals(Bulwark)).ToList();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void F44_ADoodadAsLargeAsItsCreator_ShouldLieUnderIt_ItsAreaReachingAsFarOnEverySide(bool isLarge)
    {
        var blueprint = isLarge ? Warden : Bannerman;
        var session = Scenario([Crusher], [blueprint]).WithMap("""
            ..............
            .0............
            ..............
            ..............
            .......11.....
            .......11.....
            ..............
            ..............
            ..............
            ..............
            """).Start();
        var unit = Play.EntityOf<Unit>(session.Peer(B), B, blueprint);

        EntrenchBy(session, unit);

        foreach (var peer in session.Peers)
        {
            var bulwark = Bulwarks(peer).Should().ContainSingle().Which;
            (bulwark.PrimaryPosition, bulwark.Size).Should().Be((unit.PrimaryPosition, unit.Size));
            var area = peer.Game.Areas.OfSearchBy(bulwark, new EffectId("test-bulwark-search"));
            area.Should().BeEquivalentTo(new Circle(2).ToPositions(Seen(peer, unit), peer.Game.Map!.Grid.Size));
            var (from, to) = (unit.PrimaryPosition - Vector2Int.One * 2,
                unit.PrimaryPosition + unit.Size + Vector2Int.One);
            (area.Min(tile => tile.X), area.Min(tile => tile.Y)).Should().Be((from.X, from.Y));
            (area.Max(tile => tile.X), area.Max(tile => tile.Y)).Should().Be((to.X, to.Y), "2 on every side, not 1 on some");
        }
    }

    [Fact]
    public void I34_AnEntrenchedArea_ShouldProtectItsSideInIt_FromEntering_UntilLeaving_AndEndAsItsUsersNextActionStarts()
    {
        ScenarioBuilder Field() => Scenario([Crusher], [Hoplite, Bannerman]).WithMap(CombatScenarios.WardenField);
        var session = Field().Start();
        var peerB = session.Peer(B);
        var (bannerman, hoplite) = (Play.EntityOf<Unit>(peerB, B, Bannerman), Play.EntityOf<Unit>(peerB, B, Hoplite));
        var crusher = Play.EntityOf<Unit>(peerB, A, Crusher);
        var entrenched = (Unit unit) => unit.Behaviours.Any(behaviour => behaviour.Blueprint.Id.Equals(Entrenched));
        CombatScenarios.Approach(session, Play.EntityOf<Unit>(session.Peer(A), A, Crusher), hoplite);
        Play.PlayActionPhase(session);
        CombatScenarios.Approach(session, bannerman, hoplite);
        Play.EndTurnOf(session, bannerman);
        ArmourOf(session, hoplite).Should().Be(0);

        EntrenchBy(session, bannerman);
        (ArmourOf(session, hoplite), ArmourOf(session, bannerman)).Should().Be((3, 3), "its user included");
        Seen(session.Peer(A), hoplite).Vitals.PreviewAttack(Play.EntityOf<Unit>(session.Peer(A), A, Crusher),
            AttackType.Melee).Single().Damage.Should().Be(9 - 1 - 3);
        entrenched(crusher).Should().BeFalse("an enemy next to them");

        for (var turn = 0; turn < 3; turn++)
        {
            Play.PlayActionPhase(session);
            Play.EndPlanningPhase(session);
            if (turn == 0)
            {
                ArmourOf(session, hoplite).Should().Be(3, "through the planning phase");
                var save = Save.Of(peerB.Game, SaveReplay.Serializer.Serialize, "test", DateTimeOffset.UtcNow);
                ArmourOf(Field().Continuing(save).Start(), hoplite).Should().Be(3, "in a continued game too");
            }

            Play.UntilInAction(session, bannerman);
            Bulwarks(peerB).Should().BeEmpty("its user's next action started");
            (ArmourOf(session, hoplite), ArmourOf(session, bannerman)).Should().Be((0, 0));
            peerB.LocalPlayer.UseInstant((Instant)bannerman.GetAbility(Entrench)!).Message.Should().BeNullOrEmpty();
            Play.EndTurnOf(session, bannerman);
            ArmourOf(session, hoplite).Should().Be(3, "and again");
        }

        var area = peerB.Game.Areas.OfSearchBy(Bulwarks(peerB).Single(), new EffectId("test-bulwark-search"));
        Play.PlayActionPhase(session);
        Move(session, hoplite, point => area.Contains(point.Position) is false);
        ArmourOf(session, hoplite).Should().Be(0, "out of it");
        ArmourOf(session, bannerman).Should().Be(peerB.Game.Turns.ActorInAction is null || Bulwarks(peerB).Count > 0 ? 3 : 0);
    }

    [Fact]
    public void I34_TwoEntrenchedAreas_ShouldNotAddUp_AndOnesShouldStayOnceTheOthersUserIsGone()
    {
        // Who acts first is rolled: a game where neither of the two does as the next action phase starts
        for (var seed = 1; seed <= 20; seed++)
        {
            var session = Scenario([Crusher, Spotter], [Hoplite, Warden, Bannerman]).WithSeed(seed)
                .WithMap(CombatScenarios.WardenField).Start();
            var (peerA, peerB) = (session.Peer(A), session.Peer(B));
            var hoplite = Play.EntityOf<Unit>(peerB, B, Hoplite);
            var (warden, bannerman) = (Play.EntityOf<Unit>(peerB, B, Warden), Play.EntityOf<Unit>(peerB, B, Bannerman));
            CombatScenarios.Approach(session, Play.EntityOf<Unit>(peerA, A, Crusher), hoplite);
            Play.PlayActionPhase(session);
            Play.EndPlanningPhase(session);
            while (peerB.Game.Turns.ActorInAction is { } actor)
            {
                if (actor.Equals(warden) || actor.Equals(bannerman))
                    peerB.LocalPlayer.UseInstant((Instant)actor.GetAbility(Entrench)!).Message.Should().BeNullOrEmpty();
                Play.EndTurnOf(session, actor);
            }

            Bulwarks(peerA).Should().HaveCount(2);
            ArmourOf(session, hoplite).Should().Be(3, "not 6");

            // The one whose area gave the armour goes: the other's has to give it again
            var from = hoplite.Behaviours.Single(behaviour => behaviour.Blueprint.Id.Equals(Entrenched)).History!
                .OriginEntityOrNull!;
            var (gone, staying) = from.PrimaryPosition.Equals(warden.PrimaryPosition)
                ? (warden, bannerman)
                : (bannerman, warden);
            peerA.LocalPlayer.UseTarget((Target)Play.Own(peerA, Crusher).GetAbility(Smite)!, null,
                peerA.Game.Entities.GetById(gone.InstanceId)).Message.Should().BeNullOrEmpty();
            Play.EndPlanningPhase(session);
            if (peerA.Game.Turns.ActorInAction!.InstanceId == staying.InstanceId)
                continue;

            foreach (var peer in session.Peers)
                Bulwarks(peer).Should().ContainSingle("the other went with who made it").Which.PrimaryPosition.Should()
                    .Be(staying.PrimaryPosition);
            ArmourOf(session, hoplite).Should().Be(3, "the other's");
            Play.UntilInAction(session, staying);
            ArmourOf(session, hoplite).Should().Be(0, "that one ended too");
            return;
        }

        throw new InvalidOperationException("The one staying always acted first.");
    }
}
