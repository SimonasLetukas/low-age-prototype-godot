using FluentAssertions;
using LowAgeRunner;
using LowAgeTests.Core;
using Actor = LowAgeCore.Actor;
using Unit = LowAgeCore.Unit;
using Instant = LowAgeCore.Instant;
using Target = LowAgeCore.Target;
using Gameplay = LowAgeTests.Runner.GameplayTestBlueprint;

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
    /// it); faction B's other starting entities, if given, are next to its fighter.
    /// </summary>
    private static ScenarioBuilder Scenario(IList<EntityId>? factionBStartingEntities = null)
        => GameplayTestBlueprint.Scenario([GameplayTestBlueprint.Fighter],
                factionBStartingEntities is null ? null : [GameplayTestBlueprint.Fighter, ..factionBStartingEntities])
        .WithMap("""
            00..11..
            00..11..
            ........
            ........
            """);

    private static Actor FighterOf(Peer peer, Player owner)
        => peer.Game.Entities.All.OfType<Unit>().Single(unit => unit.Player.Equals(owner));

    /// <summary>
    /// Faction B also starts with its core, which never acts: losing its fighter leaves it an entity, so the game goes
    /// on (a player with no entity left on the map loses).
    /// </summary>
    private static ScenarioBuilder ScenarioWhereFactionBKeepsAStructure() => Scenario([GameplayTestBlueprint.Core]);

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
        var session = ScenarioWhereFactionBKeepsAStructure().Start();
        var revelators = Revelators(session);
        var uee = Uee(session);
        var smite = (Target)FighterOf(revelators, revelators.Player).GetAbility(GameplayTestBlueprint.Smite)!;
        var ueeFighter = FighterOf(revelators, uee.Player);
        revelators.LocalPlayer.UseTarget(smite, null, ueeFighter).IsValid.Should().BeTrue();
        var rally = (Instant)FighterOf(uee, uee.Player).GetAbility(GameplayTestBlueprint.Rally)!;
        uee.LocalPlayer.UseInstant(rally).IsValid.Should().BeTrue();

        EndPlanningPhase(session);

        session.Peers.Should().OnlyContain(peer => peer.Game.Entities.All.OfType<Unit>().Count() == 1,
            "the smite destroyed the UEE fighter before its rally was executed");
        session.Log.OfType<ActionPhaseStartedEvent>().Should().Contain(e => e.Turn == 1,
            "every peer acknowledged the skipped rally, so the action phase started");
        session.Peers.Should().OnlyContain(peer => peer.Game.Turns.CurrentTurn == 2);
    }

    [Fact]
    public void C8_ATurnWhereNoActorCanAct_ShouldGoStraightToTheNextPlanningPhase()
    {
        var session = ScenarioWhereFactionBKeepsAStructure().Start();
        var revelators = Revelators(session);
        var uee = Uee(session);
        var smite = (Target)FighterOf(revelators, revelators.Player).GetAbility(GameplayTestBlueprint.Smite)!;
        revelators.LocalPlayer.UseTarget(smite, null, FighterOf(revelators, uee.Player));
        EndPlanningPhase(session);
        PlayActionPhase(session);

        foreach (var peer in session.Peers)
            peer.Game.Entities.All.OfType<Unit>().Should().ContainSingle();
        session.Peers.Should().OnlyContain(peer => peer.Game.Turns.CurrentTurn == 2);
    }

    [Fact]
    public void C12_AnActorDestroyedWhenTheActionBeforeItsEnds_ShouldNotGetItsAction()
    {
        // The builder must be the bomber's player's: an enemy's peer would request its action end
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

    /// <summary>Faction A's archer reaches faction B's units; everyone has room to step aside.</summary>
    private const string MudField = """
        ........
        ........
        ..0011..
        ..0011..
        ........
        ........
        """;

    /// <summary>
    /// Faction B's builder tends faction B's wounded archer: a planning ability that takes the builder's action and
    /// loops, so the builder plans every turn and never gets an action in the action phase.
    /// </summary>
    private static (Session Session, Unit Builder) PlannerOfFactionB()
    {
        var session = Gameplay.Scenario([Gameplay.Archer, Gameplay.Builder]).WithMap(MudField).Start();
        var uee = Uee(session);
        var builder = Play.EntityOf<Unit>(uee, uee.Player, Gameplay.Builder);
        var archer = Play.EntityOf<Unit>(uee, uee.Player, Gameplay.Archer);
        WoundArcherOf(session, uee.Player);
        uee.LocalPlayer.UseTarget((Target)builder.GetAbility(Gameplay.Tend)!, null, archer).Message.Should()
            .BeNullOrEmpty();
        return (session, builder);
    }

    private static void WoundArcherOf(Session session, Player owner)
    {
        foreach (var peer in session.Peers)
            Play.EntityOf<Unit>(peer, owner, Gameplay.Archer).Stats.Health!.Apply(Change.SetCurrent, 2);
    }

    /// <summary>Faction A's archer, once in action, uses a targeted ability; its action ends.</summary>
    private static void ArcherOfFactionAUses(Session session, AbilityId ability, LowAgeCore.Tile? tile,
        LowAgeCore.Entity? entity)
    {
        var revelators = Revelators(session);
        var archer = Play.EntityOf<Unit>(revelators, revelators.Player, Gameplay.Archer);
        Play.UntilInAction(session, archer);
        revelators.LocalPlayer.UseTarget((Target)archer.GetAbility(ability)!, tile, entity).Message.Should()
            .BeNullOrEmpty();
        session.Run();
        Play.EndTurnOf(session, archer);
    }

    private static void SpillOnto(Session session, Unit unit) => ArcherOfFactionAUses(session, Gameplay.Spill,
        Uee(session).Game.Map!.Grid.GetTile(unit.PrimaryPosition, false), null);

    private static IEnumerable<Unit> OnEveryPeer(Session session, Unit unit)
        => session.Peers.Select(peer => (Unit)peer.Game.Entities.GetById(unit.InstanceId)!);

    private static bool Has(Unit unit, BehaviourId behaviour)
        => unit.Behaviours.Any(attached => attached.Blueprint.Id.Equals(behaviour));

    [Fact]
    public void C13_APlannedAbilityTakingItsActorsAction_ShouldStartThatAction_HurtingAMuddiedActor_AndMuddyItAnew()
    {
        var (session, builder) = PlannerOfFactionB();
        Play.EndPlanningPhase(session);
        SpillOnto(session, builder);
        Play.PlayActionPhase(session);
        var muddied = builder.Behaviours.Single(attached => attached.Blueprint.Id.Equals(Gameplay.Muddied));
        OnEveryPeer(session, builder).Should().OnlyContain(seen => seen.Stats.Health!.CurrentAmount.Equals(6f),
            "it planned its action, so no action of its started yet");

        Play.EndPlanningPhase(session);

        foreach (var seen in OnEveryPeer(session, builder))
        {
            seen.Stats.Health!.CurrentAmount.Should().Be(5, "its action started when its tending went on");
            Has(seen, Gameplay.Muddied).Should().BeTrue("it still stands in the mud");
        }
        builder.Behaviours.Single(attached => attached.Blueprint.Id.Equals(Gameplay.Muddied)).Should()
            .NotBeSameAs(muddied, "the first ended with its action, then the mud muddied it anew");
        Uee(session).Game.Turns.CurrentInitiativeQueue.Should().NotContain(builder);
    }

    [Fact]
    public void C13_AnActorDyingWhenItsPlannedActionStarts_ShouldNotExecuteItsPlannedAbility()
    {
        var (session, builder) = PlannerOfFactionB();
        Play.EndPlanningPhase(session);
        SpillOnto(session, builder);
        Play.PlayActionPhase(session);
        WoundArcherOf(session, Uee(session).Player);
        foreach (var seen in OnEveryPeer(session, builder).ToList())
            seen.Stats.Health!.Apply(Change.SetCurrent, 1);

        Play.EndPlanningPhase(session);

        foreach (var peer in session.Peers)
        {
            peer.Game.Entities.GetById(builder.InstanceId).Should().BeNull("the mud hurt it when its action started");
            Play.EntityOf<Unit>(peer, Uee(session).Player, Gameplay.Archer).Stats.Health!.CurrentAmount.Should()
                .Be(2, "it died before it tended");
        }
    }

    [Fact]
    public void C13_ABuilderDyingWhenItsPlannedBuildStarts_ShouldHavePaidNothing_OnEveryPeer()
    {
        var session = Gameplay.Scenario([Gameplay.Archer, Gameplay.Builder]).WithMap(MudField).Start();
        var uee = Uee(session);
        var builder = Play.EntityOf<Unit>(uee, uee.Player, Gameplay.Builder);
        Play.EndPlanningPhase(session);
        SpillOnto(session, builder);
        Play.PlayActionPhase(session);
        foreach (var seen in OnEveryPeer(session, builder).ToList())
            seen.Stats.Health!.Apply(Change.SetCurrent, 1);
        var material = Play.Stockpile(uee, uee.Player, Gameplay.Material);

        var preview = uee.LocalPlayer.BeginPlacement((LowAgeCore.Build)builder.GetAbility(Gameplay.Construct)!,
            Gameplay.Marker);
        _ = preview.PlacementArea.FirstOrDefault(tile => preview.MoveTo(tile.Position));
        uee.LocalPlayer.ConfirmPlacement(preview).IsValid.Should().BeTrue();
        Play.Stockpile(uee, uee.Player, Gameplay.Material).Should().Be(material - 1, "placing pays its cost");
        Play.EndPlanningPhase(session);

        foreach (var peer in session.Peers)
        {
            peer.Game.Entities.GetById(builder.InstanceId).Should().BeNull("the mud hurt it when its action started");
            Play.Stockpile(peer, uee.Player, Gameplay.Material).Should()
                .Be(material, "it died before it built: only its own player's peer had paid");
        }
    }

    [Fact]
    public void C13_ADebuffCountedInActions_ShouldRunOut_OnAnActorThatPlansEveryTurn_AlsoInAContinuedSave()
    {
        var (session, builder) = PlannerOfFactionB();
        Play.EndPlanningPhase(session);
        ArcherOfFactionAUses(session, Gameplay.Drain, null, builder);
        Play.PlayActionPhase(session);
        OnEveryPeer(session, builder).Should().OnlyContain(seen => Has(seen, Gameplay.Crippled));
        var uee = Uee(session);
        var save = Save.FromJson(Save.Of(uee.Game, SaveReplay.Serializer.Serialize, "", DateTimeOffset.UnixEpoch)
            .ToJson());

        Play.EndPlanningPhase(session);
        OnEveryPeer(session, builder).Should().OnlyContain(seen => Has(seen, Gameplay.Crippled) == false,
            "its planned action ended");

        var continued = Gameplay.Scenario([Gameplay.Archer, Gameplay.Builder]).WithMap(MudField).Continuing(save)
            .Start();
        OnEveryPeer(continued, builder).Should().OnlyContain(seen => Has(seen, Gameplay.Crippled));
        Play.EndPlanningPhase(continued);
        OnEveryPeer(continued, builder).Should().OnlyContain(seen => Has(seen, Gameplay.Crippled) == false);
    }

    [Fact]
    public void C13_APassiveTriggeringOnItsOwnersAction_ShouldTriggerOnAPlannedOne_BeforeTheFirstActorActs()
    {
        var session = Gameplay.Scenario([Gameplay.Leader, Gameplay.Builder]).WithMap(MudField).Start();
        var revelators = Revelators(session);
        var leader = Play.EntityOf<Actor>(revelators, revelators.Player, Gameplay.Leader);
        revelators.LocalPlayer.UseInstant((Instant)leader.GetAbility(Gameplay.Tithe)!).IsValid.Should().BeTrue();

        Play.EndPlanningPhase(session);

        var log = session.Log.ToList();
        var plannedActionsEnd = log.FindIndex(e => e is PlannedActionsEndedEvent { Turn: 1 });
        var actionPhase = log.FindIndex(e => e is ActionPhaseStartedEvent { Turn: 1 });
        plannedActionsEnd.Should().BePositive();
        log.Skip(plannedActionsEnd).Take(actionPhase - plannedActionsEnd).OfType<AbilityExecutionRequestedEvent>()
            .Should().Contain(request => request.AbilityId.Equals(Gameplay.Dread) 
                                         && request.SourceActorId.Equals(leader.InstanceId),
                "the leader's aura triggers on its action, which was its planned tithe");
    }

    [Fact]
    public void C13_APlannedAbilityThatDoesntTakeItsActorsAction_ShouldStartNoAction()
    {
        var session = Gameplay.Scenario([Gameplay.Hall, Gameplay.Leader]).WithMap("""
            00......
            00......
            ........
            ........
            ........
            ......11
            ......11
            """).Start();
        var revelators = Revelators(session);
        var hall = Play.EntityOf<Actor>(revelators, revelators.Player, Gameplay.Hall);
        var train = (LowAgeCore.Build)hall.GetAbility(Gameplay.Train)!;
        train.IsPlannedAction.Should().BeFalse("the hall's production takes no action");
        var preview = revelators.LocalPlayer.BeginPlacement(train, Gameplay.Archer);
        _ = preview.PlacementArea.FirstOrDefault(tile => preview.MoveTo(tile.Position));
        revelators.LocalPlayer.ConfirmPlacement(preview).IsValid.Should().BeTrue();
        var started = new List<Actor>();
        revelators.Game.Turns.WhenActionStarted += started.Add;

        Play.EndPlanningPhase(session);

        session.Log.OfType<PlannedActionsEndedEvent>().Should().ContainSingle(e => e.Turn == 1);
        started.Should().Equal([revelators.Game.Turns.ActorInAction],
            "the hall's production started no action: only the first played action did");
    }

    private const string PreyMap = """
        ...........
        ...00.11...
        ...00.11...
        ...........
        ...........
        """;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void C14_APreySeeingAUnitInItsReach_ShouldNotEndItsAction_UntilItAttacks_ThenItEndsAtOnce(bool ranged)
    {
        var preyId = ranged ? Gameplay.Archer : Gameplay.Fighter;
        var session = Gameplay.Scenario([Gameplay.Leech], [preyId, Gameplay.Builder]).WithMap(PreyMap).Start();
        var peerB = Uee(session);
        var prey = Play.EntityOf<Unit>(peerB, CoreTestData.Uee, preyId);
        var builder = Play.EntityOf<Unit>(peerB, CoreTestData.Uee, Gameplay.Builder);
        MovementAndVisionScenarios.SeizeBeside(session,
            Play.EntityOf<Unit>(Revelators(session), CoreTestData.Revelators, Gameplay.Leech),
            Play.EntityOf<Unit>(Revelators(session), CoreTestData.Uee, preyId));

        Play.UntilInAction(session, prey);
        var legal = peerB.LocalPlayer.LegalAttacks(prey);
        legal.Should().Contain(attack => attack.Target.Equals(builder), "its own player's unit, started next to it");
        legal.Should().OnlyContain(attack => attack.AttackType.Equals(ranged ? AttackType.Ranged : AttackType.Melee));
        peerB.LocalPlayer.EndTurn().Message.Should().Be("This unit must attack.");
        prey.Abilities.Where(ability => ability.Blueprint.TurnPhase.Equals(TurnPhase.Action)).All(ability => ability.Disabled)
            .Should().BeTrue("its action may hold only attacks");

        for (var attacks = 0; attacks < 3 && peerB.Game.Turns.ActorInAction == prey; attacks++)
        {
            var (target, type) = peerB.LocalPlayer.LegalAttacks(prey).First();
            peerB.LocalPlayer.RequestAttack(prey, target, type).Message.Should().BeNullOrEmpty();
            session.Run();
        }

        foreach (var peer in session.Peers)
            peer.Game.Turns.ActorInAction.Should().NotBe(prey,
                "its attacks made (the fighter's frenzy gives it two), nothing left: its action ended");
        session.Log.OfType<ActionEndedRequestEvent>().Count(end => end.ActorInAction == prey.InstanceId).Should()
            .Be(1, "the end was requested once");
    }

    [Fact]
    public void C14_APreyWithNothingInItsReach_ShouldHaveItsActionSkippedAtOnce_OnEveryPeer()
    {
        var session = Gameplay.Scenario([Gameplay.Leech], [Gameplay.Tusker]).WithMap(PreyMap).Start();
        var peerA = Revelators(session);
        var leech = Play.EntityOf<Unit>(peerA, CoreTestData.Revelators, Gameplay.Leech);
        var tusker = Play.EntityOf<Unit>(peerA, CoreTestData.Uee, Gameplay.Tusker);
        MovementAndVisionScenarios.SeizeBeside(session, leech, tusker);
        var started = new List<Guid>();
        peerA.Game.Turns.WhenInitiativeActionStarted += actor => started.Add(actor.InstanceId);

        Play.EndTurnOf(session, leech);

        started.Should().Contain(tusker.InstanceId, "its action started");
        foreach (var peer in session.Peers)
            peer.Game.Turns.CurrentPhase.Should().Be(TurnPhase.Planning,
                "the tusker, the last to act, had nothing to attack and nowhere to move: its action ended at once");
        session.Log.OfType<ActionEndedRequestEvent>().Count(end => end.ActorInAction == tusker.InstanceId).Should()
            .Be(1, "its player's peer requested the end, once");
    }

    [Fact]
    public void C14_AUnitThatMustAttackButMayMove_ShouldNotBeSkipped_AndItsActionShouldEndOnceItAttacked()
    {
        var session = Gameplay.Scenario([Gameplay.Bomber, Gameplay.Builder], [Gameplay.Fighter]).WithMap(PreyMap)
            .Start();
        var peerA = Revelators(session);
        var peerB = Uee(session);
        var bomber = Play.EntityOf<Unit>(peerA, CoreTestData.Revelators, Gameplay.Bomber);
        var fighter = Play.EntityOf<Unit>(peerB, CoreTestData.Uee, Gameplay.Fighter);
        peerA.LocalPlayer.UseTarget((Target)bomber.GetAbility(Gameplay.Goad)!, null,
            Play.EntityOf<Unit>(peerA, CoreTestData.Uee, Gameplay.Fighter)).Message.Should().BeNullOrEmpty();
        Play.EndPlanningPhase(session);

        Play.UntilInAction(session, fighter);
        LowAgeCore.LocalPlayer.MustAttack(fighter).Should().BeTrue("it was goaded");
        peerB.LocalPlayer.LegalAttacks(fighter).Should().BeEmpty("nothing is in its reach yet");
        peerB.Game.Turns.ActorInAction.Should().Be(fighter, "it can still move: not skipped");

        var beside = peerB.Game.Movement.GetMoveTargets(fighter).Where(point => point.IsLowGround
                && MultipurposePathfinding.Follower.FootprintDistance(point.Position, 1,
                    Play.EntityOf<Unit>(peerB, CoreTestData.Revelators, Gameplay.Bomber).PrimaryPosition, 1) == 1)
            .MinBy(point => Math.Abs(point.Position.X - fighter.PrimaryPosition.X));
        peerB.LocalPlayer.RequestMove(fighter, beside!).IsValid.Should().BeTrue();
        session.Run();
        peerB.Game.Turns.ActorInAction.Should().Be(fighter, "after its move, it can attack");
        peerB.LocalPlayer.EndTurn().Message.Should().Be("This unit must attack.");

        for (var attacks = 0; attacks < 3 && peerB.Game.Turns.ActorInAction == fighter; attacks++)
        {
            peerB.LocalPlayer.EndTurn().Message.Should().Be("This unit must attack.", "while it has an attack left");
            var (target, type) = peerB.LocalPlayer.LegalAttacks(fighter).First();
            peerB.LocalPlayer.RequestAttack(fighter, target, type).Message.Should().BeNullOrEmpty();
            session.Run();
        }

        foreach (var peer in session.Peers)
            peer.Game.Turns.ActorInAction.Should().NotBe(fighter, "no attack or move left: its action ended at once");
    }

    [Fact]
    public void C14_AGameContinuedPastASkippedAction_ShouldNotRequestTheEndAgain_AndSkipItsNextAction()
    {
        var session = Gameplay.Scenario([Gameplay.Leech], [Gameplay.Tusker]).WithMap(PreyMap).Start();
        var peerA = Revelators(session);
        var leech = Play.EntityOf<Unit>(peerA, CoreTestData.Revelators, Gameplay.Leech);
        var tusker = Play.EntityOf<Unit>(peerA, CoreTestData.Uee, Gameplay.Tusker);
        MovementAndVisionScenarios.SeizeBeside(session, leech, tusker);
        Play.EndTurnOf(session, leech);
        session.Log.OfType<ActionEndedRequestEvent>().Count(end => end.ActorInAction == tusker.InstanceId).Should()
            .Be(1, "skipped");
        var save = LowAgeCore.Save.FromJson(LowAgeCore.Save.Of(peerA.Game, SaveReplay.Serializer.Serialize, "",
            DateTimeOffset.UnixEpoch).ToJson());

        var continued = Gameplay.Scenario([Gameplay.Leech], [Gameplay.Tusker]).WithMap(PreyMap).Continuing(save)
            .Start();
        continued.Run();
        var atStart = Skips(continued);
        continued.Peers.Should().OnlyContain(peer => peer.Game.Turns.CurrentPhase.Equals(TurnPhase.Planning));
        Skips(continued).Should().Be(atStart, "loading the save requested nothing");

        Play.Turn(continued);
        Skips(continued).Should().Be(atStart + 1, "its next action was skipped, once");

        int Skips(Session played) => played.Log.OfType<ActionEndedRequestEvent>()
            .Count(end => end.ActorInAction == tusker.InstanceId);
    }

    [Fact]
    public void C15_ActorsThatCouldStartAPlanningAbility_ShouldBeListedInThePlanningPhase_UntilTheyWorkOnOne()
    {
        var session = ScenarioWhereFactionBKeepsAStructure().Start();
        var peer = Uee(session);
        var core = Play.Own(peer, GameplayTestBlueprint.Core);
        var listed = peer.LocalPlayer.ActorsWithPlanningAbilities();
        listed.Should().Contain(core, "its research is a planning ability");
        listed.Should().OnlyContain(actor => actor.Player.Equals(CoreTestData.Uee));

        var study = (LowAgeCore.Research)core.GetAbility(GameplayTestBlueprint.Study)!;
        peer.LocalPlayer.Research(study, GameplayTestBlueprint.Masonry).IsValid.Should().BeTrue();
        peer.LocalPlayer.ActorsWithPlanningAbilities().Should().NotContain(core, "it works on its research");

        Play.EndPlanningPhase(session);
        peer.Game.Turns.CurrentPhase.Should().Be(TurnPhase.Action);
        peer.LocalPlayer.ActorsWithPlanningAbilities().Should().BeEmpty("the action phase has its initiative queue");
    }

    #region Sleeping actors (C19)

    /// <summary>Faction B's core, fighter and builder can each start something in the planning phase.</summary>
    private static Session SleepScenario() => Gameplay.Scenario([Gameplay.Fighter], [Gameplay.Core, Gameplay.Fighter, Gameplay.Builder])
        .Start();

    [Fact]
    public void C19_GoingOnToTheNextActor_ShouldPutTheOneLeftToSleep_UntilTheNextPlanningPhase_ThenNobodyIsLeft()
    {
        var session = SleepScenario();
        var player = Uee(session).LocalPlayer;
        var listed = player.ActorsWithPlanningAbilities();
        listed.Should().HaveCountGreaterThan(2);

        var last = listed[^1];
        player.GoOnToNextActor(null).Should().Be(listed[0], "nobody is looked at yet");
        player.GoOnToNextActor(last).Should().Be(listed[0], "after the last one, the first");
        player.SleepOf(last).Should().Be(Sleep.ThisTurn);

        var visited = new List<Actor>();
        for (var actor = player.GoOnToNextActor(null); actor is not null; actor = player.GoOnToNextActor(actor))
            visited.Add(actor);
        visited.Should().Equal(listed.SkipLast(1), "each of the others once, in their order");
        player.ActorsWithPlanningAbilities().Should().BeEmpty();
        player.GoOnToNextActor(last).Should().BeNull();

        Play.Turn(session);
        player.ActorsWithPlanningAbilities().Should().Equal(listed, "everyone is awake again");
        listed.Should().OnlyContain(actor => player.SleepOf(actor) == Sleep.None);
    }

    [Fact]
    public void C19_GoingOnFromAnActorThatPlansSomething_ShouldNotPutItToSleep()
    {
        var session = SleepScenario();
        var player = Uee(session).LocalPlayer;
        var core = Play.Own(Uee(session), Gameplay.Core);
        player.Research((LowAgeCore.Research)core.GetAbility(Gameplay.Study)!, Gameplay.Masonry).IsValid.Should().BeTrue();

        player.GoOnToNextActor(core).Should().NotBeNull().And.NotBe(core);

        player.SleepOf(core).Should().Be(Sleep.None);
        core.GetAbility(Gameplay.Study)!.IsActivated.Should().BeTrue();
    }

    [Fact]
    public void C19_ChangingAnActorsSleep_ShouldCancelWhatItPlans_LastForGoodTheSecondTime_AndWakeItTheThird()
    {
        var session = SleepScenario();
        var peer = Uee(session);
        var player = peer.LocalPlayer;
        var core = Play.Own(peer, Gameplay.Core);
        var study = (LowAgeCore.Research)core.GetAbility(Gameplay.Study)!;
        var stockpile = peer.Game.Resources.GetCurrentPlayerStockpile(peer.Player).ToList();
        player.Research(study, Gameplay.Masonry).IsValid.Should().BeTrue();

        player.ChangeSleep(core).IsValid.Should().BeTrue();
        study.IsActivated.Should().BeFalse("its research is cancelled");
        peer.Game.Resources.GetCurrentPlayerStockpile(peer.Player).Should().BeEquivalentTo(stockpile, "and refunded");
        player.SleepOf(core).Should().Be(Sleep.ThisTurn);
        player.ActorsWithPlanningAbilities().Should().NotContain(core);

        player.ChangeSleep(core).IsValid.Should().BeTrue();
        player.SleepOf(core).Should().Be(Sleep.ForGood);
        Play.Turn(session);
        player.SleepOf(core).Should().Be(Sleep.ForGood, "a new planning phase doesn't wake it");
        player.ActorsWithPlanningAbilities().Should().NotContain(core).And.NotBeEmpty();

        player.ChangeSleep(core).IsValid.Should().BeTrue();
        player.SleepOf(core).Should().Be(Sleep.None);
        player.ActorsWithPlanningAbilities().Should().Contain(core);
    }

    [Fact]
    public void C19_Sleep_ShouldOnlyChangeForThePlayersOwnActors_WhileTheyPlan()
    {
        var session = SleepScenario();
        var peer = Uee(session);
        var core = Play.Own(peer, Gameplay.Core);
        var theirs = Play.EntityOf<Unit>(peer, Revelators(session).Player, Gameplay.Fighter);
        peer.LocalPlayer.CanSleep(theirs).Should().BeFalse();
        peer.LocalPlayer.ChangeSleep(theirs).IsValid.Should().BeFalse();

        peer.LocalPlayer.EndTurn().IsValid.Should().BeTrue();
        peer.LocalPlayer.ChangeSleep(core).Message.Should().Be("Nothing can be ordered or cancelled after ending the turn.");

        Play.EndPlanningPhase(session);
        peer.LocalPlayer.ChangeSleep(core).IsValid.Should().BeFalse("nobody plans in the action phase");
        peer.LocalPlayer.SleepOf(core).Should().Be(Sleep.None);
    }

    #endregion

    #region Fully disabled actors (the bomber's daze: no ability, attack or move of its own, the action phase sat out)

    private static Player A => CoreTestData.Revelators;
    private static Player B => CoreTestData.Uee;

    private static readonly GameOptions DeterministicOptions =
        new(UseLineOfSight: false, ResearchEnabled: true, DeterministicInitiative: true);

    private static T Seen<T>(Peer peer, T entity) where T : LowAgeCore.Entity
        => (T)peer.Game.Entities.GetById(entity.InstanceId)!;

    private static int InFormation(Unit unit) => unit.Behaviours.Count(behaviour =>
        behaviour.Blueprint.Id.Equals(Gameplay.InFormation));

    /// <summary>The bomber, in its action this turn (or the next), dazes the entity (when its action ends).</summary>
    private static void Daze(Session session, Unit bomber, LowAgeCore.Entity target)
    {
        var peer = session.Peer(bomber.Player);
        Play.UntilInAction(session, bomber);
        peer.LocalPlayer.UseTarget((Target)bomber.GetAbility(Gameplay.Daze)!, null, target).Message.Should()
            .BeNullOrEmpty();
        session.Run();
        Play.EndTurnOf(session, bomber);
    }

    /// <summary>On the first peer: every actor whose action starts.</summary>
    private static List<Actor> ActionsStarted(Session session)
    {
        var started = new List<Actor>();
        session.Peers[0].Game.Turns.WhenActionStarted += actor => started.Add(actor);
        return started;
    }

    /// <summary>Faction A's bomber at (0, 0); faction B's two hoplites at (2, 0) and (3, 0).</summary>
    private const string DazeField = "0.11";

    [Fact]
    public void C16_AFullyDisabledUnit_ShouldDoNothing_AndSitOutTheNextActionPhase_ThenActAgain()
    {
        var session = Gameplay.Scenario([Gameplay.Bomber], [Gameplay.Hoplite, Gameplay.Hoplite]).WithMap(DazeField)
            .Start();
        var peerA = Revelators(session);
        var bomber = Play.EntityOf<Unit>(peerA, A, Gameplay.Bomber);
        var dazed = Play.EntityOf<Unit>(peerA, B, Gameplay.Hoplite, new LowAgeCommon.Vector2Int(2, 0));
        var other = Play.EntityOf<Unit>(peerA, B, Gameplay.Hoplite, new LowAgeCommon.Vector2Int(3, 0));
        Play.Turn(session);

        Daze(session, bomber, dazed);
        foreach (var peer in session.Peers)
        {
            var seen = Seen(peer, dazed);
            seen.FullyDisabled.Should().BeTrue();
            seen.AbilitiesDisabled.Should().BeTrue("its passives too");
            seen.ActionEconomy.CanMove.Should().BeFalse();
            seen.CanAttack(AttackType.Melee).Should().BeFalse();
            InFormation(Seen(peer, other)).Should().Be(0, "its formation is off");
            InFormation(seen).Should().Be(1, "it still gets the other's");
        }

        Play.PlayActionPhase(session);
        var started = ActionsStarted(session);
        Play.Turn(session);
        started.Should().Contain(Seen(session.Peers[0], other)).And.NotContain(dazed, "it sits out the action phase it is dazed through");

        started.Clear();
        Play.Turn(session);
        started.Should().Contain(dazed, "the daze ended with the previous action phase");
        foreach (var peer in session.Peers)
            Seen(peer, dazed).FullyDisabled.Should().BeFalse();
    }

    /// <summary>Faction A's bomber at (0, 0); faction B's builder at (2, 0) (acting after the bomber).</summary>
    private const string BomberAndBuilderField = "0.1";

    [Fact]
    public void C16_AUnitFullyDisabledBeforeItsTurn_ShouldHaveItsActionEndedAtOnce_AndPlanNothing()
    {
        var session = Gameplay.Scenario([Gameplay.Bomber], [Gameplay.Builder]).WithMap(BomberAndBuilderField)
            .WithOptions(DeterministicOptions).Start();
        var peerA = Revelators(session);
        var peerB = Uee(session);
        var bomber = Play.EntityOf<Unit>(peerA, A, Gameplay.Bomber);
        var builder = Play.EntityOf<Unit>(peerB, B, Gameplay.Builder);
        Play.Turn(session);
        peerB.LocalPlayer.ActorsWithPlanningAbilities().Should().Contain(builder);

        var started = ActionsStarted(session);
        Daze(session, bomber, builder);

        started.Should().Contain(builder, "its action came after the bomber's");
        foreach (var peer in session.Peers)
            peer.Game.Turns.CurrentPhase.Should().Be(TurnPhase.Planning, "its action ended at once, the phase with it");
        Seen(peerB, builder).ActionEconomy.CanMove.Should().BeFalse();
        peerB.LocalPlayer.ActorsWithPlanningAbilities().Should().NotContain(builder, "its planning abilities are off");
    }

    [Fact]
    public void C16_AFullyDisabledStructure_ShouldHaveItsAbilitiesOff()
    {
        var session = Gameplay.Scenario([Gameplay.Bomber], [Gameplay.Builder, Gameplay.Core])
            .WithMap("...0....\n........\n....1111\n....1111\n....1111").Start();
        var peerA = Revelators(session);
        var core = Play.EntityOf<Actor>(peerA, B, Gameplay.Core);
        Play.Turn(session);
        Daze(session, Play.EntityOf<Unit>(peerA, A, Gameplay.Bomber), core);

        foreach (var peer in session.Peers)
        {
            Seen(peer, core).FullyDisabled.Should().BeTrue();
            Seen(peer, core).Abilities.Should().OnlyContain(ability => ability.Disabled);
        }
    }

    [Fact]
    public void C16_AContinuedGame_ShouldKeepAUnitFullyDisabled_AndOutOfTheActionPhase()
    {
        var session = Gameplay.Scenario([Gameplay.Bomber], [Gameplay.Hoplite, Gameplay.Hoplite]).WithMap(DazeField)
            .Start();
        var peerA = Revelators(session);
        var dazed = Play.EntityOf<Unit>(peerA, B, Gameplay.Hoplite, new LowAgeCommon.Vector2Int(2, 0));
        Play.Turn(session);
        Daze(session, Play.EntityOf<Unit>(peerA, A, Gameplay.Bomber), dazed);
        Play.PlayActionPhase(session);

        var save = LowAgeCore.Save.Of(peerA.Game, SaveReplay.Serializer.Serialize, "test", DateTimeOffset.UtcNow);
        var continued = Gameplay.Scenario([Gameplay.Bomber], [Gameplay.Hoplite, Gameplay.Hoplite]).WithMap(DazeField)
            .Continuing(save).Start();
        foreach (var peer in continued.Peers)
            Seen(peer, dazed).FullyDisabled.Should().BeTrue("in the continued game too");

        var started = ActionsStarted(continued);
        Play.Turn(continued);
        started.Should().NotContain(dazed);
    }

    #endregion

    #region Orders given too late

    /// <summary>Material tiles around faction A's start, for a mine both its builders reach; faction B in sight.</summary>
    private const string LateOrdersField = """
        sssss...
        s000s...
        s000s...
        s000s...
        sssss...
        ......11
        ......11
        """;

    /// <summary>
    /// A game in a planning phase, one of faction A's builders building a mine (placed the turn before, unless it is to be
    /// helped: it would soon need no help), and the order faction A gives in it ("withdraw": cancels a marker it placed
    /// in it).
    /// </summary>
    private static (Session Session, Func<ValidationResult> Give) WithOrder(string order)
    {
        var session = Gameplay.Scenario([Gameplay.Leader, Gameplay.Fighter, Gameplay.Builder, Gameplay.Builder,
            Gameplay.Core], [Gameplay.Leader, Gameplay.Fighter]).WithMap(LateOrdersField).Start();
        var peerA = Revelators(session);
        var player = peerA.LocalPlayer;
        var fighter = Play.Own(peerA, Gameplay.Fighter);
        var builds = peerA.Game.Entities.All.OfType<Unit>()
            .Where(unit => unit.Player.Equals(A) && unit.Blueprint.Id.Equals(Gameplay.Builder))
            .Select(builder => (LowAgeCore.Build)builder.GetAbility(Gameplay.Construct)!).ToList();
        var mine = player.BeginPlacement(builds[0], Gameplay.Mine);
        builds[1].GetTargetPositions().Any(mine.MoveTo).Should().BeTrue("both builders reach it");
        player.ConfirmPlacement(mine).Message.Should().BeNullOrEmpty();
        if (order is not "help")
            Play.Turn(session);
        var marker = order is "withdraw" ? player.BeginPlacement(builds[1], Gameplay.Marker) : null;
        if (marker is not null)
            Place(player, marker).Message.Should().BeNullOrEmpty();

        return (session, () => order switch
        {
            "instant" => player.UseInstant((Instant)fighter.GetAbility(Gameplay.Rally)!),
            "toggle" => player.UseToggle((LowAgeCore.Toggle)fighter.GetAbility(Gameplay.Fury)!),
            "target" => player.UseTarget((Target)fighter.GetAbility(Gameplay.Smite)!, null,
                Play.EntityOf<Actor>(peerA, B, Gameplay.Fighter)),
            "help" => player.HelpBuild(builds[1], mine.Entity),
            "research" => player.Research((LowAgeCore.Research)Play.Own(peerA, Gameplay.Core)
                .GetAbility(Gameplay.Study)!, Gameplay.Rope),
            "placement" => Place(player, player.BeginPlacement(builds[1], Gameplay.Marker)),
            "cancel" => player.CancelActivations(builds[0]),
            "withdraw" => player.CancelCandidate(marker!.Entity),
            _ => throw new ArgumentOutOfRangeException(nameof(order), order, null)
        });
    }

    private static ValidationResult Place(LowAgeCore.LocalPlayer player, LowAgeCore.PlacementPreview preview)
    {
        preview.PlacementArea.Any(tile => preview.MoveTo(tile.Position)).Should().BeTrue();
        var result = player.ConfirmPlacement(preview);
        if (result.IsValid is false)
            player.CancelPlacement(preview);
        return result;
    }

    /// <summary>Every kind of order of a planning phase, cancelling an ability and a placement among them.</summary>
    private static readonly string[] Orders =
        ["instant", "toggle", "target", "help", "research", "placement", "cancel", "withdraw"];

    public static IEnumerable<object[]> LateOrders =>
        from moment in new[] { typeof(PlanningPhaseEndedResponseEvent), typeof(PlannedActionsEndedEvent) }
        from order in Orders
        select new object[] { moment, order };

    [Theory]
    [MemberData(nameof(LateOrders))]
    public void C17_AnOrderGivenOnceThePlanningPhaseEnded_ShouldBeRefused_AndTheGameGoOnAlikeOnEveryPeer(Type endedBy,
        string order)
    {
        var (session, give) = WithOrder(order);
        var peerA = Revelators(session);
        var material = Play.Stockpile(peerA, A, Gameplay.Material);
        ValidationResult? result = null;
        peerA.EventApplied += (_, applied, _) =>
        {
            if (result is null && applied.GetType() == endedBy)
                result = give();
        };

        Play.EndPlanningPhase(session);
        foreach (var peer in session.Peers)
            Play.Stockpile(peer, A, Gameplay.Material).Should().Be(material, "nothing is paid");
        Play.PlayActionPhase(session);
        Play.Turn(session);

        result!.Value.Message.Should().Be("Nothing can be ordered or cancelled after ending the turn.");
    }

    public static IEnumerable<object[]> OrdersAfterNextTurn =>
        from whileTheServersEndIsOnItsWay in new[] { false, true }
        from order in Orders
        select new object[] { order, whileTheServersEndIsOnItsWay };

    [Theory]
    [MemberData(nameof(OrdersAfterNextTurn))]
    public void C17_AnOrderGivenAfterThePlayersOwnNextTurn_ShouldBeRefused_AndTheGameGoOnAlikeOnEveryPeer(string order,
        bool whileTheServersEndIsOnItsWay)
    {
        var (session, give) = WithOrder(order);
        var peerA = Revelators(session);
        var material = Play.Stockpile(peerA, A, Gameplay.Material);
        ValidationResult? result = null;
        session.Relaying += (relayed, _) =>
        {
            if (whileTheServersEndIsOnItsWay && relayed is PlanningPhaseEndedResponseEvent)
                result ??= give();
        };
        var given = session.Log.Count;
        peerA.LocalPlayer.EndTurn().IsValid.Should().BeTrue();
        session.Run();
        if (whileTheServersEndIsOnItsWay is false)
        {
            peerA.Game.Turns.CurrentPhase.Should().Be(TurnPhase.Planning, "the other player still plans");
            result = give();
            peerA.LocalPlayer.ActorsWithPlanningAbilities().Should().BeEmpty("none can start anything any more");
            Uee(session).LocalPlayer.CanActWith(Play.Own(Uee(session), Gameplay.Fighter)).IsValid.Should()
                .BeTrue("the other player goes on planning");
        }

        Play.Stockpile(peerA, A, Gameplay.Material).Should().Be(material, "nothing is paid nor given back");
        Uee(session).LocalPlayer.EndTurn();
        session.Run();

        result!.Value.Message.Should().Be("Nothing can be ordered or cancelled after ending the turn.");
        // What was planned before Next Turn is carried out, nothing else: the mine is built on, the marker placed
        session.Log.Skip(given).OfType<AbilityExecutionRequestedEvent>()
            .Where(execution => peerA.Game.Entities.GetById(execution.SourceActorId) is Actor source
                                && source.Player.Equals(A)
                                && source.GetAbility(execution.AbilityId) is not LowAgeCore.Passive)
            .Select(execution => execution.AbilityId).Should()
            .Equal(Enumerable.Repeat(Gameplay.Construct, order is "withdraw" ? 2 : 1));
        foreach (var peer in session.Peers)
            peer.Game.Entities.All.Count(entity => entity.Blueprint.Id.Equals(Gameplay.Marker)).Should()
                .Be(order is "withdraw" ? 1 : 0);
        Play.PlayActionPhase(session);
        peerA.LocalPlayer.CanActWith(Play.Own(peerA, Gameplay.Fighter)).IsValid.Should()
            .BeTrue("the next planning phase takes orders again");
        Play.Turn(session);
    }

    [Theory]
    [InlineData("move", false)]
    [InlineData("attack", false)]
    [InlineData("ability", false)]
    [InlineData("move", true)]
    [InlineData("attack", true)]
    [InlineData("ability", true)]
    public void C18_AnOrderGivenOnceItsActorsActionEnded_ShouldBeRefused(string order, bool onceTheEndIsApplied)
    {
        var session = Gameplay.Scenario([Gameplay.Bomber], [Gameplay.Fighter]).WithMap("""
            .....
            .01..
            .....
            """).Start();
        var peerA = Revelators(session);
        var player = peerA.LocalPlayer;
        var bomber = Play.EntityOf<Unit>(peerA, A, Gameplay.Bomber);
        var enemy = Play.EntityOf<Unit>(peerA, B, Gameplay.Fighter);
        Play.UntilInAction(session, bomber);
        var destination = player.GetMoveTargets(bomber).First(point => point.Position.Equals(bomber.PrimaryPosition) is false);
        player.ValidateAttack(bomber, enemy, AttackType.Melee).Message.Should().BeNullOrEmpty();
        ValidationResult? result = null;
        peerA.EventApplied += (_, applied, _) =>
        {
            if (onceTheEndIsApplied && applied is ActionEndedRequestEvent)
                result ??= Order();
        };

        player.EndTurn().IsValid.Should().BeTrue();
        if (onceTheEndIsApplied is false)
            result = Order();
        var ended = session.Log.Count;
        session.Run();

        result!.Value.Message.Should().Be("This action has already ended.");
        session.Log.Skip(ended).Should().NotContain(relayed => relayed is UnitMovedAlongPathEvent
            || relayed is EntityAttackedEvent || relayed is AbilityExecutionRequestedEvent);
        Play.PlayActionPhase(session);
        Play.UntilInAction(session, bomber);
        Order().Message.Should().BeNullOrEmpty("its next action takes orders again");
        return;

        ValidationResult Order() => order switch
        {
            "move" => player.RequestMove(bomber, destination),
            "attack" => player.RequestAttack(bomber, enemy, AttackType.Melee),
            _ => player.UseInstant((Instant)bomber.GetAbility(Gameplay.Scorch)!)
        };
    }

    #endregion
}
