using FluentAssertions;
using LowAgeCommon;
using LowAgeRunner;
using LowAgeTests.Core;
using static LowAgeTests.Runner.GameplayTestBlueprint;

namespace LowAgeTests.Runner;

using LowHighGroundConnector = MultipurposePathfinding.LowHighGroundConnector;
using Point = MultipurposePathfinding.Point;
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
            seen.Movement.CurrentAmount.Should().BeApproximately(3 - MovementRules.DiagonalCost, 0.001f);
            seen.ActionEconomy.CanMove.Should().BeTrue("at least 1 movement is left");
        }

        Move(session, fighter, new Vector2Int(1, 0)).IsValid.Should().BeTrue("a straight step");
        foreach (var peer in session.Peers)
        {
            var seen = Play.EntityOf<Unit>(peer, A, Fighter);
            seen.Movement.CurrentAmount.Should().BeApproximately(2 - MovementRules.DiagonalCost, 0.001f);
            seen.ActionEconomy.CanMove.Should().BeFalse("less than 1 movement is left");
        }

        session.Peer(A).LocalPlayer.RequestMove(fighter, session.Peer(A).Game.Movement.GetMoveTargets(fighter)
            .FirstOrDefault() ?? AnyPoint(session.Peer(A), fighter)).IsValid.Should().BeFalse();

        Play.EndTurnOf(session, fighter);
        Play.UntilInAction(session, fighter);
        fighter.Movement.CurrentAmount.Should().Be(3, "movement is restored the next action phase");
        Move(session, fighter, new Vector2Int(2, 0)).IsValid.Should().BeTrue("into the marsh");
        foreach (var peer in session.Peers)
            Play.EntityOf<Unit>(peer, A, Fighter).Movement.CurrentAmount.Should().Be(1, "a marsh step costs 2");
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
            fighter.Movement.CurrentAmount.Should().Be(fighter.Movement.MaxAmount);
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

        for (var turn = 0; turn < 3 && fighter.IsOnHighGround is false; turn++)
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
            Play.EntityOf<Unit>(peer, A, Fighter).IsOnHighGround.Should().BeTrue("it climbed its tower by the path");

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
            fallen.IsOnHighGround.Should().BeFalse("it fell");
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
            moved.IsOnHighGround.Should().BeFalse();
            moved.Movement.CurrentAmount.Should().BeApproximately(moved.Movement.MaxAmount - 2, 0.0001f,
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
                       ?? targets.FirstOrDefault(point => point.IsHighGround && unit.IsOnHighGround is false)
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
        for (var turn = 0; turn < 6 && (fighter.IsOnHighGround && moundTiles.Contains(fighter.PrimaryPosition)) is false;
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
            onMound.IsOnHighGround.Should().BeTrue("it climbed the enemy's mound");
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
    public void F8_TheReach_ShouldBeWhereTheUnitCouldStandWithItsFullMovement_WhateverIsLeft()
    {
        var session = Scenario([Fighter]).WithMap("""
            0.......
            ........
            ........
            .......1
            """).Start();
        var peerA = session.Peer(A);
        var fighter = Play.EntityOf<Unit>(peerA, A, Fighter);
        Play.UntilInAction(session, fighter);
        var reach = Positions(peerA.Game.Movement.GetReach(fighter));
        Positions(peerA.Game.Movement.GetMoveTargets(fighter)).Should().BeSubsetOf(reach);

        Move(session, fighter, new Vector2Int(1, 0)).IsValid.Should().BeTrue();

        Positions(peerA.Game.Movement.GetMoveTargets(fighter)).Count.Should().BeLessThan(reach.Count,
            "less movement is left");
        Positions(peerA.Game.Movement.GetReach(fighter)).Count.Should().BeGreaterThan(
            Positions(peerA.Game.Movement.GetMoveTargets(fighter)).Count, "the reach is the full movement's");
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

        for (var turn = 0; turn < 6 && CartOf(peerA, A).IsOnHighGround is false; turn++)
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
            cart.IsOnHighGround.Should().BeTrue("it followed the hauler up the path");
            peer.Game.Map!.Grid.GetTile(cart.PrimaryPosition, true)!.GetOccupants().Should().Contain(cart);
            Play.EntityOf<Unit>(peer, A, Hauler).IsOnHighGround.Should().BeTrue();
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
            cart.IsOnHighGround.Should().BeFalse("it dropped with the high ground");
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
            moved.Movement.CurrentAmount.Should().BeApproximately(6 - 5, 0.0001f,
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

    /// <summary>
    /// The leech moves beside the unit in its action and touches it in melee (its attack accepted), within the turn
    /// and the next ones.
    /// </summary>
    private static void Seize(Session session, Unit leech, Unit prey, Vector2Int beside)
    {
        Play.UntilInAction(session, leech);
        if (leech.PrimaryPosition.Equals(beside) is false)
            Move(session, leech, beside).IsValid.Should().BeTrue($"the leech can get to {beside}");
        Touch(session, leech, prey);
    }

    /// <summary>The leech touches the unit in melee, its attack accepted.</summary>
    private static void Touch(Session session, Unit leech, Unit prey)
    {
        session.Peer(leech.Player).LocalPlayer.RequestAttack(leech, prey, AttackType.Melee).Message.Should()
            .BeNullOrEmpty();
        session.Run();
    }

    private static IEnumerable<LowAgeRunner.BotFinding> OccupationFindings(Peer peer)
        => LowAgeRunner.BotChecks.Check(peer.Game).Where(finding => finding.Kind.StartsWith("Occupation")
                                                                    || finding.Kind.StartsWith("Position"));

    private static void GainResearch(Session session, Player player, ResearchId research)
    {
        var peer = session.Peer(player);
        var study = (Research)Play.Own(peer, GameplayTestBlueprint.Core).GetAbility(Study)!;
        peer.LocalPlayer.Research(study, research).IsValid.Should().BeTrue();
        for (var turn = 0; turn < 5 && peer.Game.Research.GetResearchByPlayer(player).Contains(research) is false; turn++)
            Play.Turn(session);
        peer.Game.Research.GetResearchByPlayer(player).Should().Contain(research);
    }

    private static LowAgeCore.ValidationResult Move(Session session, Unit unit, Vector2Int to)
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
