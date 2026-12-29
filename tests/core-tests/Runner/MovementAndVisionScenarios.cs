using FluentAssertions;
using LowAgeCommon;
using LowAgeCommon.Extensions;
using LowAgeRunner;
using LowAgeTests.Core;
using static LowAgeTests.Runner.GameplayTestBlueprint;
using static LowAgeTests.Runner.Fortifications;

namespace LowAgeTests.Runner;

using LowHighGroundConnector = MultipurposePathfinding.LowHighGroundConnector;
using Point = MultipurposePathfinding.Point;
using Passive = LowAgeCore.Passive;
using Research = LowAgeCore.Research;
using Structure = LowAgeCore.Structure;
using Target = LowAgeCore.Target;
using Unit = LowAgeCore.Unit;
using Doodad = LowAgeCore.Doodad;
using Tether = LowAgeCore.Tether;
using Passage = MultipurposePathfinding.Passage;
using EntityModificationFlag = LowAgeData.EntityModificationFlag;

/// <summary>
/// Scenario section F (testing.md, "Scenario sections and names") (movement, map, vision and high ground), on the gameplay test
/// blueprint. Grass costs 1 to enter, marsh 2, a diagonal step √2 times that; mountains can't be entered.
/// </summary>
public class MovementAndVisionScenarios
{
    private static Player A => CoreTestData.Revelators;
    private static Player B => CoreTestData.Uee;

    [Fact]
    public void F1_AMove_ShouldCostItsStepsTimesTerrain_LeaveTheRest_AndBeTheSameOnEveryPeer_UntilRestored()
    {
        var session = Scenario([Fighter]).WithMap("""
            0.~.....
            ........
            ........
            .......1
            """).Start();
        var fighter = Play.EntityOf<Unit>(session.Peer(A), A, Fighter);
        Play.UntilInAction(session, fighter);

        Move(session, fighter, new Vector2Int(1, 1)).IsValid.Should().BeTrue("a diagonal step");
        foreach (var peer in session.Peers)
        {
            var seen = Play.EntityOf<Unit>(peer, A, Fighter);
            seen.PrimaryPosition.Should().Be(new Vector2Int(1, 1), "every peer sees it arrive");
            seen.Movement.CurrentAmount.Should().BeApproximately(3 + MovementRules.SearchIncrement
                - MovementRules.DiagonalCost, 0.001f);
            seen.ActionEconomy.CanMove.Should().BeTrue("at least 1 movement is left");
        }

        Move(session, fighter, new Vector2Int(1, 0)).IsValid.Should().BeTrue("a straight step");
        foreach (var peer in session.Peers)
        {
            var seen = Play.EntityOf<Unit>(peer, A, Fighter);
            seen.Movement.CurrentAmount.Should().BeApproximately(2 + MovementRules.SearchIncrement
                - MovementRules.DiagonalCost, 0.001f);
            seen.ActionEconomy.CanMove.Should().BeTrue("still a little more than 1, with the search increment");
        }

        Move(session, fighter, new Vector2Int(0, 0)).IsValid.Should().BeTrue("another one");
        foreach (var peer in session.Peers)
            Play.EntityOf<Unit>(peer, A, Fighter).ActionEconomy.CanMove
                .Should().BeFalse("less than 1 movement is left");

        session.Peer(A).LocalPlayer.RequestMove(fighter, session.Peer(A).Game.Movement.GetMoveTargets(fighter)
            .FirstOrDefault() ?? AnyPoint(session.Peer(A), fighter)).IsValid.Should().BeFalse();

        Play.EndTurnOf(session, fighter);
        Play.UntilInAction(session, fighter);
        fighter.Movement.CurrentAmount.Should().Be(3 + MovementRules.SearchIncrement,
            "movement is restored the next action phase");
        Move(session, fighter, new Vector2Int(2, 0)).IsValid.Should().BeTrue("into the marsh");
        foreach (var peer in session.Peers)
            Play.EntityOf<Unit>(peer, A, Fighter).Movement.CurrentAmount.Should()
                .Be(MovementRules.SearchIncrement, "a step costs 1, the one into the marsh 2");
    }

    [Fact]
    public void F1_AProducedUnit_ShouldStartWithFullMovement()
    {
        var session = Scenario([Hall, Leader]).WithMap("""
            00......
            00......
            ........
            ........
            ......11
            ......11
            """).Start();
        var peerA = session.Peer(A);
        var preview = peerA.LocalPlayer.BeginPlacement(
            (LowAgeCore.Build)Play.EntityOf<Structure>(peerA, A, Hall).GetAbility(Train)!, Fighter);
        _ = preview.PlacementArea.FirstOrDefault(tile => preview.MoveTo(tile.Position));
        peerA.LocalPlayer.ConfirmPlacement(preview).IsValid.Should().BeTrue();

        Play.EndPlanningPhase(session);

        foreach (var peer in session.Peers)
        {
            var fighter = (Unit)peer.Game.Entities.GetById(preview.Entity.InstanceId)!;
            fighter.Movement.CurrentAmount.Should().Be(fighter.Movement.MaxAmount + MovementRules.SearchIncrement);
        }
    }

    [Fact]
    public void F2_MoveTargets_ShouldLeaveOutTilesWhereTheUnitDoesNotFit_AndRefuseMovesOutsideThem()
    {
        var session = Scenario([Brute, Fighter]).WithMap("""
            00......
            00......
            ........
            ........
            ......11
            ......11
            """).Start();
        var peerA = session.Peer(A);
        var brute = Play.EntityOf<Unit>(peerA, A, Brute);
        Play.UntilInAction(session, brute);

        var occupied = peerA.Game.Entities.All
            .Where(entity => entity.Equals(brute) is false)
            .SelectMany(entity => entity.OccupyingPositions)
            .ToHashSet();
        var targets = peerA.Game.Movement.GetMoveTargets(brute);
        targets.Should().NotBeEmpty();
        targets.Should().OnlyContain(point => !Footprint(point.Position, 2).Any(occupied.Contains),
            "a size 2 unit needs all four tiles free");

        var far = AnyPoint(peerA, brute, new Vector2Int(7, 0));
        targets.Should().NotContain(point => point.Id == far.Id);
        peerA.LocalPlayer.RequestMove(brute, far).Message
            .Should().Be("The target tile is outside of the available movement range.");
    }

    [Fact]
    public void F3_AUnit_ShouldPassThroughAllies_ButNotThroughEnemies()
    {
        var session = Scenario([Builder, Builder]).WithMap("""
            ^^^^^^^^^
            00.11....
            ^^^^^^^^^
            """).Start();
        var peerA = session.Peer(A);
        var back = UnitAt(peerA, new Vector2Int(0, 1));
        var front = UnitAt(peerA, new Vector2Int(1, 1));

        var backTargets = Positions(peerA.Game.Movement.GetAvailableMoves(back));
        backTargets.Should().Contain(new Vector2Int(2, 1), "it passes through its ally");
        Positions(peerA.Game.Movement.GetMoveTargets(back)).Should().NotContain(new Vector2Int(1, 1),
            "it can't stand on its ally");

        Positions(peerA.Game.Movement.GetAvailableMoves(front)).Should()
            .NotContain(new[] { new Vector2Int(5, 1), new Vector2Int(6, 1) }, "enemies block the corridor");
    }

    [Fact]
    public void F3_PassingThroughAnAlly_ShouldCostTheTileItStandsOn_ForEveryTeam()
    {
        var session = Scenario([Builder, Builder]).WithMap("""
            ^^^^^^^^^
            00.....11
            ^^^^^^^^^
            """).Start();

        foreach (var (player, from, to) in new[]
                 {
                     (A, new Vector2Int(0, 1), new Vector2Int(2, 1)), (B, new Vector2Int(8, 1), new Vector2Int(6, 1))
                 })
        {
            var builder = UnitAt(session.Peer(player), from);
            Play.UntilInAction(session, builder);
            var before = builder.Movement.CurrentAmount;

            Move(session, builder, to).IsValid.Should().BeTrue();

            foreach (var peer in session.Peers)
                ((Unit)peer.Game.Entities.GetById(builder.InstanceId)!).Movement.CurrentAmount.Should()
                    .Be(before - 2, $"player {player.StableId}'s builder moved two tiles");
            Play.EndTurnOf(session, builder);
        }
    }

    [Fact]
    public void F4_F5_AUnit_ShouldClimbItsTowerByThePath_TheEnemyNot_AndFallWhenTheTowerIsDestroyed()
    {
        // Start areas away from the map's edges: the tower's path must not face the edge
        var session = Scenario([Tower, Fighter]).WithMap("""
            .........
            .000.....
            .000.....
            .000.111.
            .....111.
            .....111.
            .........
            """).Start();
        var peerA = session.Peer(A);
        var fighter = Play.EntityOf<Unit>(peerA, A, Fighter);
        var tower = Play.EntityOf<Structure>(peerA, A, Tower);

        for (var turn = 0; turn < 3 && fighter.IsPointOnHighGround is false; turn++)
        {
            Play.UntilInAction(session, fighter);
            var highGround = peerA.Game.Movement.GetMoveTargets(fighter).Where(point => point.IsHighGround).ToList();
            var target = highGround.FirstOrDefault()
                         ?? peerA.Game.Movement.GetMoveTargets(fighter)
                             .MinBy(point => Distance(point.Position, tower.PrimaryPosition))!;
            peerA.LocalPlayer.RequestMove(fighter, target).IsValid.Should().BeTrue();
            session.Run();
            Play.EndTurnOf(session, fighter);
        }

        foreach (var peer in session.Peers)
            Play.EntityOf<Unit>(peer, A, Fighter).IsPointOnHighGround.Should().BeTrue("it climbed its tower by the path");

        var peerB = session.Peer(B);
        var enemy = Play.EntityOf<Unit>(peerB, B, Fighter);
        var towerTiles = tower.OccupyingPositions.ToHashSet();
        peerB.Game.Movement.GetReach(enemy)
            .Should().NotContain(point => point.IsHighGround && towerTiles.Contains(point.Position),
                "the path closes for enemies");

        var smite = (Target)Play.Own(peerB, Fighter).GetAbility(Smite)!;
        Play.PlayActionPhase(session);
        peerB.LocalPlayer.UseTarget(smite, null, peerB.Game.Entities.GetById(tower.InstanceId)).Message
            .Should().BeNullOrEmpty();
        Play.EndPlanningPhase(session);

        foreach (var peer in session.Peers)
        {
            peer.Game.Entities.GetById(tower.InstanceId).Should().BeNull();
            var fallen = Play.EntityOf<Unit>(peer, A, Fighter);
            fallen.IsPointOnHighGround.Should().BeFalse("it fell");
            fallen.Stats.Health!.CurrentAmount.Should().Be(5, "half its maximum health as pure damage");
            var standOn = peer.Game.Map!.Grid.GetTile(fallen.PrimaryPosition, false)!;
            standOn.GetOccupants().Should().Contain(fallen);
        }
    }

    [Fact]
    public void F10_AClimber_ShouldClimbDownWhereNoPathLeads_AtItsExtraCost_AndMeleeDown_OnceItsPlayerHasTheResearch()
    {
        var session = Scenario([Tower, Scout, GameplayTestBlueprint.Core]).WithMap("""
            ................
            ................
            ...00000........
            ...00000........
            ...00000........
            ...00000........
            ...00000........
            ................
            ................
            ................
            ...........111..
            ...........111..
            ................
            """).Start();
        var peerA = session.Peer(A);
        var scout = Play.EntityOf<Unit>(peerA, A, Scout);
        var tower = Play.EntityOf<Structure>(peerA, A, Tower);
        var heights = ClimbOntoTheHeights(session, scout, tower);
        var pathfinding = peerA.Game.Map!.Pathfinding;
        var below = peerA.Game.Map.Grid.GetTile(heights.Position + DirectionDown(peerA, heights, tower), false)!;
        var belowPoint = below.Point;

        pathfinding.GetStepWeight(heights, belowPoint, LowHighGroundConnector.Default, A.Team, 1).Should()
            .Be(float.PositiveInfinity, "a unit without climbing can't step down there");
        pathfinding.GetStepWeight(heights, belowPoint, scout.Climbing, A.Team, 1).Should()
            .Be(float.PositiveInfinity, "the scout can't climb yet (it would have to walk around by the path)");
        scout.GetAttackTargetTiles(AttackType.Melee, peerA.Game.Map).Should().NotContain(below);

        var study = (Research)Play.Own(peerA, GameplayTestBlueprint.Core).GetAbility(Study)!;
        peerA.LocalPlayer.Research(study, Rope).IsValid.Should().BeTrue();
        for (var turn = 0; turn < 5 && peerA.Game.Research.GetResearchByPlayer(A).Contains(Rope) is false; turn++)
            Play.Turn(session);

        foreach (var peer in session.Peers)
        {
            var scoutSeen = Play.EntityOf<Unit>(peer, A, Scout);
            scoutSeen.Behaviours.Should().ContainSingle(behaviour => behaviour.Blueprint.Id.Equals(Grappling),
                "it was born before the research, which gave it the passive's buff");
            scoutSeen.Climbing.Should().Be(new LowHighGroundConnector(int.MaxValue, 1));
        }

        Play.UntilInAction(session, scout);
        var diagonal = peerA.Game.Map.Grid.GetTile(heights.Position + DirectionDown(peerA, heights, tower) 
            + Sideways(DirectionDown(peerA, heights, tower)), false)!;
        pathfinding.GetStepWeight(heights, diagonal.Point, scout.Climbing, A.Team, 1).Should()
            .BeApproximately(2 * MovementRules.DiagonalCost, 0.0001f, "+1 times the diagonal's length");
        scout.GetAttackTargetTiles(AttackType.Melee, peerA.Game.Map).Should().Contain(below, "it can melee down");
        var target = peerA.Game.Movement.GetMoveTargets(scout).Single(point => point.Id == belowPoint.Id);
        peerA.LocalPlayer.RequestMove(scout, target).IsValid.Should().BeTrue();
        session.Run();

        foreach (var peer in session.Peers)
        {
            var moved = Play.EntityOf<Unit>(peer, A, Scout);
            moved.PrimaryPosition.Should().Be(below.Position);
            moved.IsPointOnHighGround.Should().BeFalse();
            moved.Movement.CurrentAmount.Should().BeApproximately(
                moved.Movement.MaxAmount + MovementRules.SearchIncrement - 2, 0.0001f,
                "a step down costs its tile's 1 plus 1 for climbing");
        }
    }

    /// <summary>
    /// The unit walks onto its tower by the path, then onto the heights next to it: a high ground point no path
    /// connects to the low ground.
    /// </summary>
    private static Point ClimbOntoTheHeights(LowAgeRunner.Session session, Unit unit, Structure tower)
    {
        var peer = session.Peer(unit.Player);
        var towerTiles = tower.OccupyingPositions.ToHashSet();
        for (var turn = 0; turn < 5; turn++)
        {
            Play.UntilInAction(session, unit);
            var targets = peer.Game.Movement.GetMoveTargets(unit)
                .Where(point => point.Position.Equals(unit.PrimaryPosition) is false)
                .ToList();
            var next = targets.FirstOrDefault(point => point.IsHighGround && point.ConnectedToLowGround is false
                                                       && towerTiles.Contains(point.Position))
                       ?? targets.FirstOrDefault(point => point.IsHighGround && unit.IsPointOnHighGround is false)
                       ?? targets.Where(point => point.IsLowGround)
                           .MinBy(point => Distance(point.Position, tower.PrimaryPosition))!;
            peer.LocalPlayer.RequestMove(unit, next).Message.Should().BeNullOrEmpty();
            session.Run();
            Play.EndTurnOf(session, unit);
            if (next.IsHighGround && next.ConnectedToLowGround is false)
                return next;
        }

        throw new InvalidOperationException("The unit didn't get onto its tower's heights.");
    }

    /// <summary>
    /// A straight step from the heights point to a low ground tile outside the tower, on the map.
    /// </summary>
    private static Vector2Int DirectionDown(Peer peer, Point heights, Structure tower)
    {
        var towerTiles = tower.OccupyingPositions.ToHashSet();
        return new[] { Vector2Int.Up, Vector2Int.Down, Vector2Int.Left, Vector2Int.Right }
            .First(direction => towerTiles.Contains(heights.Position + direction) is false
                                && peer.Game.Map!.Grid.GetTile(heights.Position + direction, false) is not null);
    }

    private static Vector2Int Sideways(Vector2Int direction) => new(direction.Y, direction.X);

    [Fact]
    public void F6_EachPlayer_ShouldSeeAroundTheirOwnEntities_EnemiesAppearAndHide_AndSeenStructuresStayShown()
    {
        var session = Scenario([Fighter, Marker])
            .WithOptions(new GameOptions(UseLineOfSight: true))
            .WithMap("""
                00................
                ..................
                ..................
                ................11
                """).Start();
        var peerA = session.Peer(A);
        var fighterA = Play.EntityOf<Unit>(peerA, A, Fighter);
        Play.EndPlanningPhase(session); // vision is seen anew when the action phase starts

        foreach (var peer in session.Peers)
        {
            var game = peer.Game;
            game.Map!.Grid.GetTile(new Vector2Int(1, 1), false)!.IsVisibleTo(A).Should().BeTrue("next to A's units");
            game.Map.Grid.GetTile(new Vector2Int(1, 1), false)!.IsVisibleTo(B).Should().BeFalse("far from B's");
            game.Vision.IsVisibleTo(Play.EntityOf<Unit>(peer, B, Fighter), A).Should().BeFalse("out of A's vision");
        }

        // A's fighter walks toward B until B's fighter is within its vision (6)
        var fighterBSeenFromA = Play.EntityOf<Unit>(peerA, B, Fighter);
        for (var turn = 0; turn < 6 && Distance(fighterA.PrimaryPosition, fighterBSeenFromA.PrimaryPosition) > 5;
             turn++)
        {
            Play.UntilInAction(session, fighterA);
            var towardB = peerA.Game.Movement.GetMoveTargets(fighterA)
                .MinBy(point => Distance(point.Position, fighterBSeenFromA.PrimaryPosition))!;
            peerA.LocalPlayer.RequestMove(fighterA, towardB).IsValid.Should().BeTrue();
            session.Run();
            Play.EndTurnOf(session, fighterA);
        }

        foreach (var peer in session.Peers)
        {
            peer.Game.Vision.IsVisibleTo(Play.EntityOf<Unit>(peer, B, Fighter), A)
                .Should().BeTrue("A's fighter came close enough");
            peer.Game.Vision.IsVisibleTo(Play.EntityOf<Structure>(peer, B, Marker), A).Should().BeTrue();
        }

        // B's fighter walks away and A's fighter back: the fighter hides, the seen marker stays shown
        var peerB = session.Peer(B);
        var fighterB = Play.EntityOf<Unit>(peerB, B, Fighter);
        for (var turn = 0; turn < 2; turn++)
        {
            Play.UntilInAction(session, fighterA);
            peerA.LocalPlayer.RequestMove(fighterA, peerA.Game.Movement.GetMoveTargets(fighterA)
                .MinBy(point => point.Position.X)!).IsValid.Should().BeTrue();
            session.Run();
            Play.EndTurnOf(session, fighterA);
        }

        foreach (var peer in session.Peers)
        {
            peer.Game.Vision.IsVisibleTo(Play.EntityOf<Unit>(peer, B, Fighter), A).Should().BeFalse("it hid again");
            peer.Game.Vision.IsVisibleTo(Play.EntityOf<Structure>(peer, B, Marker), A)
                .Should().BeTrue("a seen structure stays shown");
        }

        _ = fighterB;
    }

    /// <summary>Each faction's mound and archer; A's archer near B's mound.</summary>
    private const string MoundField = """
        ..............
        ..............
        ..0000........
        ..0000........
        ..0000.1111...
        .......1111...
        .......1111...
        ..............
        ..............
        ..............
        """;

    /// <summary>The unit walks onto the high ground of the other player's mound (over its turns' actions).</summary>
    private static void ClimbEnemyMound(Session session, Unit unit)
    {
        var peer = session.Peer(unit.Player);
        var mound = peer.Game.Entities.All.OfType<Structure>()
            .Single(structure => structure.Blueprint.Id.Equals(Mound) && structure.Player.Equals(unit.Player) is false);
        var moundTiles = mound.OccupyingPositions.ToHashSet();
        for (var turn = 0; turn < 6 && (unit.IsPointOnHighGround && moundTiles.Contains(unit.PrimaryPosition)) is false; turn++)
        {
            Play.UntilInAction(session, unit);
            var targets = peer.Game.Movement.GetMoveTargets(unit).ToList();
            var target = targets.FirstOrDefault(point => point.IsHighGround && moundTiles.Contains(point.Position))
                         ?? targets.MinBy(point => Distance(point.Position, mound.PrimaryPosition + Vector2Int.One))!;
            peer.LocalPlayer.RequestMove(unit, target).Message.Should().BeNullOrEmpty();
            session.Run();
            Play.EndTurnOf(session, unit);
        }

        unit.IsPointOnHighGround.Should().BeTrue("it climbed the enemy's mound");
    }

    private static bool IsElevated(Unit unit) => unit.Behaviours.Any(behaviour => behaviour.Blueprint.Id.Equals(Elevated));

    [Fact]
    public void F30_AUnitOnHighGround_ShouldGainItsBonus_OfAnyPlayersHighGround_AndLoseItWhenItStepsDown()
    {
        var session = Scenario([Mound, Archer]).WithMap(MoundField).Start();
        var peerA = session.Peer(A);
        var archer = Play.EntityOf<Unit>(peerA, A, Archer);
        archer.Stats.RangedAttack!.MaximumDistance.Should().Be(4);
        var vision = archer.Stats.Vision!.MaxAmount;

        ClimbEnemyMound(session, archer);
        foreach (var peer in session.Peers)
        {
            var seen = Play.EntityOf<Unit>(peer, A, Archer);
            IsElevated(seen).Should().BeTrue("on the enemy's high ground: it acts on every player's units");
            seen.Stats.RangedAttack!.MaximumDistance.Should().Be(5, "+1 ranged distance");
            seen.Stats.Vision!.MaxAmount.Should().Be(vision + 1, "+1 vision");
        }

        var save = LowAgeCore.Save.Of(peerA.Game, SaveReplay.Serializer.Serialize, "test", DateTimeOffset.UtcNow);
        var continued = Scenario([Mound, Archer]).WithMap(MoundField).Continuing(save).Start();
        var continuedArcher = Play.EntityOf<Unit>(continued.Peer(A), A, Archer);
        IsElevated(continuedArcher).Should().BeTrue("in a continued game too");

        Play.UntilInAction(continued, continuedArcher);
        var down = continued.Peer(A).Game.Movement.GetMoveTargets(continuedArcher)
            .First(point => point.IsLowGround);
        continued.Peer(A).LocalPlayer.RequestMove(continuedArcher, down).Message.Should().BeNullOrEmpty();
        continued.Run();
        foreach (var peer in continued.Peers)
        {
            var seen = Play.EntityOf<Unit>(peer, A, Archer);
            IsElevated(seen).Should().BeFalse("it stepped down");
            seen.Stats.RangedAttack!.MaximumDistance.Should().Be(4);
            seen.Stats.Vision!.MaxAmount.Should().Be(vision);
        }
    }

    [Fact]
    public void F30_AUnitOnHighGround_ShouldLoseItsBonus_WhenTheHighGroundIsDestroyedUnderIt()
    {
        var session = Scenario([Mound, Archer, Fighter]).WithMap(MoundField).Start();
        var peerA = session.Peer(A);
        var peerB = session.Peer(B);
        var archer = Play.EntityOf<Unit>(peerA, A, Archer);
        ClimbEnemyMound(session, archer);
        Play.PlayActionPhase(session);
        IsElevated(archer).Should().BeTrue();

        peerB.LocalPlayer.UseTarget((Target)Play.Own(peerB, Fighter).GetAbility(Smite)!, null,
            Play.Own(peerB, Mound)).IsValid.Should().BeTrue("B smites its own mound");
        Play.EndPlanningPhase(session);
        foreach (var peer in session.Peers)
        {
            peer.Game.Entities.All.Should().NotContain(entity => entity.Blueprint.Id.Equals(Mound)
                                                                 && entity.Player.Equals(B), "smitten");
            var seen = Play.EntityOf<Unit>(peer, A, Archer);
            seen.IsPointOnHighGround.Should().BeFalse("dropped");
            IsElevated(seen).Should().BeFalse("no high ground under it");
            seen.Stats.RangedAttack!.MaximumDistance.Should().Be(4);
        }
    }

    private static ScenarioBuilder FortScenario() => Scenario([Yard, Archer, Fighter], [Fighter]).WithMap(FortField);

    //   0123456789
    // 3 ..........
    // 4 ...ssRR...    steps s up to two ramparts R, turned steps down from the second
    // 5 ......s...
    // 6 ......s...
    // 7 ......*...
    [Fact]
    public void F32_AUnit_ShouldClimbStepsOntoARampart_WalkAlongRamparts_WithOneHighGroundBuff_AndGoDownTurnedSteps()
    {
        var session = FortScenario().Start();
        var peerA = session.Peer(A);
        RaiseSteps(peerA, new Vector2Int(3, 4), new Vector2Int(4, 4));
        RaiseOn(peerA, Rampart, new Vector2Int(5, 4));
        RaiseOn(peerA, Rampart, new Vector2Int(6, 4));
        RaiseSteps(peerA, new Vector2Int(6, 6), new Vector2Int(6, 5));
        Play.EndPlanningPhase(session);
        var archer = Play.EntityOf<Unit>(peerA, A, Archer);
        var vision = archer.Stats.Vision!.MaxAmount;

        WalkTo(session, archer, new(5, 4), highGround: true);
        foreach (var peer in session.Peers)
        {
            var seen = Play.EntityOf<Unit>(peer, A, Archer);
            CountOf(seen, BehaviourId.Shared.HighGroundBuff).Should().Be(1, "on the rampart, up the steps");
            seen.Stats.RangedAttack!.MaximumDistance.Should().Be(5, "+1 ranged distance");
            seen.Stats.Vision!.MaxAmount.Should().Be(vision + 1, "+1 vision");
        }

        WalkTo(session, archer, new(6, 4), highGround: true);
        foreach (var peer in session.Peers)
        {
            var seen = Play.EntityOf<Unit>(peer, A, Archer);
            CountOf(seen, BehaviourId.Shared.HighGroundBuff).Should().Be(1, "from one rampart onto the next");
            seen.Stats.RangedAttack!.MaximumDistance.Should().Be(5);
            seen.Stats.Vision!.MaxAmount.Should().Be(vision + 1);
        }

        var save = LowAgeCore.Save.Of(peerA.Game, SaveReplay.Serializer.Serialize, "test", DateTimeOffset.UtcNow);
        var continued = FortScenario().Continuing(save).Start();
        var continuedArcher = Play.EntityOf<Unit>(continued.Peer(A), A, Archer);
        CountOf(continuedArcher, BehaviourId.Shared.HighGroundBuff).Should().Be(1, "in a continued game too");
        continuedArcher.Stats.RangedAttack!.MaximumDistance.Should().Be(5);

        WalkTo(continued, continuedArcher, new(6, 7), highGround: false);
        foreach (var peer in continued.Peers)
        {
            var seen = Play.EntityOf<Unit>(peer, A, Archer);
            CountOf(seen, BehaviourId.Shared.HighGroundBuff).Should().Be(0, "down the turned steps");
            seen.Stats.RangedAttack!.MaximumDistance.Should().Be(4);
            seen.Stats.Vision!.MaxAmount.Should().Be(vision);
        }
    }

    //   0123456789
    // 4 ...ssBB...    steps s up to two belfries B
    [Fact]
    public void F33_OnABelfry_ARangedUnit_ShouldSeeTwoFarther_AndShootATileFartherForOneMore_AMeleeUnitSeeTwoFarther_UntilTheyLeave()
    {
        var session = FortScenario().Start();
        var peerA = session.Peer(A);
        RaiseSteps(peerA, new Vector2Int(3, 4), new Vector2Int(4, 4));
        RaiseOn(peerA, Belfry, new Vector2Int(5, 4));
        RaiseOn(peerA, Belfry, new Vector2Int(6, 4));
        Play.EndPlanningPhase(session);
        var archer = Play.EntityOf<Unit>(peerA, A, Archer);
        var fighter = Play.EntityOf<Unit>(peerA, A, Fighter);
        var archerVision = archer.Stats.Vision!.MaxAmount;
        var fighterVision = fighter.Stats.Vision!.MaxAmount;
        archer.Stats.RangedAttack!.MaxAmount.Should().Be(2);

        WalkTo(session, archer, new(5, 4), highGround: true);
        WalkTo(session, archer, new(6, 4), highGround: true);
        WalkTo(session, fighter, new(5, 4), highGround: true);
        foreach (var peer in session.Peers)
        {
            var seenArcher = Play.EntityOf<Unit>(peer, A, Archer);
            CountOf(seenArcher, Overlooking).Should().Be(1, "one buff, from one belfry onto the next");
            CountOf(seenArcher, BehaviourId.Shared.HighGroundBuff).Should().Be(0, "the belfry's own buff instead");
            seenArcher.Stats.Vision!.MaxAmount.Should().Be(archerVision + 2);
            seenArcher.Stats.RangedAttack!.MaximumDistance.Should().Be(5);
            seenArcher.Stats.RangedAttack.MaxAmount.Should().Be(3);

            var seenFighter = Play.EntityOf<Unit>(peer, A, Fighter);
            CountOf(seenFighter, Overlooking).Should().Be(1, "every unit on top");
            seenFighter.Stats.Vision!.MaxAmount.Should().Be(fighterVision + 2, "a melee unit gets the vision");
            seenFighter.Stats.RangedAttack.Should().BeNull();
        }

        WalkTo(session, fighter, new(4, 4), highGround: true);
        foreach (var peer in session.Peers)
        {
            var seenFighter = Play.EntityOf<Unit>(peer, A, Fighter);
            CountOf(seenFighter, Overlooking).Should().Be(0, "down on the steps");
            seenFighter.Stats.Vision!.MaxAmount.Should().Be(fighterVision);
        }
    }

    //   0123456789
    // 3 .....KK...
    // 4 ...ssKK...    steps s up to a keep K
    [Fact]
    public void F34_OnAKeep_EveryUnit_ShouldGainRangedArmourVisionAndDistance_UntilItLeaves()
    {
        var session = Scenario([Yard, Archer, Hoplite], [Fighter]).WithMap(FortField).Start();
        var peerA = session.Peer(A);
        RaiseSteps(peerA, new Vector2Int(3, 4), new Vector2Int(4, 4));
        RaiseOn(peerA, Keep, new Vector2Int(5, 3), new Vector2Int(6, 3), new Vector2Int(5, 4), new Vector2Int(6, 4));
        Play.EndPlanningPhase(session);
        var archer = Play.EntityOf<Unit>(peerA, A, Archer);
        var hoplite = Play.EntityOf<Unit>(peerA, A, Hoplite);
        var archerVision = archer.Stats.Vision!.MaxAmount;
        var hopliteVision = hoplite.Stats.Vision!.MaxAmount;
        RangedArmourOf(hoplite).Should().Be(1);

        WalkTo(session, archer, new(6, 3), highGround: true);
        WalkTo(session, hoplite, new(5, 3), highGround: true);
        foreach (var peer in session.Peers)
        {
            var seenArcher = Play.EntityOf<Unit>(peer, A, Archer);
            CountOf(seenArcher, Garrisoned).Should().Be(1);
            CountOf(seenArcher, BehaviourId.Shared.HighGroundBuff).Should().Be(0, "the keep's own buff instead");
            seenArcher.Stats.Vision!.MaxAmount.Should().Be(archerVision + 1);
            seenArcher.Stats.RangedAttack!.MaximumDistance.Should().Be(5);
            seenArcher.Stats.RangedAttack.MaxAmount.Should().Be(2, "no extra damage");

            var seenHoplite = Play.EntityOf<Unit>(peer, A, Hoplite);
            CountOf(seenHoplite, Garrisoned).Should().Be(1, "every unit on top");
            RangedArmourOf(seenHoplite).Should().Be(2, "+1 ranged armour");
            seenHoplite.Stats.Vision!.MaxAmount.Should().Be(hopliteVision + 1);
        }

        WalkTo(session, archer, new(4, 4), highGround: true);
        foreach (var peer in session.Peers)
        {
            var seen = Play.EntityOf<Unit>(peer, A, Archer);
            CountOf(seen, Garrisoned).Should().Be(0, "down on the steps");
            seen.Stats.Vision!.MaxAmount.Should().Be(archerVision);
            seen.Stats.RangedAttack!.MaximumDistance.Should().Be(4);
        }
    }

    private static int RangedArmourOf(Unit unit)
        => unit.Stats.Combat.Single(stat => stat.StatType.Equals(StatType.RangedArmour)).MaxAmount;

    //   0123456789
    // 4 ...ssRB...    steps s up to a rampart R and a belfry B, each smitten under the unit on it
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void F35_ADestroyedRampartOrBelfry_ShouldDropItsUnit_WithFallDamage_ItsBuffGone(bool rampart)
    {
        var session = FortScenario().Start();
        var peerA = session.Peer(A);
        RaiseSteps(peerA, new Vector2Int(3, 4), new Vector2Int(4, 4));
        RaiseOn(peerA, Rampart, new Vector2Int(5, 4));
        RaiseOn(peerA, Belfry, new Vector2Int(6, 4));
        Play.EndPlanningPhase(session);
        var archer = Play.EntityOf<Unit>(peerA, A, Archer);
        var at = new Vector2Int(rampart ? 5 : 6, 4);
        WalkTo(session, archer, new(5, 4), highGround: true);
        WalkTo(session, archer, at, highGround: true);
        var buff = rampart ? BehaviourId.Shared.HighGroundBuff : Overlooking;
        CountOf(archer, buff).Should().Be(1);
        var under = peerA.Game.Entities.All.OfType<Structure>().Single(structure => structure.PrimaryPosition.Equals(at));

        Play.PlayActionPhase(session);
        peerA.LocalPlayer.UseTarget((Target)Play.Own(peerA, Fighter).GetAbility(Smite)!, null, under)
            .Message.Should().BeNullOrEmpty("A smites its own structure");
        Play.EndPlanningPhase(session);

        foreach (var peer in session.Peers)
        {
            peer.Game.Entities.GetById(under.InstanceId).Should().BeNull("smitten");
            var fallen = Play.EntityOf<Unit>(peer, A, Archer);
            fallen.IsPointOnHighGround.Should().BeFalse("it fell");
            fallen.PrimaryPosition.Should().Be(at);
            fallen.Stats.Health!.CurrentAmount.Should().Be(3, "half its maximum health as pure damage");
            CountOf(fallen, buff).Should().Be(0, "no high ground under it");
            fallen.Stats.RangedAttack!.MaximumDistance.Should().Be(4);
        }
    }

    private static ScenarioBuilder TuskerFortScenario() => Scenario([Yard, Tusker, Fighter, Fighter], [Fighter])
        .WithMap(FortField);

    /// <summary>A's fighters smite these structures of A's in this planning phase, one each.</summary>
    private static void SmiteOwn(Session session, params Vector2Int[] at)
    {
        var peerA = session.Peer(A);
        var fighters = peerA.Game.Entities.All.OfType<Unit>()
            .Where(unit => unit.Player.Equals(A) && unit.Blueprint.Id.Equals(Fighter)).ToList();
        foreach (var (position, fighter) in at.Zip(fighters))
        {
            var structure = peerA.Game.Entities.All.OfType<Structure>()
                .Single(each => each.OccupyingPositions.Contains(position));
            peerA.LocalPlayer.UseTarget((Target)fighter.GetAbility(Smite)!, null, structure)
                .Message.Should().BeNullOrEmpty("A smites its own structure");
        }
    }

    //   0123456789
    // 4 ...ssTT...    steps s up to four ramparts in a square, a 2×2 tusker T on them: the two under its point's column
    // 5 ...ssTT...    smitten, it stays up, unhurt, with its high ground buff; the other two, it falls, hurt once
    [Fact]
    public void F36_ALargerUnitOnHighGrounds_ShouldStayUpWhileOneIsLeft_KeepingItsBuff_AndFallOnceWhenTheLastGoes()
    {
        var session = TuskerFortScenario().Start();
        var peerA = session.Peer(A);
        RaiseSteps(peerA, new Vector2Int(3, 4), new Vector2Int(4, 4));
        RaiseSteps(peerA, new Vector2Int(3, 5), new Vector2Int(4, 5));
        foreach (var rampart in new Vector2Int[] { new(5, 4), new(6, 4), new(5, 5), new(6, 5) })
            RaiseOn(peerA, Rampart, rampart);
        Play.EndPlanningPhase(session);
        var tusker = Play.EntityOf<Unit>(peerA, A, Tusker);
        var health = tusker.Stats.Health!.CurrentAmount;
        WalkTo(session, tusker, new Vector2Int(5, 4), highGround: true);
        CountOf(tusker, BehaviourId.Shared.HighGroundBuff).Should().Be(1);

        Play.PlayActionPhase(session);
        SmiteOwn(session, new Vector2Int(5, 4), new Vector2Int(5, 5));
        Play.EndPlanningPhase(session);
        foreach (var peer in session.Peers)
        {
            var seen = Play.EntityOf<Unit>(peer, A, Tusker);
            seen.IsOnHighGround.Should().BeTrue("two ramparts are still under it");
            seen.IsPointOnHighGround.Should().BeFalse("its point is on the low ground where its rampart was");
            seen.PrimaryPosition.Should().Be(new Vector2Int(5, 4));
            seen.Stats.Health!.CurrentAmount.Should().Be(health, "it didn't fall");
            CountOf(seen, BehaviourId.Shared.HighGroundBuff).Should().Be(1, "the ramparts left still give it");
        }

        var save = LowAgeCore.Save.Of(peerA.Game, SaveReplay.Serializer.Serialize, "test", DateTimeOffset.UtcNow);
        var continued = TuskerFortScenario().Continuing(save).Start();
        var continuedTusker = Play.EntityOf<Unit>(continued.Peer(A), A, Tusker);
        continuedTusker.IsOnHighGround.Should().BeTrue("in a continued game too");
        continuedTusker.IsPointOnHighGround.Should().BeFalse();
        CountOf(continuedTusker, BehaviourId.Shared.HighGroundBuff).Should().Be(1);

        Play.PlayActionPhase(continued);
        SmiteOwn(continued, new Vector2Int(6, 4), new Vector2Int(6, 5));
        Play.EndPlanningPhase(continued);
        foreach (var peer in continued.Peers)
        {
            var fallen = Play.EntityOf<Unit>(peer, A, Tusker);
            fallen.IsOnHighGround.Should().BeFalse("its last rampart went");
            fallen.Stats.Health!.CurrentAmount.Should().Be(health / 2, "half its maximum health, once");
            CountOf(fallen, BehaviourId.Shared.HighGroundBuff).Should().Be(0);
        }
    }

    //   0123456789
    // 4 ....s.....    a 2×2 tusker T on the low ground, its corner on the lower step of turned steps s: on high
    // 5 ...Ts.....    ground; the steps smitten, it falls, hurt
    // 6 ...TT.....
    [Fact]
    public void F37_ALargerUnitPartlyOnSteps_ShouldBeOnHighGround_AndFallWhenTheyGo()
    {
        var session = TuskerFortScenario().Start();
        var peerA = session.Peer(A);
        RaiseSteps(peerA, new Vector2Int(4, 5), new Vector2Int(4, 4));
        Play.EndPlanningPhase(session);
        var tusker = Play.EntityOf<Unit>(peerA, A, Tusker);
        var health = tusker.Stats.Health!.CurrentAmount;
        WalkTo(session, tusker, new Vector2Int(3, 5), highGround: false);
        foreach (var peer in session.Peers)
        {
            var seen = Play.EntityOf<Unit>(peer, A, Tusker);
            seen.IsPointOnHighGround.Should().BeFalse();
            seen.IsOnHighGround.Should().BeTrue("its corner is on the step");
        }

        Play.PlayActionPhase(session);
        SmiteOwn(session, new Vector2Int(4, 4));
        Play.EndPlanningPhase(session);
        foreach (var peer in session.Peers)
        {
            var fallen = Play.EntityOf<Unit>(peer, A, Tusker);
            fallen.IsOnHighGround.Should().BeFalse();
            fallen.Stats.Health!.CurrentAmount.Should().Be(health / 2, "it fell off the steps");
        }
    }

    //   0123456789
    // 4 ...ssTT...    steps s up to four ramparts in a square, a 2×2 tusker T on them; the rampart at its bottom-left
    // 5 ...ssHT...    corner smitten (H): it stays up, but every step it could take covers that hole beside a rampart
    //                 (high ground without a path down to it) or the low ground beside one, so it can't move
    [Fact]
    public void F38_ALargerUnitLeftOverAHoleWithNoCleanFitNextToIt_ShouldNotBeAbleToMove()
    {
        var session = TuskerFortScenario().Start();
        var peerA = session.Peer(A);
        RaiseSteps(peerA, new Vector2Int(3, 4), new Vector2Int(4, 4));
        RaiseSteps(peerA, new Vector2Int(3, 5), new Vector2Int(4, 5));
        foreach (var rampart in new Vector2Int[] { new(5, 4), new(6, 4), new(5, 5), new(6, 5) })
            RaiseOn(peerA, Rampart, rampart);
        Play.EndPlanningPhase(session);
        var tusker = Play.EntityOf<Unit>(peerA, A, Tusker);
        WalkTo(session, tusker, new Vector2Int(5, 4), highGround: true);

        Play.PlayActionPhase(session);
        SmiteOwn(session, new Vector2Int(5, 5));
        Play.EndPlanningPhase(session);

        foreach (var peer in session.Peers)
        {
            var stuck = Play.EntityOf<Unit>(peer, A, Tusker);
            stuck.IsOnHighGround.Should().BeTrue("three ramparts are still under it");
            stuck.PrimaryPosition.Should().Be(new Vector2Int(5, 4));
            peer.Game.Movement.GetReach(stuck).Should().OnlyContain(point => point.Position.Equals(stuck.PrimaryPosition),
                "no step leaves it where it fits");
        }

        Play.UntilInAction(session, tusker);
        peerA.Game.Movement.GetMoveTargets(tusker)
            .Should().OnlyContain(point => point.Position.Equals(tusker.PrimaryPosition), "in its action too");
    }

    private static ScenarioBuilder GatehouseScenario() => Scenario([Yard, Archer], [Fighter, Fighter])
        .WithMap(FortField);

    private static bool GatehouseOpened(Peer peer) => peer.Game.Entities.All.OfType<Structure>()
        .Single(structure => structure.Blueprint.Id.Equals(Gatehouse))
        .Behaviours.OfType<LowAgeCore.Ascendable>().Single().Opened;

    private static bool Reaches(Peer peer, Unit unit, Vector2Int position, bool highGround)
        => peer.Game.Movement.GetReach(unit)
            .Any(point => point.Position.Equals(position) && point.IsHighGround == highGround);

    //   0123456789
    // 3 ......GRss    A's gatehouse G (1×3), its middle a locked path g; a rampart R beside its top, steps s up to it
    // 4 .....AgE..    A's archer A passes through and up, B's fighter E can't come onto the path; B's other fighter
    // 5 ......G...    comes down from the rampart onto the gatehouse, alone: it opens for everyone, also after it left;
    //                 A's archer alone on it locks it again; both sides on it change nothing
    [Fact]
    public void F39_AGate_ShouldLetItsSideThrough_OpenWhenOnlyEnemiesStandOnIt_AndLockWhenOnlyItsSideDoes()
    {
        var session = GatehouseScenario().Start();
        var peerA = session.Peer(A);
        var peerB = session.Peer(B);
        RaiseOn(peerA, Gatehouse, new Vector2Int(6, 3), new Vector2Int(6, 4), new Vector2Int(6, 5));
        RaiseOn(peerA, Rampart, new Vector2Int(7, 3));
        RaiseSteps(peerA, new Vector2Int(9, 3), new Vector2Int(8, 3));
        Play.EndPlanningPhase(session);
        var archer = Play.EntityOf<Unit>(peerA, A, Archer);
        var fighters = peerB.Game.Entities.All.OfType<Unit>()
            .Where(unit => unit.Player.Equals(B) && unit.Blueprint.Id.Equals(Fighter)).ToList();
        var (outside, climber) = (fighters[0], fighters[1]);
        WalkTo(session, archer, new Vector2Int(5, 4), highGround: false);
        WalkTo(session, outside, new Vector2Int(7, 4), highGround: false);
        Play.PlayActionPhase(session);

        Reaches(peerA, archer, new Vector2Int(6, 4), true).Should().BeTrue("its side comes onto the path");
        Reaches(peerA, archer, new Vector2Int(6, 3), true).Should().BeTrue("and up onto the gatehouse");
        Reaches(peerA, archer, new Vector2Int(7, 5), false).Should().BeTrue("and through it");
        Reaches(peerB, outside, new Vector2Int(6, 4), true).Should().BeFalse("locked to enemies");

        WalkTo(session, climber, new Vector2Int(6, 3), highGround: true);
        foreach (var peer in session.Peers)
            GatehouseOpened(peer).Should().BeTrue("only an enemy stands on it");
        Play.PlayActionPhase(session);
        Reaches(peerB, outside, new Vector2Int(6, 4), true).Should().BeTrue("open for everyone");

        var save = LowAgeCore.Save.Of(peerA.Game, SaveReplay.Serializer.Serialize, "test", DateTimeOffset.UtcNow);
        var continued = GatehouseScenario().Continuing(save).Start();
        foreach (var peer in continued.Peers)
            GatehouseOpened(peer).Should().BeTrue("in a continued game too");

        var continuedClimber = Play.EntityOf<Unit>(continued.Peer(B), B, Fighter, climber.PrimaryPosition);
        WalkTo(continued, continuedClimber, new Vector2Int(8, 5), highGround: false);
        foreach (var peer in continued.Peers)
            GatehouseOpened(peer).Should().BeTrue("nobody on it changes nothing");

        var continuedArcher = Play.EntityOf<Unit>(continued.Peer(A), A, Archer);
        WalkTo(continued, continuedArcher, new Vector2Int(6, 4), highGround: true);
        foreach (var peer in continued.Peers)
            GatehouseOpened(peer).Should().BeFalse("only its side stands on it");

        WalkTo(continued, continuedClimber, new Vector2Int(6, 3), highGround: true);
        foreach (var peer in continued.Peers)
            GatehouseOpened(peer).Should().BeFalse("both sides on it change nothing");
    }

    /// <summary>A's captain and B's two fighters, 6 and 7 tiles from it.</summary>
    private const string LookoutRow = """
        0.....11
        ........
        """;

    private static ScenarioBuilder LookoutScenario() => Scenario([Captain], [Fighter, Fighter])
        .WithOptions(new GameOptions(UseLineOfSight: false))
        .WithMap(LookoutRow);

    private static void CaptainShouldSeeSixTiles(Session session)
    {
        foreach (var peer in session.Peers)
        {
            var captain = Play.EntityOf<Unit>(peer, A, Captain);
            captain.Behaviours.Count(behaviour => behaviour.Blueprint.Id.Equals(Watchful)).Should().Be(1);
            captain.Stats.Vision!.CurrentAmount.Should().Be(6, "its own 3 and the buff's 3");
            var fighters = peer.Game.Entities.All.OfType<Unit>().Where(unit => unit.Player.Equals(B)).ToList();
            var near = fighters.Single(fighter => Distance(fighter.PrimaryPosition, captain.PrimaryPosition) <= 6);
            var far = fighters.Single(fighter => fighter != near);
            Distance(near.PrimaryPosition, captain.PrimaryPosition).Should().Be(6);
            Distance(far.PrimaryPosition, captain.PrimaryPosition).Should().Be(7);
            peer.Game.Vision.IsVisibleTo(near, A).Should().BeTrue("just within its vision");
            peer.Game.Vision.IsVisibleTo(far, A).Should().BeFalse("one tile beyond it");
        }
    }

    [Fact]
    public void F31_AUnitWithAVisionBuff_ShouldSeeThatMuchFarther_OnEveryPeer_AlsoInAContinuedGame()
    {
        var session = LookoutScenario().Start();
        Play.EndPlanningPhase(session); // vision is seen anew when the action phase starts
        CaptainShouldSeeSixTiles(session);

        var save = LowAgeCore.Save.Of(session.Peer(A).Game, SaveReplay.Serializer.Serialize, "test",
            DateTimeOffset.UtcNow);
        var continued = LookoutScenario().Continuing(save).Start();
        CaptainShouldSeeSixTiles(continued);

        Play.PlayActionPhase(continued);
        Play.EndPlanningPhase(continued);
        CaptainShouldSeeSixTiles(continued);
    }

    [Fact]
    public void F31_AVisionBuffTakenOff_ShouldGiveItsVisionBack()
    {
        var session = LookoutScenario().Start();
        var captain = Play.EntityOf<Unit>(session.Peer(A), A, Captain);
        captain.Stats.Vision!.MaxAmount.Should().Be(6);

        captain.Behaviours.Single(behaviour => behaviour.Blueprint.Id.Equals(Watchful)).TakeOff();

        captain.Stats.Vision.MaxAmount.Should().Be(3, "its own vision, the buff's 3 given back");
    }

    [Fact]
    public void F31_AUnitWithAVisionBuff_ShouldSeeOneTileMoreOnHighGround()
    {
        var session = Scenario([Mound, Captain]).WithMap(MoundField).Start();
        var captain = Play.EntityOf<Unit>(session.Peer(A), A, Captain);
        captain.GetVision()!.Value.Range.Should().Be(6);

        ClimbEnemyMound(session, captain);
        foreach (var peer in session.Peers)
            Play.EntityOf<Unit>(peer, A, Captain).GetVision()!.Value.Range
                .Should().Be(7, "the buff's 3 and the high ground's 1");
    }

    [Fact]
    public void F11_AUnitOnHighGround_ShouldSeeOverHighGround_WithLineOfSight()
    {
        var session = Scenario([Mound, Fighter])
            .WithOptions(new GameOptions(UseLineOfSight: true))
            .WithMap("""
                ..............
                ..............
                ..0000........
                ..0000........
                ..0000.1111...
                .......1111...
                .......1111...
                ..............
                ..............
                ..............
                """).Start();
        var peerA = session.Peer(A);
        var fighter = Play.EntityOf<Unit>(peerA, A, Fighter);
        var mound = Play.EntityOf<Structure>(peerA, B, Mound);
        var moundTiles = mound.OccupyingPositions.ToHashSet();
        for (var turn = 0; turn < 6 && (fighter.IsPointOnHighGround && moundTiles.Contains(fighter.PrimaryPosition)) is false;
             turn++)
        {
            Play.UntilInAction(session, fighter);
            var targets = peerA.Game.Movement.GetMoveTargets(fighter).ToList();
            var onMound = targets.Where(point => point.IsHighGround && moundTiles.Contains(point.Position)).ToList();
            var target = onMound.FirstOrDefault()
                         ?? targets.MinBy(point => Distance(point.Position, mound.PrimaryPosition + Vector2Int.One))!;
            peerA.LocalPlayer.RequestMove(fighter, target).Message.Should().BeNullOrEmpty();
            session.Run();
            Play.EndTurnOf(session, fighter);
        }

        foreach (var peer in session.Peers)
        {
            var grid = peer.Game.Map!.Grid;
            var onMound = Play.EntityOf<Unit>(peer, A, Fighter);
            onMound.IsPointOnHighGround.Should().BeTrue("it climbed the enemy's mound");
            var range = (int)onMound.Stats.Vision!.CurrentAmount;
            var structures = peer.Game.Entities.All.OfType<Structure>()
                .SelectMany(structure => structure.OccupyingPositions).ToHashSet();
            IterateVector2Int.Positions(grid.Size.X, grid.Size.Y)
                .Where(position => Distance(position, onMound.PrimaryPosition) <= range - 1
                                   && structures.Contains(position) is false
                                   && grid.GetTile(position, false)!.IsVisibleTo(A) is false)
                .Should().BeEmpty("from high ground, the mound's other high ground doesn't block the view");
        }
    }

    [Fact]
    public void F9_EveryTeam_ShouldMove_AlsoWithMoreThanTwoTeams()
    {
        var third = CoreTestData.CreatePlayer(stableId: 2, FactionId.Revelators);
        var session = new ScenarioBuilder(Content([Fighter]))
            .WithPlayers(A, B, third)
            .WithOptions(new GameOptions(UseLineOfSight: false))
            .WithMap("""
                .........
                .00...11.
                .........
                ....2....
                .........
                """)
            .Start();

        foreach (var player in new[] { A, B, third })
        {
            var peer = session.Peer(player);
            var fighter = Play.EntityOf<Unit>(peer, player, Fighter);
            peer.Game.Movement.GetReach(fighter).Should().NotBeEmpty($"team {player.Team} can move like the others");
        }
    }

    [Fact]
    public void F8_TheReach_ShouldBeWhereTheUnitCouldStandWithTheMovementLeft_AllOfItWhilePlanning()
    {
        var session = Scenario([Fighter]).WithMap("""
            0.......
            ........
            ........
            .......1
            """).Start();
        var peerA = session.Peer(A);
        var peerB = session.Peer(B);
        var fighter = Play.EntityOf<Unit>(peerA, A, Fighter);
        var planningReach = Positions(peerB.Game.Movement.GetReach(Play.EntityOf<Unit>(peerB, A, Fighter)));
        Play.UntilInAction(session, fighter);
        var reach = Positions(peerA.Game.Movement.GetReach(fighter));
        reach.Should().BeEquivalentTo(planningReach, "nothing of its movement is spent yet");
        Positions(peerA.Game.Movement.GetMoveTargets(fighter)).Should().BeEquivalentTo(reach);

        Move(session, fighter, new Vector2Int(1, 0)).IsValid.Should().BeTrue();

        var left = Positions(peerB.Game.Movement.GetReach(Play.EntityOf<Unit>(peerB, A, Fighter)));
        left.Count.Should().BeLessThan(reach.Count, "less movement is left, as the other player sees it too");
        Positions(peerA.Game.Movement.GetReach(fighter)).Should().BeEquivalentTo(left);
        Play.PlayActionPhase(session);
        left.Should().NotContain(new Vector2Int(1, 3));
        Positions(peerB.Game.Movement.GetReach(Play.EntityOf<Unit>(peerB, A, Fighter))).Should()
            .Contain(new Vector2Int(1, 3), "its movement is restored for the next phase, 3 tiles from (1, 0)");
    }

    private const string HaulerMap = """
        ..........
        .0........
        ..........
        ..........
        ..........
        ........1.
        """;

    [Fact]
    public void F12_AHauler_ShouldBeBornWithItsCartOnItsTile_TiedToIt_TheSameOnEveryPeer()
    {
        var session = Scenario([Hauler]).WithMap(HaulerMap).Start();
        var peerA = session.Peer(A);
        var hauler = Play.EntityOf<Unit>(peerA, A, Hauler);
        var cart = CartOf(peerA, A);

        cart.PrimaryPosition.Should().Be(hauler.PrimaryPosition, "its passive creates it on the hauler's tile");
        foreach (var peer in session.Peers)
        {
            var seen = CartOf(peer, A);
            seen.InstanceId.Should().Be(cart.InstanceId, "every peer creates it with the same id");
            seen.Behaviours.OfType<Tether>().Single().Source.Should().Be(Play.EntityOf<Unit>(peer, A, Hauler),
                "the chain carries on through the cart: the hauler, who started it, is the tether's source");
            var tile = peer.Game.Map!.Grid.GetTile(seen.PrimaryPosition, false)!;
            tile.GetOccupants().Should().Contain(seen, "it occupies space");
            tile.GetDoodads().Should().NotContain(seen, "it is no ground cover");
        }
    }

    [Fact]
    public void F13_TheCart_ShouldFollowByItsLeash_ATileBehindOnAStraightLine_AndStayWhileTheHaulerCirclesIt()
    {
        var session = Scenario([Hauler]).WithMap(HaulerMap).Start();
        var peerA = session.Peer(A);
        var hauler = Play.EntityOf<Unit>(peerA, A, Hauler);
        Play.UntilInAction(session, hauler);
        var start = hauler.PrimaryPosition;

        Move(session, hauler, start + new Vector2Int(2, 0)).IsValid.Should().BeTrue();
        foreach (var peer in session.Peers)
            CartOf(peer, A).PrimaryPosition.Should().Be(start + new Vector2Int(1, 0), "a tile behind");

        Move(session, hauler, start + new Vector2Int(1, 1)).IsValid.Should().BeTrue("a second move in the action");
        foreach (var peer in session.Peers)
        {
            CartOf(peer, A).PrimaryPosition.Should().Be(start + new Vector2Int(1, 0), "still within its leash");
            LowAgeRunner.BotChecks.Check(peer.Game).Where(finding => finding.Kind.StartsWith("Occupation"))
                .Should().BeEmpty("the cart occupies only the tile it was dragged to, and covers none");
        }
    }

    [Fact]
    public void F13_TheHauler_ShouldPassItsCart_ButNeverStopOnIt()
    {
        var session = Scenario([Hauler]).WithMap(HaulerMap).Start();
        var peerA = session.Peer(A);
        var hauler = Play.EntityOf<Unit>(peerA, A, Hauler);
        Play.UntilInAction(session, hauler);
        var start = hauler.PrimaryPosition;
        Move(session, hauler, start + new Vector2Int(0, 1)).IsValid.Should().BeTrue();
        var cart = CartOf(peerA, A);
        cart.PrimaryPosition.Should().Be(start, "within its leash, it stayed where it was created");

        peerA.Game.Movement.GetMoveTargets(hauler).Should().NotContain(point => point.Position.Equals(start),
            "nobody stops on the cart, the hauler neither");
        peerA.LocalPlayer.RequestMove(hauler, AnyPoint(peerA, hauler, start)).IsValid.Should().BeFalse();

        Move(session, hauler, start + new Vector2Int(0, -1)).IsValid.Should().BeTrue("it passes its cart");
        var path = session.Log.OfType<LowAgeCore.UnitMovedAlongPathEvent>().Last().Path.ToList();
        path.Should().Contain(AnyPoint(peerA, hauler, start).Id, "straight through the cart");
        foreach (var peer in session.Peers)
            CartOf(peer, A).PrimaryPosition.Should().Be(start, "the hauler stayed within its leash");
    }

    [Fact]
    public void F14_TheCart_ShouldLetAlliesPass_BlockEnemies_AndLetNobodyStopOnIt()
    {
        var session = Scenario([Hauler]).WithMap(HaulerMap).Start();
        var peerA = session.Peer(A);
        var cartPoint = AnyPoint(peerA, Play.EntityOf<Unit>(peerA, A, Hauler), CartOf(peerA, A).PrimaryPosition);
        var pathfinding = peerA.Game.Map!.Pathfinding;

        foreach (var team in new[] { A.Team, B.Team })
        {
            pathfinding.GetPointById(cartPoint.Id, LowHighGroundConnector.Default, team, 1).IsImpassable.Should()
                .Be(team != A.Team, "allies pass it, enemies don't");
            pathfinding.CanStandOn(cartPoint, LowHighGroundConnector.Default, team, 1).Should()
                .BeFalse("nobody stops on it");
        }
    }

    [Fact]
    public void F15_TheCart_ShouldFollowUpThePathOntoTheHighGround_AndDropWhenTheHighGroundGoes_HurtingItsHaulerOnce()
    {
        var session = Scenario([Tower, Hauler, Fighter]).WithMap("""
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
        var tower = Play.EntityOf<Structure>(peerA, A, Tower);
        var towerTiles = tower.OccupyingPositions.ToHashSet();

        for (var turn = 0; turn < 6 && CartOf(peerA, A).IsPointOnHighGround is false; turn++)
        {
            Play.UntilInAction(session, hauler);
            var cart = CartOf(peerA, A);
            var targets = peerA.Game.Movement.GetMoveTargets(hauler);
            var target = targets.Where(point => point.IsHighGround && towerTiles.Contains(point.Position))
                             .MaxBy(point => Distance(point.Position, cart.PrimaryPosition))
                         ?? targets.MinBy(point => Distance(point.Position, tower.PrimaryPosition))!;
            peerA.LocalPlayer.RequestMove(hauler, target).Message.Should().BeNullOrEmpty();
            session.Run();
            Play.EndTurnOf(session, hauler);
        }

        foreach (var peer in session.Peers)
        {
            var cart = CartOf(peer, A);
            cart.IsPointOnHighGround.Should().BeTrue("it followed the hauler up the path");
            peer.Game.Map!.Grid.GetTile(cart.PrimaryPosition, true)!.GetOccupants().Should().Contain(cart);
            Play.EntityOf<Unit>(peer, A, Hauler).IsPointOnHighGround.Should().BeTrue();
        }

        var peerB = session.Peer(B);
        var smite = (Target)Play.Own(peerB, Fighter).GetAbility(Smite)!;
        Play.PlayActionPhase(session);
        peerB.LocalPlayer.UseTarget(smite, null, peerB.Game.Entities.GetById(tower.InstanceId)).Message
            .Should().BeNullOrEmpty();
        Play.EndPlanningPhase(session);

        foreach (var peer in session.Peers)
        {
            peer.Game.Entities.GetById(tower.InstanceId).Should().BeNull();
            var cart = CartOf(peer, A);
            cart.IsPointOnHighGround.Should().BeFalse("it dropped with the high ground");
            peer.Game.Map!.Grid.GetTile(cart.PrimaryPosition, false)!.GetOccupants().Should().Contain(cart);
            Play.EntityOf<Unit>(peer, A, Hauler).Stats.Health!.CurrentAmount.Should().Be(8 - 4,
                "half its maximum health for its fall, once: its cart shares damage with it and fell too");
        }
    }

    [Fact]
    public void F16_AGameWithACart_ShouldContinueFromItsSave_TheCartStillFollowing()
    {
        var session = Scenario([Hauler]).WithMap(HaulerMap).Start();
        var peerA = session.Peer(A);
        var hauler = Play.EntityOf<Unit>(peerA, A, Hauler);
        Play.UntilInAction(session, hauler);
        var start = hauler.PrimaryPosition;
        Move(session, hauler, start + new Vector2Int(2, 0)).IsValid.Should().BeTrue();
        Play.EndTurnOf(session, hauler);
        var save = LowAgeCore.Save.Of(peerA.Game, SaveReplay.Serializer.Serialize, "test", DateTimeOffset.UtcNow);

        var continued = Scenario([Hauler]).WithMap(HaulerMap).Continuing(save).Start();
        var peer = continued.Peer(A);
        var continuedHauler = Play.EntityOf<Unit>(peer, A, Hauler);
        CartOf(peer, A).PrimaryPosition.Should().Be(start + new Vector2Int(1, 0), "where it was dragged to");
        CartOf(peer, A).Behaviours.OfType<Tether>().Single().Source.Should().Be(continuedHauler);

        Play.UntilInAction(continued, continuedHauler);
        Move(continued, continuedHauler, start + new Vector2Int(4, 0)).IsValid.Should().BeTrue();
        foreach (var each in continued.Peers)
            CartOf(each, A).PrimaryPosition.Should().Be(start + new Vector2Int(3, 0), "it still follows");
    }

    private static Doodad CartOf(Peer peer, Player owner) => peer.Game.Entities.All.OfType<Doodad>()
        .Single(doodad => doodad.Blueprint.Id.Equals(Cart) && doodad.Player.Equals(owner));

    [Fact]
    public void F17_AUnitHitchedToAnother_ShouldBeDraggedAlong_SpendingNothing()
    {
        var session = Scenario([Drover, Fighter]).WithMap(HaulerMap).Start();
        var peerA = session.Peer(A);
        var drover = Play.EntityOf<Unit>(peerA, A, Drover);
        var fighter = Play.EntityOf<Unit>(peerA, A, Fighter);
        var start = drover.PrimaryPosition;
        if (fighter.PrimaryPosition.Equals(start + new Vector2Int(-1, 0)) is false)
        {
            Play.UntilInAction(session, fighter);
            Move(session, fighter, start + new Vector2Int(-1, 0)).IsValid.Should().BeTrue("the fighter waits beside it");
            Play.PlayActionPhase(session);
        }

        peerA.LocalPlayer.UseTarget((LowAgeCore.Target)drover.GetAbility(Hitch)!, null, fighter).IsValid.Should()
            .BeTrue();
        Play.UntilInAction(session, drover);
        foreach (var peer in session.Peers)
            Play.EntityOf<Unit>(peer, A, Fighter).Behaviours.OfType<Tether>().Single().Source.Should()
                .Be(Play.EntityOf<Unit>(peer, A, Drover), "the drover started the chain that hitched it");
        var movement = fighter.Movement.CurrentAmount;

        Move(session, drover, start + new Vector2Int(3, 0)).IsValid.Should().BeTrue();

        foreach (var peer in session.Peers)
        {
            var dragged = Play.EntityOf<Unit>(peer, A, Fighter);
            dragged.PrimaryPosition.Should().Be(start + new Vector2Int(2, 0), "dragged after the drover, a tile behind");
            dragged.Movement.CurrentAmount.Should().Be(movement, "being dragged spends none of its own movement");
            peer.Game.Map!.Grid.GetTile(dragged.PrimaryPosition, false)!.GetOccupants().Should().Equal(dragged);
            LowAgeRunner.BotChecks.Check(peer.Game).Where(finding => finding.Kind.StartsWith("Occupation")
                                                                     || finding.Kind.StartsWith("Position"))
                .Should().BeEmpty("it occupies only the tile it was dragged to");
        }
    }

    /// <summary>Faction A's core below and its unit at the corridor's mouth, faction B's units in the corridor.</summary>
    private const string PassingMap = """
        ^^^^^^^^^^^^
        0011........
        00^^^^^^^^^^
        00^^^^^^^^^^
        ^^^^^^^^^^^^
        """;

    [Fact]
    public void F18_AUnitPassingUnits_ShouldPassEnemiesOnceItsPlayerHasTheResearch_NeverStoppingOnThem_ItsCartLandingPastThem()
    {
        var session = Scenario([GameplayTestBlueprint.Core, Hauler], [Fighter, Fighter]).WithMap(PassingMap).Start();
        var peerA = session.Peer(A);
        var hauler = Play.EntityOf<Unit>(peerA, A, Hauler);
        hauler.PrimaryPosition.Should().Be(new Vector2Int(0, 1), "the corridor's mouth");
        UnitAt(peerA, new Vector2Int(2, 1)).Player.Should().Be(B);
        UnitAt(peerA, new Vector2Int(3, 1)).Player.Should().Be(B);
        var beyond = new Vector2Int(5, 1);
        Positions(peerA.Game.Movement.GetMoveTargets(hauler)).Should().NotContain(beyond, "the enemies block it");

        GainResearch(session, A, Smoke);
        foreach (var peer in session.Peers)
            Play.EntityOf<Unit>(peer, A, Hauler).Passage.Should().Be(Passage.Units,
                "born before the research, it got the passive's buff when the research came");

        Play.UntilInAction(session, hauler);
        var targets = Positions(peerA.Game.Movement.GetMoveTargets(hauler));
        targets.Should().Contain(beyond);
        targets.Should().NotContain([new Vector2Int(2, 1), new Vector2Int(3, 1)], "it never stops on a unit");
        targets.Should().NotContain(new Vector2Int(4, 1), "its cart would land on the enemy at (3, 1)");
        peerA.LocalPlayer.RequestMove(hauler, AnyPoint(peerA, hauler, new Vector2Int(4, 1))).IsValid.Should()
            .BeFalse();

        Move(session, hauler, beyond).IsValid.Should().BeTrue();
        foreach (var peer in session.Peers)
        {
            var moved = Play.EntityOf<Unit>(peer, A, Hauler);
            moved.PrimaryPosition.Should().Be(beyond);
            CartOf(peer, A).PrimaryPosition.Should().Be(new Vector2Int(4, 1),
                "dragged through the enemies, it lands right past them");
            moved.Movement.CurrentAmount.Should().BeApproximately(
                6 + MovementRules.SearchIncrement - 5, 0.0001f,
                "the path costs what it would without them");
            LowAgeRunner.BotChecks.Check(peer.Game).Where(finding => finding.Kind.StartsWith("Occupation"))
                .Should().BeEmpty();
        }

        Play.EndTurnOf(session, hauler);
        var save = LowAgeCore.Save.Of(peerA.Game, SaveReplay.Serializer.Serialize, "test", DateTimeOffset.UtcNow);
        var continued = Scenario([GameplayTestBlueprint.Core, Hauler], [Fighter, Fighter]).WithMap(PassingMap)
            .Continuing(save).Start();
        Play.EntityOf<Unit>(continued.Peer(A), A, Hauler).Passage.Should().Be(Passage.Units,
            "the research and the buff come back with the save");
    }

    [Fact]
    public void F19_ALargerUnitPassingUnits_ShouldPassThem_ItsWagonLandingPastThem()
    {
        var session = Scenario([GameplayTestBlueprint.Core, Ox], [Fighter, Fighter]).WithMap("""
            ^^^^^^^^^^^^
            0000.1......
            0000.1......
            ^^^^^^^^^^^^
            """).Start();
        var peerA = session.Peer(A);
        var ox = Play.EntityOf<Unit>(peerA, A, Ox);
        ox.PrimaryPosition.Should().Be(new Vector2Int(2, 1), "the corridor's mouth");
        var beyond = new Vector2Int(8, 1);
        Positions(peerA.Game.Movement.GetMoveTargets(ox)).Should().NotContain(beyond);

        GainResearch(session, A, Smoke);
        Play.UntilInAction(session, ox);
        var targets = Positions(peerA.Game.Movement.GetMoveTargets(ox));
        targets.Should().Contain(beyond);
        targets.Should().NotContain([new Vector2Int(6, 1), new Vector2Int(7, 1)],
            "its wagon, a tile behind it, would land on the enemies");

        Move(session, ox, beyond).IsValid.Should().BeTrue();
        foreach (var peer in session.Peers)
        {
            Play.EntityOf<Unit>(peer, A, Ox).PrimaryPosition.Should().Be(beyond);
            peer.Game.Entities.All.OfType<Doodad>().Single(doodad => doodad.Blueprint.Id.Equals(Wagon)).PrimaryPosition
                .Should().Be(new Vector2Int(6, 1));
        }
    }

    [Fact]
    public void F20_AUnitPassingUnits_ShouldStillBeBlockedByAStructure()
    {
        var session = Scenario([GameplayTestBlueprint.Core, Hauler], [Marker]).WithMap("""
            ^^^^^^^^^^^^
            001.........
            00^^^^^^^^^^
            00^^^^^^^^^^
            ^^^^^^^^^^^^
            """).Start();
        var peerA = session.Peer(A);
        var hauler = Play.EntityOf<Unit>(peerA, A, Hauler);
        hauler.PrimaryPosition.Should().Be(new Vector2Int(0, 1), "the corridor's mouth");
        Play.EntityOf<Structure>(peerA, B, Marker).PrimaryPosition.Should().Be(new Vector2Int(2, 1));

        GainResearch(session, A, Smoke);

        hauler.Passage.Should().Be(Passage.Units);
        Positions(peerA.Game.Movement.GetReach(hauler)).Should().OnlyContain(position => position.X < 2);
    }

    /// <summary>Faction A's leech on the left, faction B's units on the right.</summary>
    private const string LeechMap = """
        ...........
        ...00.11...
        ...00.11...
        ...........
        ...........
        """;

    [Fact]
    public void F21_ALeech_ShouldLeapOntoTheClosestTileOfTheUnitItSeizes_ItsAttackUsed_TheSameOnEveryPeer()
    {
        var session = Scenario([Leech], [Tusker]).WithMap(LeechMap).Start();
        var peerA = session.Peer(A);
        var leech = Play.EntityOf<Unit>(peerA, A, Leech);
        var tusker = Play.EntityOf<Unit>(peerA, B, Tusker);
        var beside = tusker.PrimaryPosition + new Vector2Int(-1, 1);

        Play.UntilInAction(session, leech);
        Move(session, leech, beside).IsValid.Should().BeTrue();
        var movement = leech.Movement.CurrentAmount;
        Touch(session, leech, tusker);

        foreach (var peer in session.Peers)
        {
            var seizing = Play.EntityOf<Unit>(peer, A, Leech);
            var seized = Play.EntityOf<Unit>(peer, B, Tusker);
            seizing.PrimaryPosition.Should().Be(beside + Vector2Int.Right, "the tusker's tile closest to it");
            seized.PrimaryPosition.Should().Be(tusker.PrimaryPosition, "the seized unit stays where it was");
            seized.Behaviours.OfType<Tether>().Single().Source.Should().Be(seizing);
            seized.HasModificationFlag(EntityModificationFlag.BlocksEveryone).Should().BeTrue();
            seizing.HasModificationFlag(EntityModificationFlag.BlocksEveryone).Should().BeTrue();
            peer.Game.Map!.Grid.GetTile(seizing.PrimaryPosition, false)!.GetOccupants().Should()
                .BeEquivalentTo(new[] { seizing, seized }, "the two stand on the same tile");
            peer.Game.Movement.BodyOf(seizing).Members.Should().BeEquivalentTo(new[] { seizing, seized });
            OccupationFindings(peer).Should().BeEmpty("the members of a body stand on one another's tiles");
        }

        leech.Movement.CurrentAmount.Should().Be(movement, "the leap spends nothing");
        peerA.LocalPlayer.RequestAttack(leech, tusker, AttackType.Melee).IsValid.Should()
            .BeFalse("its attack was used");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void F22_ABody_ShouldMoveOnTheLeechsTurn_ItsPreyAround_TheLeechKeepingItsSpot_EndingOnlyWhereItCanStand(
        bool largerPrey)
    {
        var preyId = largerPrey ? Tusker : Fighter;
        var session = Scenario([Leech], largerPrey ? [Tusker, Builder] : [Fighter, Builder]).WithMap(LeechMap).Start();
        var peerA = session.Peer(A);
        var leech = Play.EntityOf<Unit>(peerA, A, Leech);
        var prey = Play.EntityOf<Unit>(peerA, B, preyId);
        SeizeBeside(session, leech, prey);
        Play.EndTurnOf(session, leech);
        Play.UntilInAction(session, leech);
        var offset = prey.PrimaryPosition - leech.PrimaryPosition;
        var preyMovement = prey.Movement.CurrentAmount;

        var targets = peerA.Game.Movement.GetMoveTargets(leech);
        var others = peerA.Game.Entities.All.OfType<Unit>().Where(unit => unit.Equals(leech) is false
                                                                          && unit.Equals(prey) is false).ToList();
        targets.Should().NotBeEmpty();
        targets.Should().OnlyContain(target => others.All(other => MultipurposePathfinding.Follower.FootprintDistance(
            target.Position + offset, prey.Size.X, other.PrimaryPosition, other.Size.X) > 0),
            "the prey never ends on another unit");
        var to = targets.Where(target => target.Position.Y == leech.PrimaryPosition.Y)
            .MaxBy(target => target.Position.X)!.Position;
        Move(session, leech, to).IsValid.Should().BeTrue();

        foreach (var peer in session.Peers)
        {
            var seizing = Play.EntityOf<Unit>(peer, A, Leech);
            var seized = Play.EntityOf<Unit>(peer, B, preyId);
            seizing.PrimaryPosition.Should().Be(to);
            seized.PrimaryPosition.Should().Be(to + offset, "it keeps the leech on the same spot of it");
            seized.Movement.CurrentAmount.Should().Be(preyMovement, "carried, it spends nothing");
            OccupationFindings(peer).Should().BeEmpty();
        }
    }

    [Fact]
    public void F23_NoUnit_ShouldPassOrStopOnAnyTileOfABody_ItsMembersAlliesNeither_WhileAUnitPassingUnitsStillPasses()
    {
        var session = Scenario([Leech], [Tusker]).WithMap(LeechMap).Start();
        var peerA = session.Peer(A);
        var leech = Play.EntityOf<Unit>(peerA, A, Leech);
        var tusker = Play.EntityOf<Unit>(peerA, B, Tusker);
        SeizeBeside(session, leech, tusker);
        var pathfinding = peerA.Game.Map!.Pathfinding;

        foreach (var position in tusker.OccupyingPositions)
        {
            var point = AnyPoint(peerA, tusker, position);
            foreach (var team in new[] { A.Team, B.Team })
            {
                pathfinding.GetPointById(point.Id, LowHighGroundConnector.Default, team, 1).IsImpassable.Should()
                    .BeTrue($"nobody passes {position}, the members' allies neither");
                pathfinding.CanStandOn(point, LowHighGroundConnector.Default, team, 1).Should().BeFalse();
            }
        }

        var beside = tusker.PrimaryPosition + new Vector2Int(-1, 0);
        pathfinding.ClearCache();
        Positions(pathfinding.GetAvailablePoints(beside, 10, false, LowHighGroundConnector.Default, A.Team, 1,
                passage: Passage.Units)).Should().Contain(tusker.OccupyingPositions,
            "a unit passing units passes a body that blocks everyone");
    }

    [Fact]
    public void F24_AUnitLettingEveryoneThrough_ShouldBePassedByItsEnemies_AndStoppedOnByNone()
    {
        var session = Scenario([Fighter], [Tusker]).WithMap(LeechMap).Start();
        var peerB = session.Peer(B);
        var tusker = Play.EntityOf<Unit>(peerB, B, Tusker);
        var point = AnyPoint(peerB, tusker);
        var pathfinding = peerB.Game.Map!.Pathfinding;
        pathfinding.GetPointById(point.Id, LowHighGroundConnector.Default, A.Team, 1).IsImpassable.Should()
            .BeTrue("its enemies don't pass it yet");

        peerB.LocalPlayer.UseInstant((LowAgeCore.Instant)tusker.GetAbility(Fade)!).Message.Should().BeNullOrEmpty();
        Play.EndPlanningPhase(session);

        foreach (var peer in session.Peers)
        {
            var faded = Play.EntityOf<Unit>(peer, B, Tusker);
            faded.HasModificationFlag(EntityModificationFlag.BlocksNobody).Should().BeTrue();
            foreach (var team in new[] { A.Team, B.Team })
            {
                peer.Game.Map!.Pathfinding.GetPointById(point.Id, LowHighGroundConnector.Default, team, 1)
                    .IsImpassable.Should().BeFalse("everyone passes it once it fades");
                peer.Game.Map!.Pathfinding.CanStandOn(point, LowHighGroundConnector.Default, team, 1).Should()
                    .BeFalse("nobody stops on it");
            }
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void F25_ABody_ShouldBePushedTogether_WhicheverMemberIsHit(bool hittingTheLeech)
    {
        var session = (hittingTheLeech ? Scenario([Leech], [Tusker, Ram]) : Scenario([Leech, Ram], [Tusker]))
            .WithMap(PushMap).Start();
        var peerA = session.Peer(A);
        var leech = Play.EntityOf<Unit>(peerA, A, Leech);
        var tusker = Play.EntityOf<Unit>(peerA, B, Tusker);
        var ram = Play.EntityOf<Unit>(peerA, hittingTheLeech ? B : A, Ram);
        SeizeBeside(session, leech, tusker);
        var leechAt = leech.PrimaryPosition;
        var tuskerAt = tusker.PrimaryPosition;
        Play.UntilInAction(session, ram);
        var aimedAt = leechAt + Vector2Int.Left;

        var peer = session.Peer(ram.Player);
        var shockwave = (Target)Play.EntityOf<Unit>(peer, ram.Player, Ram).GetAbility(Shockwave)!;
        peer.LocalPlayer.UseTarget(shockwave, peer.Game.Map!.Grid.GetHighestTile(aimedAt), null).Message.Should()
            .BeNullOrEmpty();
        Play.EndTurnOf(session, ram);

        foreach (var each in session.Peers)
        {
            var pushedLeech = Play.EntityOf<Unit>(each, A, Leech);
            var pushedTusker = Play.EntityOf<Unit>(each, B, Tusker);
            var delta = pushedLeech.PrimaryPosition - leechAt;
            delta.Should().NotBe(Vector2Int.Zero, "the shockwave pushed the one it found");
            (pushedTusker.PrimaryPosition - tuskerAt).Should().Be(delta, "the body goes as one");
            OccupationFindings(each).Should().BeEmpty();
        }
    }

    /// <summary>Faction A's start area on the left, faction B's on the right, room for a ram on either.</summary>
    private const string PushMap = """
        ..............
        .000..111.....
        .000..111.....
        .000..111.....
        ..............
        ..............
        """;

    [Fact]
    public void F26_ABody_ShouldClimbOntoHighGround_AndBothDropWhenItGoes_EachTakingItsFall()
    {
        var session = Scenario([Mound, Leech, Fighter], [Fighter]).WithMap(PushMap).Start();
        var peerA = session.Peer(A);
        var leech = Play.EntityOf<Unit>(peerA, A, Leech);
        var prey = Play.EntityOf<Unit>(peerA, B, Fighter);
        var mound = Play.EntityOf<Structure>(peerA, A, Mound);
        SeizeBeside(session, leech, prey);
        Play.EndTurnOf(session, leech);

        for (var turn = 0; turn < 4 && leech.IsPointOnHighGround is false; turn++)
        {
            Play.UntilInAction(session, leech);
            var targets = peerA.Game.Movement.GetMoveTargets(leech)
                .Where(point => point.Position.Equals(leech.PrimaryPosition) is false).ToList();
            var target = targets.FirstOrDefault(point => point.IsHighGround)
                         ?? targets.MinBy(point => Distance(point.Position, mound.PrimaryPosition + Vector2Int.One))!;
            peerA.LocalPlayer.RequestMove(leech, target).Message.Should().BeNullOrEmpty();
            session.Run();
            Play.EndTurnOf(session, leech);
        }

        foreach (var peer in session.Peers)
        {
            Play.EntityOf<Unit>(peer, A, Leech).IsPointOnHighGround.Should().BeTrue("the body climbed the slope");
            Play.EntityOf<Unit>(peer, B, Fighter).IsPointOnHighGround.Should().BeTrue("with the leech");
        }

        var healthBefore = (Leech: leech.Stats.Health!.CurrentAmount, Prey: prey.Stats.Health!.CurrentAmount);
        var smite = (Target)Play.EntityOf<Unit>(peerA, A, Fighter).GetAbility(Smite)!;
        Play.PlayActionPhase(session);
        peerA.LocalPlayer.UseTarget(smite, null, mound).Message.Should().BeNullOrEmpty();
        Play.EndPlanningPhase(session);

        foreach (var peer in session.Peers)
        {
            var dropped = Play.EntityOf<Unit>(peer, A, Leech);
            var droppedPrey = Play.EntityOf<Unit>(peer, B, Fighter);
            peer.Game.Entities.GetById(mound.InstanceId).Should().BeNull();
            dropped.IsPointOnHighGround.Should().BeFalse();
            droppedPrey.IsPointOnHighGround.Should().BeFalse();
            dropped.PrimaryPosition.Should().Be(droppedPrey.PrimaryPosition, "they drop together");
            dropped.Stats.Health!.CurrentAmount.Should().Be(healthBefore.Leech - 3, "half its maximum health for its own fall");
            droppedPrey.Stats.Health!.CurrentAmount.Should().Be(healthBefore.Prey - 5);
            OccupationFindings(peer).Should().BeEmpty();
        }
    }

    [Fact]
    public void F27_NeverThreeOnOneTile_AUnitSeizedOrSeizing_ShouldNotBeSeized_TheAttackStillMade()
    {
        var session = Scenario([Leech, Leech], [Tusker, Leech]).WithMap(LeechMap).Start();
        var peerA = session.Peer(A);
        var leeches = peerA.Game.Entities.All.OfType<Unit>()
            .Where(unit => unit.Blueprint.Id.Equals(Leech) && unit.Player.Equals(A)).ToList();
        var tusker = Play.EntityOf<Unit>(peerA, B, Tusker);
        var theirLeech = Play.EntityOf<Unit>(peerA, B, Leech);
        SeizeBeside(session, leeches[0], tusker);

        SeizeBeside(session, leeches[1], tusker);
        SeizeBeside(session, theirLeech, leeches[0]);

        foreach (var peer in session.Peers)
        {
            var seized = Play.EntityOf<Unit>(peer, B, Tusker);
            seized.Behaviours.OfType<Tether>().Should().ContainSingle("the second leech's touch seized nothing");
            peer.Game.Movement.BodyOf(seized).Members.Should().HaveCount(2);
            peer.Game.Entities.GetById(leeches[0].InstanceId)!.Behaviours.OfType<Tether>().Should()
                .BeEmpty("a seizing leech isn't seized");
            OccupationFindings(peer).Should().BeEmpty();
        }

        peerA.LocalPlayer.RequestAttack(leeches[1], tusker, AttackType.Melee).IsValid.Should()
            .BeFalse("its touch was made");
    }

    [Fact]
    public void F27_ASeizedLeech_ShouldSeizeNobody_TheAttackStillMade()
    {
        var session = Scenario([Leech, Fighter], [Leech]).WithMap(LeechMap).Start();
        var peerA = session.Peer(A);
        var leech = Play.EntityOf<Unit>(peerA, A, Leech);
        var fighter = Play.EntityOf<Unit>(peerA, A, Fighter);
        var theirLeech = Play.EntityOf<Unit>(peerA, B, Leech);
        SeizeBeside(session, leech, theirLeech);
        Play.EndTurnOf(session, leech);
        Play.UntilInAction(session, leech);
        var besideFighter = peerA.Game.Movement.GetMoveTargets(leech)
            .Where(point => point.IsLowGround && MultipurposePathfinding.Follower.FootprintDistance(point.Position, 1,
                fighter.PrimaryPosition, 1) == 1)
            .MinBy(point => Distance(point.Position, leech.PrimaryPosition));
        Move(session, leech, besideFighter!.Position).IsValid.Should().BeTrue("the leech moves the pair");
        Play.EndTurnOf(session, leech);

        Play.UntilInAction(session, theirLeech);
        Touch(session, theirLeech, fighter);

        foreach (var peer in session.Peers)
            peer.Game.Entities.GetById(fighter.InstanceId)!.Behaviours.OfType<Tether>().Should()
                .BeEmpty("a seized leech seizes nobody");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void F28_AHauler_ShouldBeSeized_ByATouchOnItOrOnItsCart_TheLeechOnTheHauler_TheCartFollowingThePair(
        bool touchingTheCart)
    {
        var session = Scenario([Hauler], [Leech, Leech]).WithMap(HaulerLeechMap).Start();
        var peerB = session.Peer(B);
        var hauler = Play.EntityOf<Unit>(peerB, A, Hauler);
        var cart = CartOf(peerB, A);
        var leeches = peerB.Game.Entities.All.OfType<Unit>().Where(unit => unit.Blueprint.Id.Equals(Leech)).ToList();
        var leech = leeches[0];

        HaulerMovesOffItsCart(session, hauler);
        SeizeBeside(session, leech, hauler, touchingTheCart ? cart : hauler);

        foreach (var peer in session.Peers)
        {
            var seizing = (Unit)peer.Game.Entities.GetById(leech.InstanceId)!;
            var seized = Play.EntityOf<Unit>(peer, A, Hauler);
            seizing.PrimaryPosition.Should().Be(seized.PrimaryPosition, "the leech stands on the hauler, not the cart");
            seized.Behaviours.OfType<Tether>().Single().Source.Should().Be(seizing);
            CartOf(peer, A).Behaviours.OfType<Tether>().Single().Source.Should().Be(seized, "it still follows the hauler");
            OccupationFindings(peer).Should().BeEmpty();
        }

        var preview = ((Unit)cart.AimedAt).Vitals.PreviewAttack(leeches[1], AttackType.Melee);
        preview.Select(each => each.Entity.InstanceId).Should().Equal([hauler.InstanceId, leech.InstanceId],
            "a hit on the cart is the hauler's, shared with the leech on it");
        var before = (Hauler: hauler.Stats.Health!.CurrentAmount, Leech: leech.Stats.Health!.CurrentAmount);
        SeizeBeside(session, leeches[1], hauler, cart);
        foreach (var peer in session.Peers)
        {
            peer.Game.Movement.BodyOf(Play.EntityOf<Unit>(peer, A, Hauler)).Members.Should()
                .HaveCount(2, "a touch on a seized hauler's cart seizes nothing");
            Play.EntityOf<Unit>(peer, A, Hauler).Stats.Health!.CurrentAmount.Should()
                .Be(before.Hauler - preview[0].Damage, "the touch on the cart lands on the hauler, once");
            ((Unit)peer.Game.Entities.GetById(leech.InstanceId)!).Stats.Health!.CurrentAmount.Should()
                .Be(before.Leech - preview[1].Damage, "and on the leech through it, once");
        }

        Play.EndTurnOf(session, leeches[1]);
        Play.UntilInAction(session, leech);
        var cartAt = CartOf(peerB, A).PrimaryPosition;
        var away = peerB.Game.Movement.GetMoveTargets(leech)
            .MaxBy(target => Distance(target.Position, cartAt))!.Position;
        Move(session, leech, away).IsValid.Should().BeTrue();
        var path = session.Log.OfType<LowAgeCore.UnitMovedAlongPathEvent>().Last().Path.ToList();

        foreach (var peer in session.Peers)
        {
            var seized = Play.EntityOf<Unit>(peer, A, Hauler);
            seized.PrimaryPosition.Should().Be(away, "the pair moved as one");
            MultipurposePathfinding.Follower.FootprintDistance(CartOf(peer, A).PrimaryPosition, 1,
                seized.PrimaryPosition, 1).Should().Be(1, "the cart followed the hauler, within its leash");
            OccupationFindings(peer).Should().BeEmpty();
        }

        path.Should().NotContain(AnyPoint(peerB, leech, cartAt).Id, "the pair doesn't pass over the cart");
    }

    [Fact]
    public void F28_AHaulerSharingItsTileWithItsCart_ShouldBeSeized_TheCartMovingOffOnceThePairMoves()
    {
        var session = Scenario([Hauler], [Leech]).WithMap(HaulerLeechMap).Start();
        var peerB = session.Peer(B);
        var hauler = Play.EntityOf<Unit>(peerB, A, Hauler);
        var leech = Play.EntityOf<Unit>(peerB, B, Leech);
        CartOf(peerB, A).PrimaryPosition.Should().Be(hauler.PrimaryPosition, "the cart is born on the hauler's tile");

        SeizeBeside(session, leech, hauler);

        foreach (var peer in session.Peers)
        {
            var seized = Play.EntityOf<Unit>(peer, A, Hauler);
            peer.Game.Entities.GetById(leech.InstanceId)!.PrimaryPosition.Should().Be(seized.PrimaryPosition,
                "the leech lands on the hauler's tile, its cart still there too");
            peer.Game.Movement.BodyOf(seized).Members.Should().HaveCount(2);
            OccupationFindings(peer).Should().BeEmpty();
        }

        Play.EndTurnOf(session, leech);
        Play.UntilInAction(session, leech);
        var to = peerB.Game.Movement.GetMoveTargets(leech)
            .First(point => point.Position.Equals(leech.PrimaryPosition) is false).Position;
        Move(session, leech, to).IsValid.Should().BeTrue();

        foreach (var peer in session.Peers)
        {
            var seized = Play.EntityOf<Unit>(peer, A, Hauler);
            seized.PrimaryPosition.Should().Be(to);
            MultipurposePathfinding.Follower.FootprintDistance(CartOf(peer, A).PrimaryPosition, 1,
                seized.PrimaryPosition, 1).Should().Be(1, "the cart moved off the pair, within its leash");
            OccupationFindings(peer).Should().BeEmpty();
        }
    }

    [Fact]
    public void F28_APairDraggingACart_ShouldBePushedTogether_TheCartFollowingTheHauler()
    {
        var session = Scenario([Hauler, Ram], [Leech]).WithMap(PushMap).Start();
        var peerA = session.Peer(A);
        var hauler = Play.EntityOf<Unit>(peerA, A, Hauler);
        var leech = Play.EntityOf<Unit>(session.Peer(B), B, Leech);
        var ram = Play.EntityOf<Unit>(peerA, A, Ram);
        HaulerMovesOffItsCart(session, hauler);
        SeizeBeside(session, leech, hauler);
        Play.EndTurnOf(session, leech);
        Play.UntilInAction(session, leech);
        var awayFromTheRam = session.Peer(B).Game.Movement.GetMoveTargets(leech)
            .MaxBy(point => Distance(point.Position, ram.PrimaryPosition))!.Position;
        Move(session, leech, awayFromTheRam).IsValid.Should().BeTrue();
        var haulerAt = hauler.PrimaryPosition;
        var cartAt = CartOf(peerA, A).PrimaryPosition;
        var away = new Vector2Int(Math.Sign(haulerAt.X - cartAt.X), Math.Sign(haulerAt.Y - cartAt.Y));
        Play.UntilInAction(session, ram);

        peerA.LocalPlayer.UseTarget((Target)ram.GetAbility(Shockwave)!, peerA.Game.Map!.Grid.GetHighestTile(cartAt),
            null).Message.Should().BeNullOrEmpty();
        Play.EndTurnOf(session, ram);

        foreach (var peer in session.Peers)
        {
            var pushed = Play.EntityOf<Unit>(peer, A, Hauler);
            pushed.PrimaryPosition.Should().Be(haulerAt + away, "the shockwave found the leech, and the pair went");
            peer.Game.Entities.GetById(leech.InstanceId)!.PrimaryPosition.Should().Be(pushed.PrimaryPosition);
            CartOf(peer, A).PrimaryPosition.Should().Be(haulerAt, "the cart followed the hauler onto the tile it left");
            OccupationFindings(peer).Should().BeEmpty();
        }
    }

    /// <summary>Faction A's hauler on the left, faction B's leeches on the right.</summary>
    private const string HaulerLeechMap = """
        ............
        ...00..11...
        ...00..11...
        ............
        ............
        ............
        """;

    [Fact]
    public void F29_AGameWithAPairAndAChain_ShouldContinueFromItsSave_TheBodyStillOne()
    {
        var session = Scenario([Hauler], [Leech]).WithMap(HaulerLeechMap).Start();
        var peerB = session.Peer(B);
        var hauler = Play.EntityOf<Unit>(peerB, A, Hauler);
        var leech = Play.EntityOf<Unit>(peerB, B, Leech);
        HaulerMovesOffItsCart(session, hauler);
        SeizeBeside(session, leech, hauler);
        Play.EndTurnOf(session, leech);
        var save = LowAgeCore.Save.Of(peerB.Game, SaveReplay.Serializer.Serialize, "test", DateTimeOffset.UtcNow);

        var continued = Scenario([Hauler], [Leech]).WithMap(HaulerLeechMap).Continuing(save).Start();
        var peer = continued.Peer(B);
        var continuedLeech = Play.EntityOf<Unit>(peer, B, Leech);
        var continuedHauler = Play.EntityOf<Unit>(peer, A, Hauler);
        continuedLeech.PrimaryPosition.Should().Be(continuedHauler.PrimaryPosition);
        peer.Game.Movement.BodyOf(continuedLeech).Members.Should().HaveCount(2);

        Play.UntilInAction(continued, continuedLeech);
        var target = peer.Game.Movement.GetMoveTargets(continuedLeech)
            .First(point => point.Position.Equals(continuedLeech.PrimaryPosition) is false).Position;
        Move(continued, continuedLeech, target).IsValid.Should().BeTrue();
        foreach (var each in continued.Peers)
        {
            Play.EntityOf<Unit>(each, A, Hauler).PrimaryPosition.Should().Be(target, "the pair still moves as one");
            OccupationFindings(each).Should().BeEmpty();
        }
    }

    /// <summary>
    /// The hauler moves a tile right in its action, its cart staying on the tile it was born on (a tile behind it).
    /// </summary>
    private static void HaulerMovesOffItsCart(Session session, Unit hauler)
    {
        Play.UntilInAction(session, hauler);
        Move(session, hauler, hauler.PrimaryPosition + Vector2Int.Right).IsValid.Should().BeTrue();
        Play.EndTurnOf(session, hauler);
    }

    /// <summary>
    /// The leech moves beside the unit (to the closest tile it can reach and from which it reaches the one aimed at, the
    /// unit itself by default) in its action and touches the one aimed at, within the turn and the next ones.
    /// </summary>
    internal static void SeizeBeside(Session session, Unit leech, Unit prey, LowAgeCore.Entity? aimedAt = null)
    {
        aimedAt ??= prey;
        var peer = session.Peer(leech.Player);
        leech = (Unit)peer.Game.Entities.GetById(leech.InstanceId)!;
        for (var turn = 0; turn < 5; turn++)
        {
            Play.UntilInAction(session, leech);
            if (Beside(leech.PrimaryPosition))
                break;

            var targets = peer.Game.Movement.GetMoveTargets(leech).Where(point => point.IsLowGround).ToList();
            var beside = targets.Where(point => Beside(point.Position))
                .MinBy(point => Distance(point.Position, leech.PrimaryPosition));
            if (beside is not null)
            {
                Move(session, leech, beside.Position).IsValid.Should().BeTrue();
                break;
            }

            Move(session, leech, targets.MinBy(point => Distance(point.Position, aimedAt.PrimaryPosition))!.Position)
                .IsValid.Should().BeTrue($"{leech} gets closer to {aimedAt}");
            Play.EndTurnOf(session, leech);
        }

        Beside(leech.PrimaryPosition).Should().BeTrue($"{leech} got beside {aimedAt}");
        peer.LocalPlayer.RequestAttack(leech, aimedAt, AttackType.Melee).Message.Should().BeNullOrEmpty();
        session.Run();

        bool Beside(Vector2Int position) => MultipurposePathfinding.Follower.FootprintDistance(position, leech.Size.X,
            aimedAt.PrimaryPosition, aimedAt.Size.X) == 1;
    }

    /// <summary>The leech touches the unit in melee, its attack accepted.</summary>
    internal static void Touch(Session session, Unit leech, Unit prey)
    {
        session.Peer(leech.Player).LocalPlayer.RequestAttack(leech, prey, AttackType.Melee).Message.Should()
            .BeNullOrEmpty();
        session.Run();
    }

    private static IEnumerable<LowAgeRunner.BotFinding> OccupationFindings(Peer peer)
        => LowAgeRunner.BotChecks.Check(peer.Game).Where(finding => finding.Kind.StartsWith("Occupation")
                                                                    || finding.Kind.StartsWith("Position"));

    //   0123456789012
    // 0 CC....fffff..    B's core C (vision 5) sees some of A's fighters f; its sounder S (vision 2) reaches 8 tiles, so
    // 1 CC...........    some of them in the fog too, not the farthest
    // 2 S............
    private static ScenarioBuilder SounderScenario(bool researchEnabled)
        => Scenario([Fighter, Fighter, Fighter, Fighter, Fighter], [GameplayTestBlueprint.Core, Sounder])
            .WithOptions(new GameOptions(DeterministicInitiative: true, UseLineOfSight: false,
                ResearchEnabled: researchEnabled))
            .WithMap("""
                11....00000..
                11...........
                11...........
                """);

    private static List<Doodad> Doodads(Peer peer, DoodadId id) => peer.Game.Entities.All.OfType<Doodad>()
        .Where(doodad => doodad.Blueprint.Id.Equals(id)).ToList();

    private static HashSet<Vector2Int> SeenBy(Peer peer, Player player) => IterateVector2Int
        .Positions(peer.Game.Map!.Size).Where(at => peer.Game.Map.Grid.GetTile(at, false)!.IsVisibleTo(player)).ToHashSet();

    [Theory]
    [InlineData("test-fighter", 1)]
    [InlineData("test-brute", 2)]
    [InlineData("test-ram", 3)]
    public void F41_AnEnemyOfAnySize_ShouldBeLocatedByOneMark_InTheMiddleOfItsFootprint(string enemy, int size)
    {
        var session = Scenario([new UnitId(enemy)], [GameplayTestBlueprint.Core, Sounder])
            .WithOptions(new GameOptions(DeterministicInitiative: true, UseLineOfSight: false))
            .WithMap("""
                11...000..
                11...000..
                11...000..
                """).Start();

        Play.Turn(session);

        foreach (var peer in session.Peers)
        {
            var unit = Play.EntityOf<Unit>(peer, A, new UnitId(enemy));
            unit.Size.Should().Be(new Vector2Int(size, size));
            var echo = Doodads(peer, Echo).Should().ContainSingle().Subject;
            unit.OccupyingPositions.Should().Contain(echo.PrimaryPosition, "it is on a whole tile for the rules");
            var middle = (size - 1) / 2f;
            var (x, y) = echo.OffsetToMiddleOfCreatedOn!.Value;
            (echo.PrimaryPosition.X + x, echo.PrimaryPosition.Y + y).Should()
                .Be((unit.PrimaryPosition.X + middle, unit.PrimaryPosition.Y + middle));
        }
    }

    [Fact]
    public void F41_TwoListeners_ShouldLocateAnEnemyWithOneMark()
    {
        var session = Scenario([Fighter], [GameplayTestBlueprint.Core, Sounder, Sounder])
            .WithOptions(new GameOptions(DeterministicInitiative: true, UseLineOfSight: false))
            .WithMap("""
                111...0.
                111.....
                """).Start();

        Play.Turn(session);

        foreach (var peer in session.Peers)
            Doodads(peer, Echo).Should().ContainSingle("a team has only one of it on a tile").Which.PrimaryPosition.Should()
                .Be(Play.EntityOf<Unit>(peer, A, Fighter).PrimaryPosition);
    }

    [Fact]
    public void F40_ASoundedTile_ShouldBeSeenWithThoseAdjacent_ThroughTheNextPlanningPhase()
    {
        var session = SounderScenario(researchEnabled: true).Start();
        var peerB = session.Peer(B);
        var sounder = Play.Own(peerB, Sounder);
        Play.UntilInAction(session, sounder);
        var before = SeenBy(peerB, B);
        var centre = new Vector2Int(8, 1);
        var area = Footprint(new Vector2Int(7, 0), 3).ToHashSet();
        before.Should().NotIntersectWith(area, "all of it is in the fog");

        peerB.LocalPlayer.UseTarget((Target)sounder.GetAbility(Sound)!, peerB.Game.Map!.Grid.GetTile(centre, false), null)
            .Message.Should().BeNullOrEmpty();
        Play.EndTurnOf(session, sounder);

        foreach (var peer in session.Peers)
        {
            Doodads(peer, Ping).Should().ContainSingle();
            SeenBy(peer, B).Should().BeEquivalentTo(before.Union(area));
        }

        var save = LowAgeCore.Save.Of(peerB.Game, SaveReplay.Serializer.Serialize, "test", DateTimeOffset.UtcNow);
        foreach (var played in new[] { session, SounderScenario(researchEnabled: true).Continuing(save).Start() })
        {
            Play.PlayActionPhase(played);
            foreach (var peer in played.Peers)
            {
                peer.Game.Turns.CurrentPhase.Should().Be(TurnPhase.Planning);
                Doodads(peer, Ping).Should().ContainSingle();
                SeenBy(peer, B).Should().Contain(area, "through the planning phase");
            }

            Play.EndPlanningPhase(played);
            foreach (var peer in played.Peers)
            {
                Doodads(peer, Ping).Should().BeEmpty();
                SeenBy(peer, B).Should().NotIntersectWith(area, "gone as the action phase starts");
            }
        }
    }

    //   0123456789
    // 0 CC.^......    B's core C and sounder S west of a mountain ridge ^, A's core K and another mountain on the
    // 1 CC.^..KK..    sounded tiles east of it: all nine are seen, also behind the core and the mountains, which block
    // 2 S..^..KK..    what the units see themselves
    // 3 ...^....^.
    [Fact]
    public void F40_SoundedTiles_ShouldBeSeen_WhateverStandsInTheWay()
    {
        var session = Scenario([GameplayTestBlueprint.Core], [GameplayTestBlueprint.Core, Sounder])
            .WithOptions(new GameOptions(DeterministicInitiative: true, UseLineOfSight: true))
            .WithMap("""
                11.^......
                11.^..00..
                11.^..00..
                ...^....^.
                """).Start();
        var peerB = session.Peer(B);
        var sounder = Play.Own(peerB, Sounder);
        Play.UntilInAction(session, sounder);
        var area = Footprint(new Vector2Int(6, 1), 3).ToHashSet();
        SeenBy(peerB, B).Should().Contain(new Vector2Int(2, 1)).And.NotContain(new Vector2Int(4, 1),
            "within its core's vision, but behind the ridge").And.NotIntersectWith(area);

        peerB.LocalPlayer.UseTarget((Target)sounder.GetAbility(Sound)!,
            peerB.Game.Map!.Grid.GetTile(new Vector2Int(7, 2), false), null).Message.Should().BeNullOrEmpty();
        Play.EndTurnOf(session, sounder);

        foreach (var peer in session.Peers)
        {
            SeenBy(peer, B).Should().Contain(area).And.NotContain(new Vector2Int(5, 2), "only the sounded tiles");
            peer.Game.Vision.IsVisibleTo(Play.EntityOf<Structure>(peer, A, GameplayTestBlueprint.Core), B).Should()
                .BeTrue();
        }
    }

    [Fact]
    public void F40_ATileUpOnARampart_ShouldBeSoundedWithThoseAdjacentDownAroundIt()
    {
        var session = Scenario([Yard, Leader, Sounder], [Brute]).WithMap(FortField).Start();
        var peerA = session.Peer(A);
        var top = new Vector2Int(5, 4);
        RaiseOn(peerA, Rampart, top);
        Play.EndPlanningPhase(session);
        var sounder = Play.Own(peerA, Sounder);
        Play.UntilInAction(session, sounder);
        var area = Footprint(new Vector2Int(4, 3), 3).ToHashSet();
        foreach (var peer in session.Peers)
        foreach (var at in area)
            peer.Game.Map!.Grid.GetTile(at, false)!.ClearVisibleToPlayers();

        peerA.LocalPlayer.UseTarget((Target)sounder.GetAbility(Sound)!, peerA.Game.Map!.Grid.GetTile(top, true), null)
            .Message.Should().BeNullOrEmpty();
        Play.EndTurnOf(session, sounder);

        foreach (var peer in session.Peers)
        {
            Doodads(peer, Ping).Should().ContainSingle().Which.IsOnHighGround.Should().BeTrue();
            SeenBy(peer, A).Should().Contain(area);
            BotChecks.Check(peer.Game).Select(finding => finding.Kind).Should().NotContain(kind => kind.StartsWith("Position"));
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void F41_EnemiesAround_ShouldBeLocatedInTheFog_ForTheListenersSideOnly_AnewEachPlanningPhase(
        bool researchEnabled)
    {
        var session = SounderScenario(researchEnabled).Start();
        var (peerA, peerB) = (session.Peer(A), session.Peer(B));
        if (researchEnabled)
        {
            foreach (var peer in session.Peers)
                Doodads(peer, Echo).Should().BeEmpty("nothing before the research");
            GainResearch(session, B, Medicine);
        }

        Play.Turn(session);
        var reach = ((Passive)Play.Own(peerB, Sounder).GetAbility(Listen)!).GetTargetPositions().ToHashSet();
        var fighters = peerB.Game.Entities.All.OfType<Unit>().Where(unit => unit.Player.Equals(A))
            .Select(unit => unit.PrimaryPosition).ToList();
        var located = fighters.Where(reach.Contains).ToList();
        located.Count.Should().BeLessThan(fighters.Count, "the farthest is too far");
        var hidden = located.Except(SeenBy(peerB, B)).ToList();
        hidden.Should().NotBeEmpty().And.HaveCountLessThan(located.Count, "some are seen, some not");
        foreach (var peer in session.Peers)
        {
            var echoes = Doodads(peer, Echo);
            echoes.Select(echo => echo.PrimaryPosition).Should().BeEquivalentTo(located);
            echoes.Where(echo => peer.Game.Vision.IsVisibleTo(echo, B)).Select(echo => echo.PrimaryPosition).Should()
                .BeEquivalentTo(hidden, "the others' tiles aren't in the fog");
            echoes.Should().NotContain(echo => peer.Game.Vision.IsVisibleTo(echo, A), "never by the enemy");
        }
        peerA.LocalPlayer.Sees(Doodads(peerA, Echo)[0]).Should().BeFalse();
        peerB.LocalPlayer.Sees(UnitAt(peerB, hidden[0])).Should().BeFalse("where it is is shown, not the unit");

        var save = LowAgeCore.Save.Of(peerB.Game, SaveReplay.Serializer.Serialize, "test", DateTimeOffset.UtcNow);
        foreach (var played in new[] { session, SounderScenario(researchEnabled).Continuing(save).Start() })
        {
            var fighter = UnitAt(played.Peer(A), hidden[0]);
            var to = hidden[0] + new Vector2Int(0, 2);
            Play.UntilInAction(played, fighter);
            Move(played, fighter, to).Message.Should().BeNullOrEmpty();
            foreach (var peer in played.Peers)
                Doodads(peer, Echo).Select(echo => echo.PrimaryPosition).Should()
                    .BeEquivalentTo(located, "where it was, through the action phase");

            Play.PlayActionPhase(played);
            foreach (var peer in played.Peers)
                Doodads(peer, Echo).Select(echo => echo.PrimaryPosition).Should()
                    .BeEquivalentTo(located.Except([hidden[0]]).Append(to), "anew");
        }
    }

    [Fact]
    public void F42_AChainOfMasts_ShouldCarryTheCurrent_GoDarkBehindACut_AndComeBack_InAContinuedGameToo()
    {
        ScenarioBuilder Field() => Scenario([Yard, Dynamo, Fighter], [Fighter]).WithMap(FortField);
        var session = Field().Start();
        var peerA = session.Peer(A);
        var masts = new List<Vector2Int>();
        for (var i = 0; i < 3; i++)
        {
            var at = FarthestPowered(peerA);
            RaiseOn(peerA, Mast, at);
            Play.EndPlanningPhase(session);
            masts.Add(at);
            Play.PlayActionPhase(session);
        }

        Lit(session).Should().Equal(true, true, true);
        var whole = Powered(session.Peer(B));
        whole.Should().Contain(masts[2]);

        peerA.LocalPlayer.UseTarget((Target)Play.Own(peerA, Fighter).GetAbility(Smite)!, null,
            Play.EntityOf<Structure>(peerA, A, Mast, masts[0])).Message.Should().BeNullOrEmpty("A smites its own mast");
        Play.EndPlanningPhase(session);

        Lit(session).Should().Equal([false, false], "everything behind the cut went dark at once");
        Powered(peerA).Should().NotContain(masts[1]).And.NotContain(masts[2]);

        var save = LowAgeCore.Save.Of(peerA.Game, SaveReplay.Serializer.Serialize, "test", DateTimeOffset.UtcNow);
        var continued = Field().Continuing(save).Start();
        Lit(continued).Should().Equal(false, false);
        Play.PlayActionPhase(continued);
        RaiseOn(continued.Peer(A), Mast, masts[0]);
        Play.EndPlanningPhase(continued);
        Lit(continued).Should().Equal([true, true, true], "the line is whole again");
        Powered(continued.Peer(A)).Should().BeEquivalentTo(whole);
        return;

        static IReadOnlySet<Vector2Int> Powered(Peer peer) => peer.Game.Map!.Grid.MaskedPositions(Current, A.Team);

        static Vector2Int FarthestPowered(Peer peer) => Powered(peer)
            .Where(at => peer.Game.Map!.Grid.GetHighestTile(at)!.IsOccupied() is false)
            .OrderByDescending(at => at.X + at.Y).ThenBy(at => at.X).First();

        // The same on every peer: which of the masts provide, from the dynamo out
        List<bool> Lit(Session of) => of.Peers.Select(peer => peer.Game.Entities.All.OfType<Structure>()
                .Where(structure => structure.Blueprint.Id.Equals(Mast))
                .OrderBy(structure => masts.IndexOf(structure.PrimaryPosition))
                .Select(mast => mast.Behaviours.OfType<LowAgeCore.MaskProvider>().Single().Provides).ToList())
            .Aggregate((one, other) => one.SequenceEqual(other) ? one : []);
    }

    [Fact]
    public void F43_AnAllysCurrent_ShouldPowerMasts_AndBeCarriedOnForBoth()
    {
        var ally = new Player
        {
            Id = B.Id, StableId = B.StableId, Name = B.Name, Faction = B.Faction, Team = A.Team, Ready = true
        };
        var session = new ScenarioBuilder(Content([Yard, GameplayTestBlueprint.Core], [Dynamo, Builder])).WithPlayers(A, ally).WithMap("""
            ........
            .00..11.
            .00..11.
            ........
            ........
            """).WithOptions(new GameOptions(UseLineOfSight: false, ResearchEnabled: true)).Start();
        var peerA = session.Peer(A);
        var powered = peerA.Game.Map!.Grid.MaskedPositions(Current, A.Team).ToHashSet();
        var at = powered.Where(position => peerA.Game.Map.Grid.GetHighestTile(position) is { } tile
                                           && tile.IsOccupied() is false && tile.IsVisibleTo(A))
            .OrderBy(position => position.X).ThenBy(position => position.Y).First();

        RaiseOn(peerA, Mast, at);
        Play.EndPlanningPhase(session);

        foreach (var peer in session.Peers)
        {
            Play.EntityOf<Structure>(peer, A, Mast).Behaviours.OfType<LowAgeCore.MaskProvider>().Single().Provides
                .Should().BeTrue("the ally's dynamo reaches it");
            peer.Game.Map!.Grid.MaskedPositions(Current, ally.Team).Should().HaveCountGreaterThan(powered.Count);
        }
    }

    internal static void GainResearch(Session session, Player player, ResearchId research)
    {
        var peer = session.Peer(player);
        var study = (Research)Play.Own(peer, GameplayTestBlueprint.Core).GetAbility(Study)!;
        peer.LocalPlayer.Research(study, research).IsValid.Should().BeTrue();
        for (var turn = 0; turn < 5 && peer.Game.Research.GetResearchByPlayer(player).Contains(research) is false; turn++)
            Play.Turn(session);
        peer.Game.Research.GetResearchByPlayer(player).Should().Contain(research);
    }

    internal static LowAgeCore.ValidationResult Move(Session session, Unit unit, Vector2Int to)
    {
        var peer = session.Peer(unit.Player);
        var target = peer.Game.Movement.GetMoveTargets(unit).FirstOrDefault(point => point.Position.Equals(to)
                                                                                    && point.IsHighGround is false);
        if (target is null)
            return ValidationResult.Invalid($"{to} is not a move target.");

        var result = peer.LocalPlayer.RequestMove(unit, target);
        session.Run();
        return result;
    }

    private static Point AnyPoint(Peer peer, Unit unit, Vector2Int? at = null)
    {
        var position = at ?? unit.PrimaryPosition;
        return peer.Game.Map!.Grid.GetTile(position, false)!.Point!;
    }

    private static Unit UnitAt(Peer peer, Vector2Int position) => peer.Game.Entities.All.OfType<Unit>()
        .Single(unit => unit.PrimaryPosition.Equals(position));

    private static HashSet<Vector2Int> Positions(IEnumerable<Point> points)
        => points.Select(point => point.Position).ToHashSet();

    private static IEnumerable<Vector2Int> Footprint(Vector2Int position, int size)
        => IterateVector2Int.Positions(size, size).Select(offset => position + offset);

    private static float Distance(Vector2Int a, Vector2Int b)
        => MathF.Sqrt(MathF.Pow(a.X - b.X, 2) + MathF.Pow(a.Y - b.Y, 2));
}
