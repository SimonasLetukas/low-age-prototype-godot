using FluentAssertions;
using LowAgeRunner;
using LowAgeTests.Core;
using static LowAgeTests.Runner.GameplayTestBlueprint;

namespace LowAgeTests.Runner;

using Build = LowAgeCore.Build;
using Kinds = LowAgeCore.EventLogEntry.Kinds;
using Research = LowAgeCore.Research;
using Unit = LowAgeCore.Unit;

/// <summary>
/// Scenario section L (testing.md, "Scenario sections and names") (the event log: what each player saw happen, and
/// which of it they commanded themselves), on the gameplay test blueprint.
/// </summary>
public class EventLogScenarios
{
    /// <summary>Material tiles for mines next to faction A's start, faction B in sight.</summary>
    private const string Yard = """
        s..^....
        .00^....
        s00.....
        ........
        ........
        ......11
        ......11
        """;

    private static Player A => CoreTestData.Revelators;
    private static Player B => CoreTestData.Uee;

    private static Session Logged(ScenarioBuilder builder)
    {
        var session = builder.Build();
        foreach (var peer in session.Peers)
            peer.Game.StartEventLog();
        return session.Start();
    }

    private static IReadOnlyList<EventLogEntry> LogOf(Peer peer) => peer.Game.EventLog!.Entries;

    [Fact]
    public void L1_TheLog_ShouldStartWithTheFirstTurnsPlanningPhase_NothingOfTheSetUp()
    {
        var session = Logged(Scenario([Fighter]).WithMap("01"));

        foreach (var peer in session.Peers)
        {
            LogOf(peer).Should().NotBeEmpty();
            LogOf(peer).Should().OnlyContain(entry => entry.Turn >= 1);
            LogOf(peer)[0].Kind.Should().Be(Kinds.PhaseStarted);
            LogOf(peer)[0].Phase.Should().Be(TurnPhase.Planning);
            LogOf(peer)[0].IsNews.Should().BeFalse("the turn shows a phase starting");
        }
    }

    [Fact]
    public void L2_AnAttack_ShouldBeOneEntryWithItsDamage_OnEveryPeerSeeingIt_CommandedOnlyForTheAttacker()
    {
        var session = Logged(Scenario([Fighter]).WithMap("01"));
        var peerA = session.Peer(A);
        var fighter = Play.EntityOf<Unit>(peerA, A, Fighter);
        var target = Play.EntityOf<Unit>(peerA, B, Fighter);
        Play.UntilInAction(session, fighter);

        peerA.LocalPlayer.RequestAttack(fighter, target, AttackType.Melee).IsValid.Should().BeTrue();
        session.Run();

        foreach (var peer in session.Peers)
        {
            var attack = LogOf(peer).Last(entry => entry.Kind is Kinds.Attacked);
            attack.Brief.Should().Be("test-fighter attacked test-fighter (3 damage)");
            attack.Player.Should().Be(A);
            attack.Commanded.Should().Be(peer.Player.Equals(A));
            attack.IsNews.Should().Be(peer.Player.Equals(B), "faction B's player didn't attack");
            var venom = LogOf(peer).Single(entry => entry.Kind is Kinds.Damaged);
            venom.Brief.Should().Be("test-fighter dealt 1 damage", "its on-hit passive executes on its own");
            venom.Commanded.Should().Be(peer.Player.Equals(A), "the attacker's own passive in its action");
            var poisoned = LogOf(peer).Single(entry => entry.Kind is Kinds.BehaviourApplied);
            poisoned.Brief.Should().Contain("Poison");
            poisoned.Commanded.Should().Be(peer.Player.Equals(A));
            poisoned.IsNews.Should().Be(peer.Player.Equals(B), "another player poisoned faction B's fighter");
            LogOf(peer).Should().NotContain(entry => entry.Kind == Kinds.AbilityUsed, "a passive isn't used");
        }
    }

    [Fact]
    public void L3_AMove_ShouldBeLogged_ForThePlayerSeeingIt_AsNews_AndForTheMoverAsCommanded()
    {
        var session = Logged(Scenario([Fighter]).WithMap("0...1"));
        var peerA = session.Peer(A);
        var fighter = Play.EntityOf<Unit>(peerA, A, Fighter);
        Play.UntilInAction(session, fighter);

        var next = peerA.Game.Movement.GetMoveTargets(fighter)
            .First(point => point.Position.Equals(fighter.PrimaryPosition) is false);
        peerA.LocalPlayer.RequestMove(fighter, next).IsValid.Should().BeTrue();
        session.Run();

        var moved = LogOf(peerA).Last(entry => entry.Kind is Kinds.Moved);
        moved.Commanded.Should().BeTrue();
        moved.Position.Should().Be(next.Position);
        var seen = LogOf(session.Peer(B)).Last(entry => entry.Kind is Kinds.Moved);
        seen.Commanded.Should().BeFalse("faction B's player didn't move it");
        seen.IsNews.Should().BeTrue();
        moved.IsNews.Should().BeFalse();
        seen.Player.Should().Be(A);
    }

    [Fact]
    public void L4_FinishedResearch_ShouldBeLoggedForItsPlayerOnly_AsAReminder()
    {
        var session = Logged(Scenario([GameplayTestBlueprint.Core]).WithMap("""
            00......
            00......
            ........
            ......11
            ......11
            """));
        var peerB = session.Peer(B);
        var study = (Research)Play.Own(peerB, GameplayTestBlueprint.Core).GetAbility(Study)!;

        peerB.LocalPlayer.Research(study, Masonry).IsValid.Should().BeTrue();
        for (var turn = 0; turn < 5 && peerB.Game.Research.GetResearchByPlayer(B).Count == 0; turn++)
            Play.Turn(session);

        var researched = LogOf(peerB).Single(entry => entry.Kind is Kinds.ResearchGained);
        researched.Brief.Should().Be("Research finished: Masonry");
        researched.Commanded.Should().BeFalse("it finished turns after it was started");
        researched.IsNews.Should().BeTrue();
        LogOf(session.Peer(A)).Should().NotContain(entry => entry.Kind == Kinds.ResearchGained,
            "another player's research is not seen");
    }

    [Fact]
    public void L5_AnAuraRenewedAsItsSourceMoves_ShouldLogNothing_AndLeavingIt_ShouldBeLoggedButNoNews()
    {
        var session = Logged(Scenario([Leader, Fighter]).WithMap("""
            00........
            ..........
            ..........
            ........11
            """));
        var peerA = session.Peer(A);
        var leader = (Unit)Play.Own(peerA, Leader);
        var fighter = (Unit)Play.Own(peerA, Fighter);
        bool AboutDread(EventLogEntry entry) => entry.Kind is Kinds.BehaviourApplied or Kinds.BehaviourEnded
                                                && entry.Entities[0] == fighter;

        Play.UntilInAction(session, leader);
        var logged = LogOf(peerA).Count;
        peerA.LocalPlayer.RequestMove(leader, peerA.Game.Movement.GetMoveTargets(leader)
            .Where(point => point.Position.Equals(leader.PrimaryPosition) is false)
            .MinBy(point => Distance(point.Position, fighter.PrimaryPosition))!).IsValid.Should().BeTrue();
        session.Run();
        LogOf(peerA).Skip(logged).Where(AboutDread).Should().BeEmpty(
            "the fighter stayed in the aura: it was renewed, not ended");

        Play.EndTurnOf(session, leader);
        Play.UntilInAction(session, fighter);
        var away = peerA.Game.Movement.GetMoveTargets(fighter)
            .MaxBy(point => Distance(point.Position, leader.PrimaryPosition))!;
        Distance(away.Position, leader.PrimaryPosition).Should().BeGreaterThan(3, "the aura reaches 3");
        peerA.LocalPlayer.RequestMove(fighter, away).IsValid.Should().BeTrue();
        session.Run();
        Play.EndTurnOf(session, fighter);

        var left = LogOf(peerA).Last(entry => AboutDread(entry));
        left.Kind.Should().Be(Kinds.BehaviourEnded, "it left the aura");
        left.IsNews.Should().BeFalse("the fighter's own panel shows its behaviours");
    }

    [Fact]
    public void L6_ABuild_ShouldBeLoggedAsItsPlayersOwnPlacement_AndItsCompletionTurnsLater_AsAReminder()
    {
        var session = Logged(Scenario([Leader, Builder]).WithMap(Yard));
        var peerA = session.Peer(A);
        var preview = peerA.LocalPlayer.BeginPlacement((Build)Play.Own(peerA, Builder).GetAbility(Construct)!, Mine);
        TryPlace(peerA, preview).IsValid.Should().BeTrue();
        var mine = preview.Entity;

        Play.EndPlanningPhase(session);
        var placed = LogOf(peerA).Single(entry => entry.Kind is Kinds.Placed && entry.Entities[0].Equals(mine));
        placed.Brief.Should().Be("Mine is being built");
        placed.IsNews.Should().BeFalse("faction A's player planned it");
        for (var turn = 0; turn < 10 && peerA.Game.Entities.GetById(mine.InstanceId)!.Lifecycle.IsCompleted is false;
             turn++)
            Play.Turn(session);

        var completed = LogOf(peerA).Single(entry => entry.Kind is Kinds.Completed && entry.Entities[0].Equals(mine));
        completed.Turn.Should().BeGreaterThan(placed.Turn, "80 essence takes turns");
        completed.Commanded.Should().BeFalse("it was built over turns");
        completed.IsNews.Should().BeTrue();
    }

    [Fact]
    public void L6_AnEntityCompletedInThePhaseItWasPlaced_ShouldBeNoNewsForItsPlayer()
    {
        var session = Logged(Scenario([Leader, Builder]).WithMap(Yard));
        var peerA = session.Peer(A);
        var preview = peerA.LocalPlayer.BeginPlacement((Build)Play.Own(peerA, Builder).GetAbility(Construct)!, Marker);
        TryPlace(peerA, preview).IsValid.Should().BeTrue();

        Play.EndPlanningPhase(session);

        var aboutTheMarker = LogOf(peerA)
            .Where(entry => entry.Entities.FirstOrDefault()?.Equals(preview.Entity) ?? false)
            .ToList();
        aboutTheMarker.Select(entry => entry.Kind).Should().Equal(Kinds.Placed, Kinds.Completed);
        aboutTheMarker.Should().OnlyContain(entry => entry.IsNews == false,
            "faction A's player built it right now, without a build time");
    }

    [Fact]
    public void L7_APlacementCancelledWhilePlacingOrAsACandidate_ShouldLogNothing()
    {
        var session = Logged(Scenario([Leader, Builder]).WithMap(Yard));
        var peerA = session.Peer(A);
        var build = (Build)Play.Own(peerA, Builder).GetAbility(Construct)!;
        var logged = LogOf(peerA).Count;

        var placing = peerA.LocalPlayer.BeginPlacement(build, Mine);
        _ = placing.PlacementArea.FirstOrDefault(tile => placing.MoveTo(tile.Position));
        peerA.LocalPlayer.CancelPlacement(placing);
        var candidate = peerA.LocalPlayer.BeginPlacement(build, Mine);
        TryPlace(peerA, candidate).IsValid.Should().BeTrue();
        peerA.LocalPlayer.CancelCandidate(candidate.Entity);
        session.Run();

        LogOf(peerA).Skip(logged).Should().BeEmpty("neither mine entered the game");
    }

    [Fact]
    public void L8_Doodads_ShouldNotBeLoggedAppearingOrDestroyed_TheMoveLeavingThemShould()
    {
        var session = Logged(Scenario([Hauler]).WithMap("""
            .........
            .0.......
            .........
            .........
            .......1.
            """));
        var peerA = session.Peer(A);
        var hauler = Play.EntityOf<Unit>(peerA, A, Hauler);
        Play.UntilInAction(session, hauler);
        var target = peerA.Game.Movement.GetMoveTargets(hauler)
            .First(point => point.Position.Equals(hauler.PrimaryPosition + new LowAgeCommon.Vector2Int(3, 0)));
        peerA.LocalPlayer.RequestMove(hauler, target).IsValid.Should().BeTrue();
        session.Run();
        peerA.Game.Entities.All.OfType<LowAgeCore.Doodad>().Should().Contain(doodad => doodad.Blueprint.Id.Equals(Ember),
            "the cart left embers behind");
        for (var turn = 0; turn < 3 && peerA.Game.Entities.All.OfType<LowAgeCore.Doodad>()
                 .Any(doodad => doodad.Blueprint.Id.Equals(Ember)); turn++)
            Play.Turn(session);
        peerA.Game.Entities.All.OfType<LowAgeCore.Doodad>().Should()
            .NotContain(doodad => doodad.Blueprint.Id.Equals(Ember), "the embers faded");

        foreach (var peer in session.Peers)
        {
            LogOf(peer).Where(entry => entry.Entities.FirstOrDefault() is LowAgeCore.Doodad)
                .Select(entry => entry.Kind).Should().NotContain([Kinds.Placed, Kinds.Completed, Kinds.Destroyed]);
            LogOf(peer).Where(entry => entry.Kind == Kinds.Moved).Select(entry => entry.Entities[0]).Should()
                .Contain(hauler);
        }
    }

    private static ValidationResult TryPlace(Peer peer, PlacementPreview preview)
    {
        _ = preview.PlacementArea.FirstOrDefault(tile => preview.MoveTo(tile.Position));
        return peer.LocalPlayer.ConfirmPlacement(preview);
    }

    private static int Distance(LowAgeCommon.Vector2Int a, LowAgeCommon.Vector2Int b)
        => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));

    [Fact]
    public void L9_AUnitTurningIntoAnother_ShouldBeOneEntry_NotADestructionAndAnAppearance()
    {
        var session = Logged(Scenario([Fighter], [Rider]).WithMap("0...1"));
        Play.Turn(session);
        var peerB = session.Peer(B);
        peerB.LocalPlayer.UseInstant((LowAgeCore.Instant)Play.Own(peerB, Rider).GetAbility(Alight)!).IsValid.Should()
            .BeTrue();
        Play.Turn(session);
        Play.Turn(session);
        Play.Turn(session);

        foreach (var peer in session.Peers)
        {
            LogOf(peer).Should().ContainSingle(entry => entry.Brief == "test-rider became Hoplite");
            LogOf(peer).Should().NotContain(entry => entry.Brief.StartsWith("test-rider destroyed")
                                                     || entry.Brief == "Hoplite appeared");
        }
    }

    [Fact]
    public void L11_AnEntityHurtingItself_ShouldBeLoggedAsTakingTheDamage()
    {
        var session = Logged(Scenario([Tram, Fighter]).WithMap("00..11"));

        Play.EndPlanningPhase(session);

        LogOf(session.Peer(A)).Where(entry => entry.Kind == Kinds.Damaged).Select(entry => entry.Brief).Distinct()
            .Should().Equal("test-tram took 3 damage");
    }

    [Fact]
    public void L12_ABehaviourGivenToSeveralByOneSource_ShouldBeOneEntry_NamingThemAll()
    {
        var session = Logged(Scenario([Dynamo, Mast, Kiln, Fighter], [Fighter]).WithMap(Fortifications.FortField));

        Play.Turn(session);

        var given = LogOf(session.Peer(A)).Where(entry => entry.Kind == Kinds.BehaviourApplied && entry.Turn == 2
            && entry.Details.Contains("Recharged")).ToList();
        given.Should().ContainSingle("one mast").Which.Brief.Should().EndWith(" and 3 others got Recharged");
        given[0].Details.Should().ContainAll("test-fighter", "Dynamo", "Mast", "Kiln").And.Contain("from Mast");
        given[0].IsNews.Should().BeFalse();
        LogOf(session.Peer(B)).Should().NotContain(entry => entry.Details.Contains("Recharged"), "B sees none of them");
    }

    [Fact]
    public void L10_AUnitManningAMachine_ShouldBeLoggedAsLeavingTheGame_ThroughItsAbility_NotAsDestroyed()
    {
        var session = Logged(Scenario([Rig, Mechanic], [Fighter]).WithMap("""
            ........
            .000....
            .000....
            .000....
            ....1...
            ........
            """));
        var peerA = session.Peer(A);
        var (mechanic, rig) = ((Unit)Play.Own(peerA, Mechanic), (Unit)Play.Own(peerA, Rig));
        Play.UntilInAction(session, mechanic);
        peerA.LocalPlayer.UseTarget((LowAgeCore.Target)mechanic.GetAbility(Man)!, null, rig).Message.Should()
            .BeNullOrEmpty();
        Play.EndTurnOf(session, mechanic);

        foreach (var peer in session.Peers)
        {
            var left = LogOf(peer).Should().ContainSingle(entry => entry.Kind == Kinds.Departed).Subject;
            left.Brief.Should().Be("test-mechanic left the game (Man)");
            left.Commanded.Should().Be(peer.Player.Equals(A));
            LogOf(peer).Should().NotContain(entry => entry.Kind == Kinds.Destroyed);
        }
    }

    [Fact]
    public void L13_AResignation_ShouldBeToldAsOne_ToBothPlayers()
    {
        var session = Logged(Scenario([Fighter]).WithMap("01"));

        session.Peer(A).LocalPlayer.Resign().IsValid.Should().BeTrue();
        session.Run();

        foreach (var peer in session.Peers)
        {
            LogOf(peer).Should().ContainSingle(entry => entry.Kind == Kinds.PlayerDefeated)
                .Which.Brief.Should().Be($"{A.Name} resigned");
            LogOf(peer).Where(entry => entry.IsNews).Should()
                .ContainSingle("what goes with a defeat isn't news of its own").Which.Kind.Should().Be(Kinds.PlayerDefeated);
            LogOf(peer).Should().Contain(entry => entry.Kind == Kinds.Destroyed);
        }
    }

    [Fact]
    public void L14_ADefeat_ShouldNotTellOfShortages()
    {
        var session = Logged(new ScenarioBuilder(RealContent.Blueprint)
            .WithPlayers(CoreTestData.Revelators, CoreTestData.Uee).WithSeed(1));

        session.Peer(A).LocalPlayer.Resign().IsValid.Should().BeTrue();
        session.Run();

        foreach (var peer in session.Peers)
            LogOf(peer).Should().NotContain(entry => entry.Kind == Kinds.ResourceNegative,
                "what the loser's buildings made room for is gone with the loser");
    }
}
