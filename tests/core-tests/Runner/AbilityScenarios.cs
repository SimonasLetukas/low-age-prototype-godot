using FluentAssertions;
using LowAgeCommon;
using LowAgeRunner;
using LowAgeTests.Core;
using MultipurposePathfinding;
using static LowAgeTests.Runner.GameplayTestBlueprint;

namespace LowAgeTests.Runner;

using Actor = LowAgeCore.Actor;
using Doodad = LowAgeCore.Doodad;
using Entity = LowAgeCore.Entity;
using Instant = LowAgeCore.Instant;
using LowHighGroundConnector = MultipurposePathfinding.LowHighGroundConnector;
using Research = LowAgeCore.Research;
using Structure = LowAgeCore.Structure;
using Target = LowAgeCore.Target;
using Unit = LowAgeCore.Unit;

/// <summary>
/// Scenario section H (testing.md, "Scenario sections and names") (abilities), on the gameplay test blueprint. Build abilities (H5)
/// and multi-turn builds (H10) are in <see cref="PlacementAndBuildingScenarios"/>, research (H4, H12) in
/// <see cref="ResourceAndResearchScenarios"/>.
/// </summary>
public class AbilityScenarios
{
    private const string Field = """
        00....
        00....
        ......
        ......
        ....11
        ....11
        """;

    private static Player A => CoreTestData.Revelators;
    private static Player B => CoreTestData.Uee;

    /// <summary>Faction A's tower, scout and core in the middle of the map, faction B far away.</summary>
    private const string TowerField = """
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
        """;

    [Fact]
    public void H16_ATeleportWithAWait_ShouldHoldTheTile_AndArriveAtTheEndOfTheActionPhase_OnEveryPeer()
    {
        // The builders act after the scouts (lower initiative): the action phase goes on after the scout's action
        var session = Scenario([Tower, Scout, GameplayTestBlueprint.Core, Builder]).WithMap(TowerField).Start();
        var peerA = session.Peer(A);
        var scout = Play.EntityOf<Unit>(peerA, A, Scout);
        var vault = (Target)scout.GetAbility(Vault)!;
        var heights = WalkNextToTheHeights(session, scout);
        var grid = peerA.Game.Map!.Grid;
        var below = grid.GetTile(scout.PrimaryPosition + (scout.PrimaryPosition - heights.Position), false)!;
        var farHeights = HeightsOf(peerA, A)
            .First(tile => Distance(tile.Position, scout.PrimaryPosition) >= 2);
        var tower = grid.GetTile(heights.Position, false)!.GetOccupants().First();

        Play.UntilInAction(session, scout);
        peerA.LocalPlayer.UseTarget(vault, heights, null).Message.Should().Contain("missing research");
        Play.EndTurnOf(session, scout);
        ResearchRope(session);

        Play.UntilInAction(session, scout);
        peerA.LocalPlayer.UseTarget(vault, below, null).Message.Should().Be("Target was not high ground.");
        peerA.LocalPlayer.UseTarget(vault, farHeights, tower).Message.Should()
            .Contain("range", "an ability aimed at tiles ignores the entity hovered with the tile");
        vault.TargetsTiles.Should().BeTrue();
        peerA.LocalPlayer.UseTarget(vault, heights, tower).Message.Should().BeNullOrEmpty();
        tower.TargetedBy.Should().BeEmpty();
        session.Run();
        Play.EndTurnOf(session, scout);
        peerA.Game.Turns.CurrentPhase.Should().Be(TurnPhase.Action, "the builders still act");

        foreach (var peer in session.Peers)
        {
            var waiting = Play.EntityOf<Unit>(peer, A, Scout);
            waiting.Behaviours.Should().ContainSingle(behaviour => behaviour.Blueprint.Id.Equals(Vaulting));
            waiting.IsPointOnHighGround.Should().BeFalse("it arrives at the end of the action phase");
            var reserved = peer.Game.Map!.Grid.GetTile(heights.Position, true)!;
            reserved.Reservation!.For.Should().Be(waiting);
            peer.Game.Map.Pathfinding.CanStandOn(reserved.Point, LowHighGroundConnector.Default, A.Team, 1)
                .Should().BeFalse("no unit can stop on a reserved tile");
            peer.Game.Map.Pathfinding.GetAvailablePoints(PathStep(peer).Position, 5, true,
                    LowHighGroundConnector.Default, A.Team, 1)
                .Should().Contain(point => point.Id == reserved.Point.Id, "units can move through it");
        }

        Play.PlayActionPhase(session);

        foreach (var peer in session.Peers)
        {
            var arrived = Play.EntityOf<Unit>(peer, A, Scout);
            arrived.PrimaryPosition.Should().Be(heights.Position);
            arrived.IsPointOnHighGround.Should().BeTrue();
            arrived.Behaviours.Should().NotContain(behaviour => behaviour.Blueprint.Id.Equals(Vaulting));
            peer.Game.Map!.Reservations.Should().BeEmpty();
            peer.Game.Map.Grid.GetTile(heights.Position, true)!.GetOccupants().Should().Contain(arrived);
        }

        var nextHeights = HeightsOf(peerA, A).First(tile => Distance(tile.Position, heights.Position) == 1f);
        Play.UntilInAction(session, scout);
        peerA.LocalPlayer.UseTarget(vault, nextHeights, null).Message.Should()
            .BeNullOrEmpty("it can vault from high ground too");
        session.Run();
        Play.EndTurnOf(session, scout);
        Play.PlayActionPhase(session);

        foreach (var peer in session.Peers)
            Play.EntityOf<Unit>(peer, A, Scout).PrimaryPosition.Should().Be(nextHeights.Position);
    }

    [Fact]
    public void H16_ASavedGameWithATeleportWaiting_ShouldContinue_AndArrive()
    {
        var session = Scenario([Tower, Scout, GameplayTestBlueprint.Core]).WithMap(TowerField).Start();
        var peerA = session.Peer(A);
        var scout = Play.EntityOf<Unit>(peerA, A, Scout);
        var heights = WalkNextToTheHeights(session, scout);
        ResearchRope(session);
        Play.UntilInAction(session, scout);
        peerA.LocalPlayer.UseTarget((Target)scout.GetAbility(Vault)!, heights, null).Message.Should()
            .BeNullOrEmpty();
        session.Run();
        Play.EndTurnOf(session, scout);
        var save = LowAgeCore.Save.FromJson(LowAgeCore.Save.Of(peerA.Game, SaveReplay.Serializer.Serialize, "", 
            DateTimeOffset.UnixEpoch).ToJson());

        var continued = Scenario([Tower, Scout, GameplayTestBlueprint.Core]).WithMap(TowerField).Continuing(save)
            .Start();
        foreach (var peer in continued.Peers)
            peer.Game.Map!.Grid.GetTile(heights.Position, true)!.Reservation.Should()
                .NotBeNull("the replayed events hold the tile again");
        Play.PlayActionPhase(continued);

        foreach (var peer in continued.Peers)
        {
            Play.EntityOf<Unit>(peer, A, Scout).PrimaryPosition.Should().Be(heights.Position);
            peer.Game.Map!.Reservations.Should().BeEmpty();
        }
    }

    private const string OpenField = """
        .........
        .00......
        .00......
        .......11
        .......11
        .........
        """;

    /// <summary>A free tile both players' archers can spill onto.</summary>
    private static readonly Vector2Int Middle = new(4, 2);

    [Fact]
    public void H17_AnEffectCreatingADoodad_ShouldPutTheSameOneOnEveryPeer_OnePerTile_UntilItsTimeIsUp()
    {
        // The builders act after the archers (lower initiative): the action phase goes on after the spill
        var session = Scenario([Archer, Builder]).WithMap(OpenField).Start();
        var peerA = session.Peer(A);
        var archer = Play.EntityOf<Unit>(peerA, A, Archer);
        var spill = (Target)archer.GetAbility(Spill)!;
        Play.UntilInAction(session, archer);

        spill.TargetsTiles.Should().BeTrue();
        peerA.LocalPlayer.UseTarget(spill, Ground(peerA, new Vector2Int(8, 0)), null).Message.Should()
            .Be("Target must be within the allowed range.");
        SpillOnto(session, A, Middle);

        var puddle = Play.EntityOf<Doodad>(peerA, A, Puddle);
        foreach (var peer in session.Peers)
        {
            var seen = Play.EntityOf<Doodad>(peer, A, Puddle);
            seen.InstanceId.Should().Be(puddle.InstanceId, "every peer draws its id alike");
            seen.PrimaryPosition.Should().Be(Middle);
            seen.Lifecycle.IsCompleted.Should().BeTrue();
            seen.Behaviours.Select(behaviour => behaviour.Blueprint.Id).Should().Equal(PuddleSettling);
            Ground(peer, Middle).GetDoodads().Should().Equal(seen);
            Ground(peer, Middle).IsOccupied().Should().BeFalse("it only covers the tile");
        }

        var peerB = session.Peer(B);
        var archerB = Play.EntityOf<Unit>(peerB, B, Archer);
        Play.UntilInAction(session, archerB);
        peerB.LocalPlayer.UseTarget((Target)archerB.GetAbility(Spill)!, Ground(peerB, Middle), null).Message.Should()
            .Be("There is something in the way already.");

        Play.PlayActionPhase(session);
        foreach (var peer in session.Peers)
            Play.EntityOf<Doodad>(peer, A, Puddle).Behaviours.Select(behaviour => behaviour.Blueprint.Id).Should()
                .Equal([PuddleSettled], "its wait ended with the action phase");

        Play.Turn(session);
        foreach (var peer in session.Peers)
        {
            peer.Game.Entities.All.Should().NotContain(entity => entity is Doodad, "it dried up");
            Ground(peer, Middle).Doodads.Should().BeEmpty();
        }
    }

    [Fact]
    public void H17_AnActionPhaseTarget_ShouldAwaitExecution_UntilTheActionEnds()
    {
        var session = Scenario([Archer, Builder]).WithMap(OpenField).Start();
        var peerA = session.Peer(A);
        var archer = Play.EntityOf<Unit>(peerA, A, Archer);
        var spill = (Target)archer.GetAbility(Spill)!;
        Play.UntilInAction(session, archer);

        peerA.LocalPlayer.UseTarget(spill, Ground(peerA, Middle), null).Message.Should().BeNullOrEmpty();
        session.Run();
        spill.FocusQueue.Should().ContainSingle().Which.Should()
            .Match<TargetFocus>(focus => spill.AwaitsExecution(focus), "it executes when the archer's action ends");

        Play.EndTurnOf(session, archer);
        Play.EntityOf<Doodad>(peerA, A, Puddle).PrimaryPosition.Should().Be(Middle);
        spill.FocusQueue.Should().ContainSingle("it stays queued until the action phase ends").Which.Should()
            .Match<TargetFocus>(focus => spill.AwaitsExecution(focus) == false, "it executed");
    }

    [Fact]
    public void H17_ADoodad_ShouldNotBeCreatedOnHighGround_WhenItsEffectNeedsLowGround()
    {
        var session = Scenario([Tower, Archer, GameplayTestBlueprint.Core]).WithMap(TowerField).Start();
        var peerA = session.Peer(A);
        var archer = Play.EntityOf<Unit>(peerA, A, Archer);
        Play.UntilInAction(session, archer);
        var heights = HeightsOf(peerA, A).MinBy(tile => Distance(tile.Position, archer.PrimaryPosition))!;

        peerA.LocalPlayer.UseTarget((Target)archer.GetAbility(Spill)!, heights, null).Message.Should()
            .Be("Target was not low ground.");
    }

    [Fact]
    public void H18_ADoodad_ShouldBlockNothing_AndNotBeATarget()
    {
        var session = Scenario([Archer, Fighter, Builder]).WithMap(OpenField).Start();
        var peerA = session.Peer(A);
        Play.UntilInAction(session, Play.EntityOf<Unit>(peerA, A, Archer));
        var builder = Play.EntityOf<Unit>(peerA, A, Builder);
        var nextToTheBuilder = new[] { Vector2Int.Right, Vector2Int.Down, Vector2Int.Up, Vector2Int.Left }
            .Select(direction => builder.PrimaryPosition + direction)
            .First(position => Ground(peerA, position) is { } tile && tile.IsOccupied() is false);
        SpillOnto(session, A, nextToTheBuilder);

        Play.UntilInAction(session, builder);
        var fighterB = Play.EntityOf<Unit>(session.Peer(B), B, Fighter);
        var puddleSeenByB = Play.EntityOf<Doodad>(session.Peer(B), A, Puddle);
        peerA.LocalPlayer.RequestMove(builder, Ground(peerA, nextToTheBuilder).Point).IsValid.Should()
            .BeTrue("a unit can stand on it");
        session.Run();
        foreach (var peer in session.Peers)
        {
            Ground(peer, nextToTheBuilder).GetOccupants().Select(unit => unit.InstanceId).Should()
                .Equal([builder.InstanceId], "only the unit occupies the tile");
            Ground(peer, nextToTheBuilder).GetDoodads().Should().ContainSingle();
        }
        puddleSeenByB.CanBeTargetedBy(fighterB, allowSameTeamCombat: true).Message.Should()
            .Be("This cannot be targeted.");

        var back = peerA.Game.Movement.GetMoveTargets(builder).First(point => point.Position.Equals(nextToTheBuilder)
                                                                             is false && point.IsLowGround);
        peerA.LocalPlayer.RequestMove(builder, back).IsValid.Should().BeTrue();
        session.Run();
        Play.PlayActionPhase(session);

        var fighter = Play.EntityOf<Unit>(peerA, A, Fighter);
        peerA.LocalPlayer.UseTarget((Target)fighter.GetAbility(Smite)!, null, Play.EntityOf<Doodad>(peerA, A, Puddle))
            .Message.Should().Be("This cannot be targeted.", "not even by an ability which takes anything");
        var preview = peerA.LocalPlayer.BeginPlacement((LowAgeCore.Build)builder.GetAbility(Construct)!, Marker);
        preview.MoveTo(nextToTheBuilder).Should().BeTrue("a structure can be placed on it");
        peerA.LocalPlayer.ConfirmPlacement(preview).IsValid.Should().BeTrue();
        Play.EndPlanningPhase(session);
        foreach (var peer in session.Peers)
        {
            Ground(peer, nextToTheBuilder).GetOccupants().Should().ContainSingle(entity => entity is Structure);
            Ground(peer, nextToTheBuilder).GetDoodads().Should().ContainSingle();
        }
    }

    [Fact]
    public void H17_ASavedGameWithADoodad_ShouldContinueWithTheSameOne_AndEndItInTime()
    {
        var session = Scenario([Archer]).WithMap(OpenField).Start();
        var peerA = session.Peer(A);
        Play.UntilInAction(session, Play.EntityOf<Unit>(peerA, A, Archer));
        SpillOnto(session, A, Middle);
        var puddle = Play.EntityOf<Doodad>(peerA, A, Puddle);
        Play.PlayActionPhase(session);
        var save = LowAgeCore.Save.FromJson(LowAgeCore.Save.Of(peerA.Game, SaveReplay.Serializer.Serialize, "",
            DateTimeOffset.UnixEpoch).ToJson());

        var continued = Scenario([Archer]).WithMap(OpenField).Continuing(save).Start();
        foreach (var peer in continued.Peers)
            Play.EntityOf<Doodad>(peer, A, Puddle).InstanceId.Should().Be(puddle.InstanceId);

        Play.Turn(continued);
        foreach (var peer in continued.Peers)
            peer.Game.Entities.All.Should().NotContain(entity => entity is Doodad);
    }

    /// <summary>The player's archer, in action, spills onto the tile; its action ends, which executes it.</summary>
    private static void SpillOnto(Session session, Player player, Vector2Int position)
    {
        var peer = session.Peer(player);
        var archer = Play.EntityOf<Unit>(peer, player, Archer);
        peer.LocalPlayer.UseTarget((Target)archer.GetAbility(Spill)!, Ground(peer, position), null).Message.Should()
            .BeNullOrEmpty();
        session.Run();
        Play.EndTurnOf(session, archer);
    }

    private static LowAgeCore.Tile Ground(Peer peer, Vector2Int position)
        => peer.Game.Map!.Grid.GetTile(position, false)!;

    /// <summary>Faction A researches rope at its core (the scout's vault and grapple need it).</summary>
    private static void ResearchRope(Session session)
    {
        var peerA = session.Peer(A);
        var study = (Research)Play.Own(peerA, GameplayTestBlueprint.Core).GetAbility(Study)!;
        if (peerA.Game.Turns.CurrentPhase.Equals(TurnPhase.Planning) is false)
            Play.PlayActionPhase(session);
        peerA.LocalPlayer.Research(study, Rope).IsValid.Should().BeTrue();
        for (var turn = 0; turn < 5 && peerA.Game.Research.GetResearchByPlayer(A).Contains(Rope) is false; turn++)
            Play.Turn(session);
        peerA.Game.Research.GetResearchByPlayer(A).Should().Contain(Rope);
    }

    /// <summary>The high ground tiles of the player's tower that its path doesn't lead to.</summary>
    private static List<LowAgeCore.Tile> HeightsOf(Peer peer, Player owner)
    {
        var tower = Play.EntityOf<Structure>(peer, owner, Tower);
        return tower.OccupyingPositions
            .Select(position => peer.Game.Map!.Grid.GetTile(position, true))
            .OfType<LowAgeCore.Tile>()
            .Where(tile => tile.Point.ConnectedToLowGround is false)
            .ToList();
    }

    private static LowAgeCore.Tile PathStep(Peer peer) => Play.EntityOf<Structure>(peer, A, Tower).OccupyingPositions
        .Select(position => peer.Game.Map!.Grid.GetTile(position, true))
        .OfType<LowAgeCore.Tile>()
        .Single(tile => tile.Point.ConnectedToLowGround);

    /// <summary>
    /// The unit walks onto low ground straight next to its tower's heights (away from the path); returns that heights
    /// tile.
    /// </summary>
    private static LowAgeCore.Tile WalkNextToTheHeights(Session session, Unit unit)
    {
        var peer = session.Peer(unit.Player);
        var tower = Play.EntityOf<Structure>(peer, unit.Player, Tower);
        var heights = HeightsOf(peer, unit.Player);
        var nextTo = heights
            .SelectMany(tile => new[] { Vector2Int.Up, Vector2Int.Down, Vector2Int.Left, Vector2Int.Right }
                .Select(direction => (Heights: tile, Below: tile.Position + direction)))
            .Where(pair => tower.OccupyingPositions.Contains(pair.Below) is false
                           && peer.Game.Map!.Grid.GetTile(pair.Below, false) is not null
                           && peer.Game.Map.Grid.GetTile(pair.Below - (pair.Heights.Position - pair.Below), false)
                               is not null)
            .ToList();

        for (var turn = 0; turn < 5; turn++)
        {
            if (nextTo.FirstOrDefault(pair => pair.Below.Equals(unit.PrimaryPosition)) is { Heights: { } found })
                return found;

            Play.UntilInAction(session, unit);
            var targets = peer.Game.Movement.GetMoveTargets(unit).Where(point => point.IsLowGround).ToList();
            var next = targets.FirstOrDefault(point => nextTo.Any(pair => pair.Below.Equals(point.Position)))
                       ?? targets.MinBy(point => nextTo.Min(pair => Distance(point.Position, pair.Below)))!;
            if (next.Position.Equals(unit.PrimaryPosition) is false)
            {
                peer.LocalPlayer.RequestMove(unit, next).Message.Should().BeNullOrEmpty();
                session.Run();
            }

            Play.EndTurnOf(session, unit);
        }

        throw new InvalidOperationException("The unit didn't get next to its tower's heights.");
    }

    private static float Distance(Vector2Int a, Vector2Int b)
        => MathF.Sqrt(MathF.Pow(a.X - b.X, 2) + MathF.Pow(a.Y - b.Y, 2));

    [Fact]
    public void H15_ATargetedAbilityWhoseTargetIsDestroyed_ShouldNotExecuteAgain_OnAnyPeer()
    {
        var session = Scenario([Leader, Fighter, Marker]).WithMap(Field).Start();
        var peerB = session.Peer(B);
        var smite = (Target)Play.Own(peerB, Fighter).GetAbility(Smite)!;
        peerB.LocalPlayer.UseTarget(smite, null, Play.EntityOf<Structure>(peerB, A, Marker)).IsValid
            .Should().BeTrue();

        // The consistency check compares every peer at each sync point: a second execution diverged them
        for (var turn = 0; turn < 3; turn++)
            Play.Turn(session);

        foreach (var peer in session.Peers)
        {
            peer.Game.Entities.All.Should().NotContain(entity => entity.Blueprint.Id.Equals(Marker)
                                                               && entity.Player.Equals(A));
            var fighter = Play.EntityOf<Actor>(peer, B, Fighter);
            ((Target)fighter.GetAbility(Smite)!).FocusQueue.Should().BeEmpty("the smite is done");
            fighter.ActionEconomy.AbilityActions.Should().Be(1, "the ability action is restored each turn");
        }
    }

    [Fact]
    public void H15_ALoopingTargetedAbilityWhoseTargetIsDestroyed_ShouldStop_AndGiveTheActionBack()
    {
        var session = Scenario([Leader, Builder, Fighter, Marker]).WithMap(Field).Start();
        var peerA = session.Peer(A);
        var peerB = session.Peer(B);
        var builder = Play.Own(peerA, Builder);
        var tend = (Target)builder.GetAbility(Tend)!;
        var marker = Play.EntityOf<Structure>(peerA, A, Marker);
        peerA.LocalPlayer.UseTarget(tend, null, marker).IsValid.Should().BeTrue();
        Play.Turn(session);
        tend.FocusQueue.Should().ContainSingle("tending loops: it goes on every turn");

        var smite = (Target)Play.Own(peerB, Fighter).GetAbility(Smite)!;
        peerB.LocalPlayer.UseTarget(smite, null, Play.EntityOf<Structure>(peerB, A, Marker)).IsValid
            .Should().BeTrue();
        Play.Turn(session);

        peerA.Game.Entities.GetById(marker.InstanceId).Should().BeNull("smitten");
        tend.FocusQueue.Should().BeEmpty("there is nothing left to tend");
        builder.WorkingOn.Should().BeEmpty();
        builder.ActionEconomy.CanUseAbilityAction.Should().BeTrue("its ability action is free again");
    }

    [Fact]
    public void H1_H9_AnAbility_ShouldUseTheAbilityAction_AndWorkOnItUntilExecuted_ThenTheActionIsRestored()
    {
        var session = Scenario([Fighter]).WithMap("0...1").Start();
        var peerA = session.Peer(A);
        var fighter = Play.Own(peerA, Fighter);
        fighter.Abilities.Select(ability => ability.Blueprint.Id).Where(id => id.Equals(InProduction) is false)
            .Should().Equal([Rally, Focus, Frenzy, Venom, Smite, Fury], "in the blueprint's order");
        var rally = (Instant)fighter.GetAbility(Rally)!;

        peerA.LocalPlayer.UseInstant(rally).IsValid.Should().BeTrue();
        fighter.ActionEconomy.AbilityActions.Should().Be(0, "the ability action is used");
        fighter.WorkingOn.Select(working => working.Ability).Should().Equal([rally]);
        rally.FocusQueue.Should().ContainSingle();

        Play.EndPlanningPhase(session);
        foreach (var peer in session.Peers)
            Play.EntityOf<Actor>(peer, A, Fighter).Stats.MeleeAttack!.MaxAmount.Should().Be(5, "rallied");

        Play.PlayActionPhase(session);
        fighter.WorkingOn.Should().BeEmpty("the rally was executed");
        fighter.ActionEconomy.AbilityActions.Should().Be(1, "restored for the new planning phase");
    }

    [Fact]
    public void H9_AnActionTakingBuild_ShouldKeepTheBuilderWorking_UntilDone_AndCancellingRefundsTheAction()
    {
        var session = Scenario([Leader, Builder]).WithMap("""
            s..^..
            .00^..
            s00...
            ......
            ....11
            ....11
            """).Start();
        var peerA = session.Peer(A);
        var builder = Play.Own(peerA, Builder);
        var construct = (LowAgeCore.Build)builder.GetAbility(Construct)!;
        var preview = peerA.LocalPlayer.BeginPlacement(construct, Mine);
        _ = preview.PlacementArea.FirstOrDefault(tile => preview.MoveTo(tile.Position));
        peerA.LocalPlayer.ConfirmPlacement(preview).IsValid.Should().BeTrue();

        for (var turn = 0; turn < 2; turn++)
        {
            Play.Turn(session);
            builder.WorkingOn.Should().ContainSingle("the 3 turn mine isn't done yet");
            builder.ActionEconomy.AbilityActions.Should().Be(0, "the build keeps its action");
        }

        peerA.LocalPlayer.CancelActivations(construct).IsValid.Should().BeTrue();
        builder.WorkingOn.Should().BeEmpty();
        builder.ActionEconomy.AbilityActions.Should().Be(1, "cancelling gives the action back");
    }

    [Fact]
    public void H2_AnInstant_ShouldBeRefusedOutOfPhase_WithoutAction_OnCooldown_AndWaitForItsNonConsumableCost()
    {
        var session = Scenario([Fighter]).WithMap("0...1").Start();
        var peerA = session.Peer(A);
        var peerB = session.Peer(B);
        var fighterA = Play.Own(peerA, Fighter);
        var rally = (Instant)fighterA.GetAbility(Rally)!;

        peerA.LocalPlayer.UseInstant(rally).IsValid.Should().BeTrue();
        peerA.LocalPlayer.UseInstant((Instant)fighterA.GetAbility(Focus)!).Message
            .Should().Be("Ability action is not available.");

        // Faction B has no essence: its focus (10 essence) waits
        var focusB = (Instant)Play.Own(peerB, Fighter).GetAbility(Focus)!;
        peerB.LocalPlayer.UseInstant(focusB).IsValid.Should().BeTrue();
        Play.EndPlanningPhase(session);

        foreach (var peer in session.Peers)
        {
            Play.EntityOf<Actor>(peer, A, Fighter).Stats.MeleeAttack!.MaxAmount.Should().Be(5, "the rally applied");
            Play.EntityOf<Actor>(peer, B, Fighter).Stats.MeleeAttack!.MaxAmount
                .Should().Be(3, "the focus waits for its essence");
        }

        rally.Cooldown.HasCompleted().Should().BeFalse("its cooldown started");
        focusB.FocusQueue.Should().ContainSingle("it is still queued");
        Play.PlayActionPhase(session);

        peerA.LocalPlayer.UseInstant(rally).Message.Should().StartWith(
            "Ability cannot be activated until cooldown completes (remaining: end of 2 action phases");
        peerB.LocalPlayer.CancelActivations(focusB).IsValid.Should().BeTrue();
        focusB.FocusQueue.Should().BeEmpty();
        Play.Own(peerB, Fighter).ActionEconomy.AbilityActions.Should().Be(1, "cancelling refunds the action");
    }

    [Fact]
    public void H7_ACooldown_ShouldCountDownAtTheEndOfEachActionPhase_UntilItsLast()
    {
        var session = Scenario([Fighter]).WithMap("0...1").Start();
        var peerA = session.Peer(A);
        var rally = (Instant)Play.Own(peerA, Fighter).GetAbility(Rally)!;
        peerA.LocalPlayer.UseInstant(rally).IsValid.Should().BeTrue();

        // Executed when turn 1's planning ends: "end of the second action phase" after this one is turn 3's
        var remaining = new List<string>();
        for (var turn = 1; turn <= 3; turn++)
        {
            Play.Turn(session);
            remaining.Add(rally.Cooldown.GetText());
            peerA.LocalPlayer.UseInstant(rally).IsValid.Should().Be(turn == 3, $"in turn {turn + 1}'s planning phase");
        }

        remaining.Should().Equal(["end of 2 action phases", "end of 1 action phases", "end of 0 action phases"]);
    }

    [Fact]
    public void H3_ATargetedAbility_ShouldStayInItsArea_MarkItsTarget_ExecuteAtTheActionEnd_AndRefundWhenCancelled()
    {
        var session = Scenario([Leader, Fighter]).WithMap("00...11").Start();
        var peerA = session.Peer(A);
        var peerB = session.Peer(B);
        var leader = Play.Own(peerA, Leader);
        var hex = (Target)leader.GetAbility(Hex)!;
        var enemy = Play.EntityOf<Unit>(peerA, B, Fighter);

        peerA.LocalPlayer.UseTarget(hex, null, enemy).IsValid.Should().BeTrue();
        enemy.TargetedBy.Should().Contain(hex, "the owner marks the target when activating");
        Play.EntityOf<Unit>(peerB, B, Fighter).TargetedBy.Should().BeEmpty("other peers don't know of it yet");
        peerA.LocalPlayer.CancelActivations(hex).IsValid.Should().BeTrue();
        enemy.TargetedBy.Should().BeEmpty();
        leader.ActionEconomy.AbilityActions.Should().Be(1, "cancelling refunds the action");

        var mend = (Target)leader.GetAbility(Mend)!;
        peerA.LocalPlayer.UseTarget(mend, null, Play.Own(peerA, Fighter)).Message
            .Should().Be("Ability cannot be activated in the current turn phase.", "an action phase ability in planning");
        Play.UntilInAction(session, leader);
        var far = peerA.Game.Entities.All.OfType<Unit>().Where(unit => unit.Player.Equals(B))
            .MaxBy(unit => unit.PrimaryPosition.X)!;
        peerA.LocalPlayer.UseTarget(mend, null, far).Message.Should().Be("Target must be within the allowed range.");

        var fighter = Play.Own(peerA, Fighter);
        peerA.LocalPlayer.UseTarget(mend, null, fighter).IsValid.Should().BeTrue();
        mend.FocusQueue.Should().ContainSingle("it executes when the leader's action ends");
        var beforeActionEnd = session.Log.Count;
        session.Log.OfType<AbilityExecutionRequestedEvent>().Should().NotContain(request => request.AbilityId.Equals(Mend));
        Play.EndTurnOf(session, leader);
        session.Log.Skip(beforeActionEnd).OfType<AbilityExecutionRequestedEvent>()
            .Should().ContainSingle(request => request.AbilityId.Equals(Mend), "executed when the action ended");
    }

    [Fact]
    public void H4_CancellingAResearch_ShouldRefundItsConsumableCost()
    {
        var session = Scenario([GameplayTestBlueprint.Core]).WithMap("""
            00...11
            00...11
            """).Start();
        var peerB = session.Peer(B);
        var study = (Research)Play.Own(peerB, GameplayTestBlueprint.Core).GetAbility(Study)!;
        peerB.LocalPlayer.Research(study, Sharpening).IsValid.Should().BeTrue();
        Play.Stockpile(peerB, B, Material).Should().Be(12);

        peerB.LocalPlayer.CancelActivations(study).IsValid.Should().BeTrue();

        Play.Stockpile(peerB, B, Material).Should().Be(17, "refunded");
        Play.Turn(session);
        foreach (var peer in session.Peers)
            peer.Game.Research.GetResearchByPlayer(B).Should().BeEmpty();
    }

    [Fact]
    public void H6_AnAura_ShouldApplyOnEnter_RemoveOnExit_AndEndWithItsOwner()
    {
        var session = Scenario([Leader, Fighter]).WithMap("""
            00........
            ..........
            ..........
            ........11
            """).Start();
        var peerA = session.Peer(A);
        var fighter = (Unit)Play.Own(peerA, Fighter);
        Dreaded(fighter).Should().BeTrue("its leader's aura covers it");

        Play.UntilInAction(session, fighter);
        peerA.LocalPlayer.RequestMove(fighter, peerA.Game.Movement.GetMoveTargets(fighter)
            .MaxBy(point => point.Position.X + point.Position.Y)!).IsValid.Should().BeTrue();
        session.Run();
        Play.EndTurnOf(session, fighter);
        foreach (var peer in session.Peers)
            Dreaded(Play.EntityOf<Actor>(peer, A, Fighter)).Should().BeFalse("it left the aura (3)");
    }

    [Fact]
    public void H6_TwoSameAuras_ShouldNotRemoveEachOthersEffects_AndAnAuraShouldEndWithItsOwner()
    {
        var session = Scenario([Leader, Fighter, Leader]).WithMap("""
            000.......
            ..........
            ..........
            .......111
            """).Start();
        var peerA = session.Peer(A);
        var fighter = Play.Own(peerA, Fighter);
        var leaders = peerA.Game.Entities.All.OfType<Unit>()
            .Where(unit => unit.Player.Equals(A) && unit.Blueprint.Id.Equals(Leader)).ToList();
        Dreaded(fighter).Should().BeTrue();

        // One leader walks away: the other's aura still covers the fighter
        var leaving = leaders[0];
        Play.UntilInAction(session, leaving);
        peerA.LocalPlayer.RequestMove(leaving, peerA.Game.Movement.GetMoveTargets(leaving)
            .MaxBy(point => point.Position.X + point.Position.Y)!).IsValid.Should().BeTrue();
        session.Run();
        Play.EndTurnOf(session, leaving);
        foreach (var peer in session.Peers)
            Dreaded(Play.EntityOf<Actor>(peer, A, Fighter)).Should().BeTrue("the other leader's aura still covers it");
    }

    [Fact]
    public void H8_Silence_ShouldDisableAbilities_AndRemoveTheAurasEffects_UntilItEnds()
    {
        var session = Scenario([Leader, Fighter]).WithMap("""
            00....
            ......
            ....11
            """).Start();
        var peerA = session.Peer(A);
        var peerB = session.Peer(B);
        Dreaded(Play.Own(peerA, Fighter)).Should().BeTrue();
        peerB.LocalPlayer.UseTarget((Target)Play.Own(peerB, Leader).GetAbility(Hex)!, null,
            Play.EntityOf<Actor>(peerB, A, Leader)).IsValid.Should().BeTrue();

        Play.EndPlanningPhase(session);

        foreach (var peer in session.Peers)
        {
            Play.EntityOf<Actor>(peer, A, Leader).AbilitiesDisabled.Should().BeTrue();
            Dreaded(Play.EntityOf<Actor>(peer, A, Fighter)).Should().BeFalse("the silenced leader's aura is off");
        }

        Play.PlayActionPhase(session);
        peerA.LocalPlayer.UseInstant((Instant)Play.Own(peerA, Leader).GetAbility(Tithe)!).IsValid
            .Should().BeFalse("its abilities are disabled");

        for (var turn = 0; turn < 3 && Play.Own(peerA, Leader).AbilitiesDisabled; turn++)
            Play.Turn(session);
        Play.EndPlanningPhase(session); // auras apply again when the action phase starts

        foreach (var peer in session.Peers)
        {
            Play.EntityOf<Actor>(peer, A, Leader).AbilitiesDisabled.Should().BeFalse("the hex ended");
            Dreaded(Play.EntityOf<Actor>(peer, A, Fighter)).Should().BeTrue("the aura is restored");
        }
    }

    [Fact]
    public void H14_ADestroyedActorsPlannedActivations_ShouldBeCancelled_AndNeverExecute()
    {
        var session = Scenario([Fighter]).WithMap("0...1").Start();
        var peerA = session.Peer(A);
        var peerB = session.Peer(B);
        var fighterA = Play.Own(peerA, Fighter);

        // Faction A has no essence: its focus stays queued (requeued each turn) until it can be paid
        peerA.LocalPlayer.UseInstant((Instant)fighterA.GetAbility(Focus)!).IsValid.Should().BeTrue();
        Play.Turn(session);
        peerB.LocalPlayer.UseTarget((Target)Play.Own(peerB, Fighter).GetAbility(Smite)!, null,
            Play.EntityOf<Actor>(peerB, A, Fighter)).IsValid.Should().BeTrue();
        Play.Turn(session);
        var destroyedAt = session.Log.Count;
        Play.Turn(session);

        foreach (var peer in session.Peers)
            peer.Game.Entities.GetById(fighterA.InstanceId).Should().BeNull();
        session.Log.Skip(destroyedAt).OfType<AbilityExecutionRequestedEvent>()
            .Should().NotContain(request => request.SourceActorId.Equals(fighterA.InstanceId),
                "its planned focus was cancelled");
    }

    [Fact]
    public void H6_AnAurasOwnerKilled_ShouldRemoveItsEffects()
    {
        // The marker carries the dread aura (an aura owner whose death doesn't end the game)
        var session = Scenario([Fighter, Marker]).WithMap("00...11").Start();
        var peerA = session.Peer(A);
        var peerB = session.Peer(B);
        Dreaded(Play.Own(peerA, Fighter)).Should().BeTrue("its marker's aura covers it");

        peerB.LocalPlayer.UseTarget((Target)Play.Own(peerB, Fighter).GetAbility(Smite)!, null,
            Play.EntityOf<Structure>(peerB, A, Marker)).IsValid.Should().BeTrue();
        Play.EndPlanningPhase(session);

        foreach (var peer in session.Peers)
        {
            peer.Game.Entities.All.Should().NotContain(entity => entity.Player.Equals(A)
                                                               && entity.Blueprint.Id.Equals(Marker));
            Dreaded(Play.EntityOf<Actor>(peer, A, Fighter)).Should().BeFalse("its aura's owner was destroyed");
        }
    }

    private static bool Dreaded(Actor actor) => actor.Behaviours.Any(behaviour => behaviour.Blueprint.Id.Equals(
        GameplayTestBlueprint.Dreaded));

    [Fact]
    public void H19_AbilitiesAimedAtTheCart_ShouldLandOnItsHauler_AndTheCartShouldGoWithIt()
    {
        var session = Scenario([GameplayTestBlueprint.Core, Hauler, Fighter, Archer]).WithMap("""
            000.111
            000.111
            000.111
            000.111
            """).Start();
        var peerB = session.Peer(B);
        peerB.LocalPlayer.Research((Research)Play.Own(peerB, GameplayTestBlueprint.Core).GetAbility(Study)!,
            Sharpening).IsValid.Should().BeTrue();
        for (var turn = 0; turn < 3 && peerB.Game.Research.GetResearchByPlayer(B).Count == 0; turn++)
            Play.Turn(session);
        var archer = Play.EntityOf<Unit>(peerB, B, Archer);
        var cart = peerB.Game.Entities.All.OfType<Doodad>().Single(doodad => doodad.Player.Equals(A));

        Play.UntilInAction(session, archer);
        var before = Play.EntityOf<Unit>(peerB, A, Hauler).Stats.Health!.CurrentAmount;
        peerB.LocalPlayer.UseTarget((Target)archer.GetAbility(Strike)!, null, cart).Message.Should().BeNullOrEmpty();
        Play.EndTurnOf(session, archer);
        foreach (var peer in session.Peers)
            Play.EntityOf<Unit>(peer, A, Hauler).Stats.Health!.CurrentAmount.Should()
                .Be(before - 4, "3 ranged + 2 against the armoured hauler, 1 ranged armour");

        var smite = (Target)Play.Own(peerB, Fighter).GetAbility(Smite)!;
        Play.PlayActionPhase(session);
        peerB.LocalPlayer.UseTarget(smite, null, cart).Message.Should().BeNullOrEmpty();
        Play.EndPlanningPhase(session);

        foreach (var peer in session.Peers)
        {
            peer.Game.Entities.All.Should().NotContain(entity => entity.Player.Equals(A)
                                                                 && entity.Blueprint.Id.Equals(Hauler),
                "the smite aimed at the cart destroyed the hauler");
            peer.Game.Entities.GetById(cart.InstanceId).Should().BeNull("the cart goes with its hauler");
        }
    }

    #region Pushes (Force)

    /// <summary>The ram (faction A) in the top left corner, three of faction B's fighters along its right side.</summary>
    private const string RamOnTheLeft = """
        0001....
        0001....
        0001....
        ........
        ........
        """;

    /// <summary>The ram (faction A) in a corner, three of faction B's fighters along one of its sides.</summary>
    public static TheoryData<string, int, int, int, int, int, int> RamSides => new()
    {
        { "0001....\n0001....\n0001....\n........\n........", 0, 0, 3, 0, 1, 0 },
        { "....1000\n....1000\n....1000\n........\n........", 5, 0, 4, 2, -1, 0 },
        { "........\n........\n111.....\n000.....\n000.....\n000.....", 0, 3, 1, 2, 0, -1 },
        { "000.....\n000.....\n000.....\n111.....\n........\n........", 0, 0, 2, 3, 0, 1 }
    };

    [Theory]
    [MemberData(nameof(RamSides))]
    public void H20_TheRam_ShouldShoveEveryUnitAlongTheSideItAimsAt_ATileAway_WithItsMeleeDamage_OnEveryPeer(
        string map, int ramX, int ramY, int aimX, int aimY, int directionX, int directionY)
    {
        var session = Scenario([Ram], [Fighter, Fighter, Fighter]).WithMap(map).Start();
        var peerA = session.Peer(A);
        var ram = Play.EntityOf<Unit>(peerA, A, Ram);
        ram.PrimaryPosition.Should().Be(new Vector2Int(ramX, ramY));
        var before = FightersOf(peerA, B).ToDictionary(fighter => fighter.InstanceId, fighter => fighter.PrimaryPosition);
        var direction = new Vector2Int(directionX, directionY);
        Play.UntilInAction(session, ram);

        UseAt(session, ram, Shove, new Vector2Int(aimX, aimY));

        foreach (var peer in session.Peers)
        {
            Play.EntityOf<Unit>(peer, A, Ram).PrimaryPosition.Should().Be(new Vector2Int(ramX, ramY));
            foreach (var fighter in FightersOf(peer, B))
            {
                fighter.PrimaryPosition.Should().Be(before[fighter.InstanceId] + direction, "pushed a tile away");
                fighter.Stats.Health!.CurrentAmount.Should().Be(10 - 3, "the ram's 3 melee, once");
                fighter.Movement.CurrentAmount.Should().Be(fighter.Movement.MaxAmount
                    + MovementRules.SearchIncrement, "a push spends nothing");
            }
        }
    }

    [Fact]
    public void H20_AnAbilityAllowedAfterMoving_ShouldBeUsedWhereTheMoveEnds_AnotherOfTheSameUnitOnlyAfterAStep()
    {
        var session = Scenario([Brute], [Fighter, Fighter]).WithMap("""
            00..1....
            00..1....
            .........
            .........
            """).Start();
        var peerA = session.Peer(A);
        var brute = Play.EntityOf<Unit>(peerA, A, Brute);
        var grid = peerA.Game.Map!.Grid;
        Play.UntilInAction(session, brute);
        var to = peerA.Game.Movement.GetMoveTargets(brute).First(point => point.Position.Equals(new Vector2Int(2, 0)));
        peerA.LocalPlayer.RequestMove(brute, to).IsValid.Should().BeTrue();
        session.Run();

        brute.ActionEconomy.CanUseAbilityAction.Should().BeTrue("one of its abilities may still be used");
        peerA.LocalPlayer.UseTarget((Target)brute.GetAbility(Quake)!, grid.GetHighestTile(new Vector2Int(5, 1)), null)
            .Message.Should().Contain("after moving");
        UseAt(session, brute, Shove, new Vector2Int(4, 0));

        foreach (var peer in session.Peers)
        {
            FightersOf(peer, B).Select(fighter => fighter.PrimaryPosition).Should()
                .BeEquivalentTo([new Vector2Int(5, 0), new Vector2Int(5, 1)]);
            Play.EntityOf<Unit>(peer, A, Brute).ActionEconomy.CanUseAbilityAction.Should().BeFalse("it was used");
            Play.EntityOf<Unit>(peer, A, Brute).ActionEconomy.CanMeleeAttack.Should().BeFalse("an ability is its action");
        }
    }

    [Fact]
    public void H20_TheSameShove_ShouldAimAlongTheSidesOfAUserOfAnotherSize_TheBrutesTwoTiles()
    {
        var session = Scenario([Brute], [Fighter, Fighter]).WithMap("""
            001....
            001....
            .......
            .......
            """).Start();
        var peerA = session.Peer(A);
        var brute = Play.EntityOf<Unit>(peerA, A, Brute);
        var before = FightersOf(peerA, B).Select(fighter => fighter.PrimaryPosition).ToList();
        before.Should().BeEquivalentTo([new Vector2Int(2, 0), new Vector2Int(2, 1)]);
        var shove = (Target)brute.GetAbility(Shove)!;
        shove.GetTargetPositions().Should().BeEquivalentTo([new Vector2Int(2, 0),
            new Vector2Int(2, 1), new Vector2Int(0, 2), new Vector2Int(1, 2)], "the 2x2's sides within the map");
        var grid = peerA.Game.Map!.Grid;
        shove.IsWithinTargetArea(grid.GetHighestTile(new Vector2Int(2, 1)), null).Should().BeTrue();
        shove.IsWithinTargetArea(grid.GetHighestTile(new Vector2Int(1, 1)), null).Should().BeFalse("its own tile");
        shove.IsWithinTargetArea(grid.GetHighestTile(new Vector2Int(2, 2)), null).Should().BeFalse("a corner");
        Play.UntilInAction(session, brute);

        UseAt(session, brute, Shove, new Vector2Int(2, 1));

        foreach (var peer in session.Peers)
        {
            FightersOf(peer, B).Select(fighter => fighter.PrimaryPosition).Should()
                .BeEquivalentTo([new Vector2Int(3, 0), new Vector2Int(3, 1)]);
            FightersOf(peer, B).Should().AllSatisfy(fighter => fighter.Stats.Health!.CurrentAmount.Should().Be(10 - 4));
        }
    }

    [Fact]
    public void H20_ALargerUnitOnTheSide_ShouldBeHitOnceAndPushedWhole()
    {
        var session = Scenario([Ram], [Brute]).WithMap("""
            00011.......
            00011.......
            000.........
            ............
            """).Start();
        var peerA = session.Peer(A);
        var ram = Play.EntityOf<Unit>(peerA, A, Ram);
        var target = Play.EntityOf<Unit>(peerA, B, Brute);
        target.PrimaryPosition.Should().Be(new Vector2Int(3, 0), "its 2×2 covers two tiles of the ram's side");
        Play.UntilInAction(session, ram);

        UseAt(session, ram, Shove, new Vector2Int(3, 2));

        foreach (var peer in session.Peers)
        {
            var hit = Play.EntityOf<Unit>(peer, B, Brute);
            hit.PrimaryPosition.Should().Be(new Vector2Int(4, 0));
            hit.Stats.Shields!.CurrentAmount.Should().Be(4 - 3, "3 melee and 2 against the armoured, less its 2 armour, once");
            hit.Stats.Health!.CurrentAmount.Should().Be(12);
        }
    }

    [Fact]
    public void H21_AUnitThatCantBePushed_ShouldStayAndTakeMoreDamage_TheBlockerUntouched()
    {
        var session = Scenario([Ram], [Fighter, Fighter, Fighter, Fighter, Fighter]).WithMap("""
            00011
            00011
            0001.
            """).Start();
        var peerA = session.Peer(A);
        var ram = Play.EntityOf<Unit>(peerA, A, Ram);
        FightersOf(peerA, B).Select(fighter => fighter.PrimaryPosition).Should().BeEquivalentTo([new Vector2Int(3, 0),
            new Vector2Int(4, 0), new Vector2Int(4, 1), new Vector2Int(3, 2), new Vector2Int(4, 2)]);
        Play.UntilInAction(session, ram);

        UseAt(session, ram, Shove, new Vector2Int(3, 1));

        foreach (var peer in session.Peers)
        {
            var fighters = FightersOf(peer, B).ToDictionary(fighter => fighter.PrimaryPosition);
            fighters.Should().HaveCount(5, "nobody moved: each one on the side has a unit behind it");
            Health(fighters[new Vector2Int(3, 0)]).Should().Be(10 - 3 - 2, "blocked by a unit: 2 melee more");
            Health(fighters[new Vector2Int(3, 2)]).Should().Be(10 - 3 - 2);
            Health(fighters[new Vector2Int(4, 0)]).Should().Be(10, "what stopped it is untouched");
            Health(fighters[new Vector2Int(4, 2)]).Should().Be(10);
            Health(fighters[new Vector2Int(4, 1)]).Should().Be(10, "not on the side");
        }
    }

    [Theory]
    [InlineData("0001^\n0001.\n0001^", 1)]
    [InlineData("0001\n0001\n0001", 0)]
    public void H21_MountainsAndTheMapsEdge_ShouldStopAPush(string map, int pushed)
    {
        var session = Scenario([Ram], [Fighter, Fighter, Fighter]).WithMap(map).Start();
        var peerA = session.Peer(A);
        var ram = Play.EntityOf<Unit>(peerA, A, Ram);
        Play.UntilInAction(session, ram);

        UseAt(session, ram, Shove, new Vector2Int(3, 1));

        foreach (var peer in session.Peers)
        {
            var fighters = FightersOf(peer, B).ToList();
            fighters.Count(fighter => fighter.PrimaryPosition.X == 4).Should().Be(pushed);
            fighters.Where(fighter => fighter.PrimaryPosition.X == 3)
                .Should().AllSatisfy(fighter => Health(fighter).Should().Be(10 - 3 - 2));
        }
    }

    [Fact]
    public void H21_APushOfTwoTiles_ShouldGoAsFarAsItCan_AndHurtMoreWhoIsStoppedBeforeItsEnd()
    {
        var content = Content([Ram], [Fighter, Fighter, Fighter]);
        var force = content.Effects.OfType<Data.Force>().Single(effect => effect.Id.Equals(new EffectId("test-shove-force")));
        content.Effects[content.Effects.IndexOf(force)] = new Data.Force(force.Id, force.From, 2, force.OnCollisionEffects);
        var session = new ScenarioBuilder(content).WithPlayers(CoreTestData.Revelators, CoreTestData.Uee).WithMap("""
            0001...
            0001.^.
            0001^..
            """).Start();
        var peerA = session.Peer(A);
        var ram = Play.EntityOf<Unit>(peerA, A, Ram);
        Play.UntilInAction(session, ram);

        UseAt(session, ram, Shove, new Vector2Int(3, 1));

        foreach (var peer in session.Peers)
        {
            var fighters = FightersOf(peer, B).ToDictionary(fighter => fighter.PrimaryPosition);
            Health(fighters[new Vector2Int(5, 0)]).Should().Be(10 - 3, "pushed all the way");
            Health(fighters[new Vector2Int(4, 1)]).Should().Be(10 - 3 - 2, "stopped after one tile: hurt more, once");
            Health(fighters[new Vector2Int(3, 2)]).Should().Be(10 - 3 - 2, "stopped at once: hurt as much");
        }
    }

    [Fact]
    public void H21_AUnitTheDamageDestroys_ShouldNotBePushed()
    {
        var session = Scenario([Ram], [Fighter, Fighter, Fighter]).WithMap(RamOnTheLeft).Start();
        var peerA = session.Peer(A);
        var ram = Play.EntityOf<Unit>(peerA, A, Ram);
        Play.UntilInAction(session, ram);
        var doomed = FightersOf(peerA, B).Single(fighter => fighter.PrimaryPosition.Equals(new Vector2Int(3, 1)));
        foreach (var peer in session.Peers)
            ((Unit)peer.Game.Entities.GetById(doomed.InstanceId)!).Stats.Health!.Apply(Change.SetCurrent, 2);

        UseAt(session, ram, Shove, new Vector2Int(3, 1));

        foreach (var peer in session.Peers)
        {
            peer.Game.Entities.GetById(doomed.InstanceId).Should().BeNull("3 melee killed it");
            FightersOf(peer, B).Select(fighter => fighter.PrimaryPosition).Should()
                .BeEquivalentTo([new Vector2Int(4, 0), new Vector2Int(4, 2)]);
        }
    }

    [Fact]
    public void H22_AUnitPushedOntoAnEmber_ShouldBeHurtByIt()
    {
        var session = Scenario([Fighter, Fighter, Fighter, Hauler], [Ram]).WithMap("""
            1110....
            1110....
            1110....
            ...0....
            ........
            """).Start();
        var peerA = session.Peer(A);
        Play.EntityOf<Unit>(peerA, A, Hauler).PrimaryPosition.Should().Be(new Vector2Int(3, 2));
        Steps(session, (4, 1), (5, 0), (6, 0));
        EmberPositions(peerA).Should().Contain(new Vector2Int(4, 1), "the cart moved off it");

        ShoveByTheRam(session, new Vector2Int(3, 1));

        foreach (var peer in session.Peers)
        {
            var fighters = FightersOf(peer, A).ToDictionary(fighter => fighter.PrimaryPosition);
            Health(fighters[new Vector2Int(4, 1)]).Should().Be(10 - 3 - 2, "the ram's 3 melee, then the ember's 2");
            Health(fighters[new Vector2Int(4, 0)]).Should().Be(10 - 3);
        }
    }

    //   01234
    // 0 xxxe_    the ram's shockwave aimed at its own tile (2, 1): each enemy goes away from it, straight or diagonally,
    // 1 xx*e_    unless something stops it (the map's edge, above)
    // 2 xxxe_
    [Fact]
    public void H25_APushFromTheAimedTile_ShouldGoAwayFromIt_StraightOrDiagonally()
    {
        var session = Scenario([Ram], [Fighter, Fighter, Fighter]).WithMap(RamOnTheLeft).Start();
        var peerA = session.Peer(A);
        var ram = Play.EntityOf<Unit>(peerA, A, Ram);
        var fighters = FightersOf(peerA, B).ToDictionary(fighter => fighter.PrimaryPosition, fighter => fighter.InstanceId);
        Play.UntilInAction(session, ram);

        UseAt(session, ram, Shockwave, new Vector2Int(2, 1));

        foreach (var peer in session.Peers)
        {
            Unit Fighter(int y) => (Unit)peer.Game.Entities.GetById(fighters[new Vector2Int(3, y)])!;
            Fighter(0).PrimaryPosition.Should().Be(new Vector2Int(3, 0), "up and right is off the map");
            Health(Fighter(0)).Should().Be(10 - 2, "stopped: 2 melee");
            Fighter(1).PrimaryPosition.Should().Be(new Vector2Int(4, 1));
            Fighter(2).PrimaryPosition.Should().Be(new Vector2Int(4, 3), "diagonally away from the tile's corner");
            Health(Fighter(2)).Should().Be(10);
        }
    }

    /// <summary>Faction B's ram in the corner, faction A's hauler and its cart starting at the ram's corner.</summary>
    private const string HaulerAtTheRam = """
        111.....
        111.....
        111.....
        ...0....
        ........
        ........
        """;

    [Fact]
    public void H23_TheHaulerAndItsCartOnTheSide_ShouldBothBePushed_TheHaulerHurtOnce()
    {
        var session = Scenario([Hauler], [Ram]).WithMap(HaulerAtTheRam).Start();
        var hauler = Steps(session, (3, 2), (3, 1));
        CartPosition(session).Should().Be(new Vector2Int(3, 2));

        ShoveByTheRam(session, new Vector2Int(3, 0));

        foreach (var peer in session.Peers)
        {
            var pushed = Play.EntityOf<Unit>(peer, A, Hauler);
            pushed.PrimaryPosition.Should().Be(new Vector2Int(4, 1));
            CartOf(peer).PrimaryPosition.Should().Be(new Vector2Int(4, 2), "pushed like a unit, within its leash");
            Health(pushed).Should().Be(8 - 4 - EmbersEntered(hauler),
                "3 melee and 2 against the armoured, less 1 armour, once though both were hit");
            EmberPositions(peer).Should().Contain(new Vector2Int(3, 2), "the cart left a flame where it was pushed off");
        }
    }

    [Fact]
    public void H23_TheCartAlone_ShouldBePushedWithinItsLeash_TheHaulerHurt()
    {
        var session = Scenario([Hauler], [Ram]).WithMap(HaulerAtTheRam).Start();
        Steps(session, (3, 2), (3, 1), (4, 1));
        CartPosition(session).Should().Be(new Vector2Int(3, 2));
        var before = Health(Play.EntityOf<Unit>(session.Peer(A), A, Hauler));

        ShoveByTheRam(session, new Vector2Int(3, 1));

        foreach (var peer in session.Peers)
        {
            Play.EntityOf<Unit>(peer, A, Hauler).PrimaryPosition.Should().Be(new Vector2Int(4, 1));
            CartOf(peer).PrimaryPosition.Should().Be(new Vector2Int(4, 2));
            Health(Play.EntityOf<Unit>(peer, A, Hauler)).Should().Be(before - 4, "the cart shares its damage");
        }
    }

    [Fact]
    public void H23_TheCartAlone_ShouldBeStoppedByItsLeash_TheHaulerTakingTheExtraDamageOnce()
    {
        var session = Scenario([Hauler], [Ram]).WithMap(HaulerAtTheRam).Start();
        var hauler = Steps(session, (3, 2), (3, 1), (4, 2), (4, 3));
        Play.EndTurnOf(session, hauler);
        Steps(session, (3, 3), (2, 3));
        CartPosition(session).Should().Be(new Vector2Int(3, 2));
        var before = Health(Play.EntityOf<Unit>(session.Peer(A), A, Hauler));

        ShoveByTheRam(session, new Vector2Int(3, 2));

        foreach (var peer in session.Peers)
        {
            CartOf(peer).PrimaryPosition.Should().Be(new Vector2Int(3, 2), "a tile on, it would be out of its leash");
            Health(Play.EntityOf<Unit>(peer, A, Hauler)).Should().Be(before - 4 - 1, "2 melee more, less 1 armour");
        }
    }

    [Fact]
    public void H23_TheHaulerPushed_ShouldDragItsCart_OnceOutOfItsLeash()
    {
        var session = Scenario([Hauler], [Ram]).WithMap(HaulerAtTheRam).Start();
        var hauler = Steps(session, (3, 2), (3, 1), (4, 2), (4, 3));
        Play.EndTurnOf(session, hauler);
        Steps(session, (3, 3), (2, 3));

        ShoveByTheRam(session, new Vector2Int(2, 3));

        foreach (var peer in session.Peers)
        {
            Play.EntityOf<Unit>(peer, A, Hauler).PrimaryPosition.Should().Be(new Vector2Int(2, 4));
            CartOf(peer).PrimaryPosition.Should().Be(new Vector2Int(2, 3), "it followed onto the tile the hauler left");
            EmberPositions(peer).Should().Contain(new Vector2Int(3, 2));
        }
    }

    [Fact]
    public void H23_TheHaulerAndItsCartBothStopped_ShouldTakeTheExtraDamageOnce()
    {
        var session = Scenario([Hauler], [Ram]).WithMap("""
            111.....
            111.^...
            111.^...
            ...0....
            ........
            ........
            """).Start();
        var hauler = Steps(session, (3, 2), (3, 1));

        ShoveByTheRam(session, new Vector2Int(3, 0));

        foreach (var peer in session.Peers)
        {
            Play.EntityOf<Unit>(peer, A, Hauler).PrimaryPosition.Should().Be(new Vector2Int(3, 1), "a mountain behind");
            CartOf(peer).PrimaryPosition.Should().Be(new Vector2Int(3, 2), "a mountain behind too");
            Health(Play.EntityOf<Unit>(peer, A, Hauler)).Should().Be(8 - 4 - 1 - EmbersEntered(hauler));
        }
    }

    [Theory]
    [InlineData(10)]
    [InlineData(1)]
    public void H24_TheDamagePreviewOfAnAimedAbility_ShouldBeWhatItDoes(int targetHealth)
    {
        var session = Scenario([Archer]).WithMap("0...1").Start();
        var peerA = session.Peer(A);
        var archer = Play.EntityOf<Unit>(peerA, A, Archer);
        var target = Play.EntityOf<Unit>(peerA, B, Archer);
        foreach (var peer in session.Peers)
            Play.EntityOf<Unit>(peer, B, Archer).Stats.Health!.Apply(Change.SetCurrent, targetHealth);

        Play.UntilInAction(session, archer);
        var behavioursBefore = target.Behaviours.Count;
        ((Target)archer.GetAbility(Pierce)!).PreviewDamage(null, target)[target].IsLethal.Should().Be(targetHealth == 1);
        target.Behaviours.Should().HaveCount(behavioursBefore, "a dry run applies no behaviour (Pierce binds too)");
        UseAsPreviewed(session, archer, Pierce, null, target);
        if (targetHealth == 1)
            return;

        Play.UntilInAction(session, archer);
        UseAsPreviewed(session, archer, Drain, null, target);
    }

    [Fact]
    public void H24_TheQuakesDamagePreview_ShouldCountTheHaulerOnce_ThroughItAndItsCart()
    {
        var session = Scenario([Hauler], [Brute]).WithMap("""
            00..11
            00..11
            00..11
            """).Start();
        var peerA = session.Peer(A);
        var peerB = session.Peer(B);
        var hauler = Play.EntityOf<Unit>(peerA, A, Hauler);
        Play.UntilInAction(session, hauler);
        var cartTile = peerA.Game.Map!.Grid.GetTileOf(CartOf(peerA))!;
        var awayFromTheCart = peerA.Game.Movement.GetMoveTargets(hauler).First(point =>
            Math.Max(Math.Abs(point.Position.X - cartTile.Position.X), Math.Abs(point.Position.Y - cartTile.Position.Y)) == 1);
        peerA.LocalPlayer.RequestMove(hauler, awayFromTheCart).IsValid.Should().BeTrue();
        session.Run();
        Play.EndTurnOf(session, hauler);

        var brute = Play.EntityOf<Unit>(peerB, B, Brute);
        Play.UntilInAction(session, brute);
        var tile = peerB.Game.Map!.Grid.GetTileOf(CartOf(peerB))!;
        ((Target)brute.GetAbility(Quake)!).PreviewDamage(tile, null)[Play.EntityOf<Unit>(peerB, A, Hauler)].Damage
            .Should().Be(3, "3 pure, once");
        UseAsPreviewed(session, brute, Quake, tile, null);
    }

    [Fact]
    public void H24_TheDamagePreview_ShouldUseInterceptionsInTurn_AndGiveThemBack()
    {
        var session = Scenario([Brute]).WithMap("""
            0011
            0011
            """).Start();
        var peerA = session.Peer(A);
        var peerB = session.Peer(B);
        peerA.LocalPlayer.UseInstant((Instant)Play.Own(peerA, Brute).GetAbility(Brace)!).IsValid.Should().BeTrue();
        Play.EndPlanningPhase(session);
        var shover = Play.EntityOf<Unit>(peerB, B, Brute);
        Play.UntilInAction(session, shover);
        var target = Play.EntityOf<Unit>(peerB, A, Brute);
        var ward = target.Behaviours.OfType<LowAgeCore.InterceptDamage>().Single();
        var tile = peerB.Game.Map!.Grid.GetHighestTile(new Vector2Int(1, 0))!;

        ((Target)shover.GetAbility(Shove)!).PreviewDamage(tile, null)[target].Damage.Should()
            .Be(2, "each hit intercepted down to 1: the shove's, then the crash's at the map's edge");
        ward.InterceptionsLeft.Should().Be(2, "the preview gave them back");
        UseAsPreviewed(session, shover, Shove, tile, null);
    }

    /// <summary>The hauler (faction A) steps from tile to tile, in its action; it returns the hauler.</summary>
    private static Unit Steps(Session session, params (int X, int Y)[] tiles)
    {
        var peer = session.Peer(A);
        var hauler = Play.EntityOf<Unit>(peer, A, Hauler);
        Play.UntilInAction(session, hauler);
        foreach (var (x, y) in tiles)
        {
            var targets = peer.Game.Movement.GetMoveTargets(hauler);
            var to = targets.SingleOrDefault(point => point.Position.Equals(new Vector2Int(x, y)));
            to.Should().NotBeNull($"the hauler at {hauler.PrimaryPosition} (movement {hauler.Movement.CurrentAmount}) " +
                                  $"can step to ({x}, {y}); it can reach {string.Join(" ", targets.Select(point => point.Position))}");
            peer.LocalPlayer.RequestMove(hauler, to!).IsValid.Should().BeTrue($"the hauler can step to ({x}, {y})");
            session.Run();
        }

        return hauler;
    }

    /// <summary>Embers the hauler walked into so far (none in these scenarios: it moves ahead of its cart).</summary>
    private static int EmbersEntered(Unit hauler) => 0;

    private static void ShoveByTheRam(Session session, Vector2Int at)
    {
        var ram = Play.EntityOf<Unit>(session.Peer(B), B, Ram);
        Play.UntilInAction(session, ram);
        UseAt(session, ram, Shove, at);
    }

    /// <summary>
    /// The user aims the ability at the tile and ends its action (the ability executes then); every actor loses what the
    /// damage preview said before, on every peer.
    /// </summary>
    private static void UseAt(Session session, Unit user, AbilityId ability, Vector2Int at)
        => UseAsPreviewed(session, user, ability, session.Peer(user.Player).Game.Map!.Grid.GetHighestTile(at)!, null);

    /// <summary>As <see cref="UseAt"/>, aimed at a tile or an entity.</summary>
    private static void UseAsPreviewed(Session session, Unit user, AbilityId ability, LowAgeCore.Tile? tile,
        LowAgeCore.Entity? entity)
    {
        var peer = session.Peer(user.Player);
        var target = (Target)user.GetAbility(ability)!;
        var preview = target.PreviewDamage(tile, entity)
            .ToDictionary(pair => pair.Key.InstanceId, pair => pair.Value);
        var vitalsBefore = peer.Game.Entities.All.OfType<Actor>()
            .ToDictionary(actor => actor.InstanceId, actor => (int)actor.Stats.GetCurrentVitals(false));

        peer.LocalPlayer.UseTarget(target, tile, entity).Message.Should().BeNullOrEmpty();
        session.Run();
        Play.EndTurnOf(session, user);

        foreach (var each in session.Peers)
        {
            foreach (var (id, before) in vitalsBefore)
            {
                var actor = each.Game.Entities.GetById(id) as Actor;
                var lost = before - (actor is null ? 0 : (int)actor.Stats.GetCurrentVitals(false));
                var (damage, isLethal) = preview.GetValueOrDefault(id);
                lost.Should().Be(damage, $"the preview said {damage} for {id}");
                (actor is null).Should().Be(isLethal, $"the preview said {(isLethal ? "" : "not ")}lethal for {id}");
            }
        }
    }

    private static IEnumerable<Unit> FightersOf(Peer peer, Player player) => peer.Game.Entities.All.OfType<Unit>()
        .Where(unit => unit.Player.Equals(player) && unit.Blueprint.Id.Equals(Fighter));

    private static int Health(Unit unit) => (int)unit.Stats.Health!.CurrentAmount;

    private static Doodad CartOf(Peer peer) => peer.Game.Entities.All.OfType<Doodad>()
        .Single(doodad => doodad.Blueprint.Id.Equals(Cart));

    private static Vector2Int CartPosition(Session session) => CartOf(session.Peer(A)).PrimaryPosition;

    private static List<Vector2Int> EmberPositions(Peer peer) => peer.Game.Entities.All.OfType<Doodad>()
        .Where(doodad => doodad.Blueprint.Id.Equals(Ember)).Select(doodad => doodad.PrimaryPosition).ToList();

    #endregion

    #region Creating units (CreateEntity)

    /// <summary>Faction A's spawner (2×2) in the corner, faction B's units at the far end.</summary>
    private const string SpawnerField = """
        00......
        00......
        ........
        ........
        .......1
        """;

    [Fact]
    public void H26_AUnitHatchedInThePlanningPhase_ShouldAppearWhenItEnds_Complete_AndActInThatActionPhase()
    {
        var session = Scenario([Spawner], [Fighter]).WithMap(SpawnerField).Start();
        var peerA = session.Peer(A);
        var spawner = Play.EntityOf<Unit>(peerA, A, Spawner);
        var hatch = (Target)spawner.GetAbility(Hatch)!;
        var at = new Vector2Int(2, 1);

        peerA.LocalPlayer.UseTarget(hatch, Ground(peerA, at), null).Message.Should().BeNullOrEmpty();
        session.Run();
        Ground(peerA, at).TargetedBy.Should().Contain(hatch, "its tile is marked while it waits");
        GrubsOf(peerA).Should().BeEmpty("it appears when the planning phase ends");

        Play.EndPlanningPhase(session);
        foreach (var peer in session.Peers)
        {
            var grub = GrubsOf(peer).Should().ContainSingle().Subject;
            grub.PrimaryPosition.Should().Be(at);
            grub.Player.Should().Be(A);
            grub.Lifecycle.IsCompleted.Should().BeTrue();
            Health(grub).Should().Be(7, "complete at once: no build, no cost");
            grub.CreatedBy!.Last.Blueprint.Id.Should().Be(new EffectId("test-hatch-grub"),
                "it keeps the chain that created it");
            grub.ActionsCountedFor.Should().Be(grub, "an actor counts its own actions");
            grub.Behaviours.Should().ContainSingle(behaviour => behaviour.Blueprint.Id.Equals(Withering),
                "its passive was born with it");
            Ground(peer, at).GetOccupants().Should().Contain(grub);
            peer.Game.Turns.CurrentInitiativeQueue.Should().Contain(grub, "it acts in this action phase")
                .And.NotContain(entity => entity.InstanceId == spawner.InstanceId, "hatching was the spawner's action");
        }

        var created = GrubsOf(peerA).Single();
        Play.UntilInAction(session, created);
        Play.EndTurnOf(session, created);
        foreach (var peer in session.Peers)
            Health(GrubsOf(peer).Single()).Should().Be(6, "it decays from its first action");
        Play.PlayActionPhase(session);

        peerA.LocalPlayer.UseTarget(hatch, Ground(peerA, new Vector2Int(2, 0)), null).IsValid.Should()
            .BeFalse("its cooldown lasts until the end of the next action phase");
        Play.Turn(session);
        peerA.LocalPlayer.UseTarget(hatch, Ground(peerA, new Vector2Int(2, 0)), null).Message.Should()
            .BeNullOrEmpty("every other turn");
    }

    /// <summary>Faction A's spawner (2×2) in the corner, a mountain below it, faction B's core next to it.</summary>
    private const string SpawnerNextToACore = """
        0011
        0011
        ^...
        ....
        """;

    [Fact]
    public void H26_AHatch_ShouldBeRefusedWhereTheUnitCantStand_NothingSpent()
    {
        var session = Scenario([Spawner], [GameplayTestBlueprint.Core]).WithMap(SpawnerNextToACore).Start();
        var peerA = session.Peer(A);
        var spawner = Play.EntityOf<Unit>(peerA, A, Spawner);
        var hatch = (Target)spawner.GetAbility(Hatch)!;
        var core = Play.EntityOf<Structure>(peerA, B, GameplayTestBlueprint.Core);
        core.OccupyingPositions.Should().Contain(new Vector2Int(2, 0), "the map leaves it no other room");

        foreach (var (position, what) in new[]
                 { (new Vector2Int(2, 0), "a structure"), (new Vector2Int(0, 2), "a mountain") })
        {
            peerA.LocalPlayer.UseTarget(hatch, peerA.Game.Map!.Grid.GetHighestTile(position), null).Message.Should()
                .Be("There is something in the way already.", what);
            hatch.Cooldown.HasCompleted().Should().BeTrue("nothing spent");
            spawner.WorkingOn.Should().BeEmpty("nothing queued");
        }

        peerA.LocalPlayer.UseTarget(hatch, Ground(peerA, new Vector2Int(1, 2)), null).Message.Should()
            .BeNullOrEmpty("free ground");
        Play.Turn(session);
        Play.Turn(session);
        peerA.LocalPlayer.UseTarget(hatch, Ground(peerA, new Vector2Int(1, 2)), null).Message.Should()
            .Be("There is something in the way already.", "a unit stands there: the grub");
    }

    /// <summary>Faction A's spawner (2×2) in the corner, faction B's builder next to it.</summary>
    private const string SpawnerNextToABuilder = """
        001...
        00....
        ......
        ......
        """;

    [Fact]
    public void H26_AHatchWhoseTileWasTakenByThen_ShouldCreateNothing_StartNoCooldown_AndTellItsPlayerWhy()
    {
        var session = Scenario([Spawner], [Builder]).WithMap(SpawnerNextToABuilder).Start();
        var peerA = session.Peer(A);
        var peerB = session.Peer(B);
        var hatch = (Target)Play.EntityOf<Unit>(peerA, A, Spawner).GetAbility(Hatch)!;
        var at = new Vector2Int(2, 1);

        peerA.LocalPlayer.UseTarget(hatch, Ground(peerA, at), null).Message.Should().BeNullOrEmpty();
        var construct = (LowAgeCore.Build)Play.Own(peerB, Builder).GetAbility(Construct)!;
        var preview = peerB.LocalPlayer.BeginPlacement(construct, Marker);
        preview.MoveTo(at).Should().BeTrue("the tile isn't held while the hatch waits");
        peerB.LocalPlayer.ConfirmPlacement(preview).IsValid.Should().BeTrue();
        var told = RefusalsTold(session);
        Play.EndPlanningPhase(session);

        told.Should().HaveCount(session.Peers.Count).And.OnlyContain(refusal => refusal.Player.Equals(A)
            && refusal.Message.Equals("test-grub couldn't be created: There is something in the way already."));
        foreach (var peer in session.Peers)
        {
            GrubsOf(peer).Should().BeEmpty("the marker was placed there first, when the planning phase ended");
            Ground(peer, at).GetOccupants().Should().ContainSingle(entity => entity is Structure);
        }

        hatch.Cooldown.HasCompleted().Should().BeTrue("its effects didn't run");
        Play.PlayActionPhase(session);
        peerA.LocalPlayer.UseTarget(hatch, Ground(peerA, new Vector2Int(2, 2)), null).Message.Should()
            .BeNullOrEmpty("ready again the next turn");
    }

    /// <summary>Faction A's two spawners (2×2) side by side, faction B far away.</summary>
    private const string TwoSpawners = """
        0000....
        0000....
        ........
        .......1
        """;

    [Fact]
    public void H26_TwoHatchesAtOneTile_ShouldCreateOneUnit_TheSecondStartingNoCooldown()
    {
        var session = Scenario([Spawner, Spawner], [Fighter]).WithMap(TwoSpawners).Start();
        var peerA = session.Peer(A);
        var hatches = peerA.Game.Entities.All.OfType<Unit>().Where(unit => unit.Blueprint.Id.Equals(Spawner))
            .Select(spawner => (Target)spawner.GetAbility(Hatch)!).ToList();
        var at = new Vector2Int(2, 2);

        foreach (var hatch in hatches)
            peerA.LocalPlayer.UseTarget(hatch, Ground(peerA, at), null).Message.Should().BeNullOrEmpty();
        Play.EndPlanningPhase(session);

        foreach (var peer in session.Peers)
            GrubsOf(peer).Should().ContainSingle().Which.PrimaryPosition.Should().Be(at);
        hatches.Count(hatch => hatch.Cooldown.HasCompleted()).Should().Be(1, "the second one created nothing");
    }

    [Fact]
    public void H26_ACancelledHatch_ShouldBeRefunded_AndTheSpawnerActs()
    {
        var session = Scenario([Spawner], [Fighter]).WithMap(SpawnerField).Start();
        var peerA = session.Peer(A);
        var spawner = Play.EntityOf<Unit>(peerA, A, Spawner);
        var hatch = (Target)spawner.GetAbility(Hatch)!;
        peerA.LocalPlayer.UseTarget(hatch, Ground(peerA, new Vector2Int(2, 1)), null).Message.Should()
            .BeNullOrEmpty();

        peerA.LocalPlayer.CancelActivations(hatch).IsValid.Should().BeTrue();
        Play.EndPlanningPhase(session);

        foreach (var peer in session.Peers)
        {
            GrubsOf(peer).Should().BeEmpty();
            peer.Game.Turns.CurrentInitiativeQueue.Should().Contain(actor => actor.InstanceId == spawner.InstanceId,
                "its action was given back");
        }

        hatch.Cooldown.HasCompleted().Should().BeTrue();
    }

    /// <summary>Faction A's spawner (2×2) in the corner, faction B's archer close enough to spill by it.</summary>
    private const string SpawnerNearAnArcher = """
        00.1..
        00....
        ......
        ......
        """;

    [Fact]
    public void H26_AUnitHatchedOntoAPuddle_ShouldBeMuddiedAsAUnitStandingInIt()
    {
        var session = Scenario([Spawner], [Archer]).WithMap(SpawnerNearAnArcher).Start();
        var peerA = session.Peer(A);
        var at = new Vector2Int(2, 1);
        Play.UntilInAction(session, Play.EntityOf<Unit>(session.Peer(B), B, Archer));
        SpillOnto(session, B, at);
        Play.PlayActionPhase(session);

        peerA.LocalPlayer.UseTarget((Target)Play.Own(peerA, Spawner).GetAbility(Hatch)!, Ground(peerA, at), null)
            .Message.Should().BeNullOrEmpty("a puddle doesn't occupy its tile");
        Play.EndPlanningPhase(session);

        foreach (var peer in session.Peers)
        {
            var grub = GrubsOf(peer).Single();
            grub.Behaviours.Should().Contain(behaviour => behaviour.Blueprint.Id.Equals(Muddied),
                "it stood in the puddle when the planned actions ended, as any unit there");
        }
    }

    [Fact]
    public void H26_AUnitCreatedInTheActionPhase_ShouldActOnlyFromTheNextOne_OnItsPrimaryTile()
    {
        var session = Scenario([Spawner], [Fighter]).WithMap(SpawnerField).Start();
        var peerA = session.Peer(A);
        var spawner = Play.EntityOf<Unit>(peerA, A, Spawner);
        Play.UntilInAction(session, spawner);

        peerA.LocalPlayer.UseTarget((Target)spawner.GetAbility(HatchNow)!, Ground(peerA, new Vector2Int(2, 0)), null)
            .Message.Should().BeNullOrEmpty("the brute's 2×2 fits there");
        session.Run();
        Play.EndTurnOf(session, spawner);

        Unit BruteOf(Peer peer) => peer.Game.Entities.All.OfType<Unit>()
            .Single(unit => unit.Blueprint.Id.Equals(Brute) && unit.Player.Equals(A));
        foreach (var peer in session.Peers)
        {
            var brute = BruteOf(peer);
            brute.OccupyingPositions.Should().BeEquivalentTo(
                new Vector2Int[] { new(2, 0), new(3, 0), new(2, 1), new(3, 1) }, "the aimed tile is its primary one");
            brute.Lifecycle.IsCompleted.Should().BeTrue();
            peer.Game.Turns.CurrentInitiativeQueue.Should().NotContain(brute,
                "an actor created in an action phase doesn't act in it");
        }

        Play.PlayActionPhase(session);
        Play.EndPlanningPhase(session);
        foreach (var peer in session.Peers)
            peer.Game.Turns.CurrentInitiativeQueue.Should().Contain(BruteOf(peer), "the next roll takes it");
    }

    /// <summary>Faction A's spawner (2×2) next to its tower (2×3, high ground on its top 2×2).</summary>
    private const string SpawnerNextToATower = """
        0011..
        0011..
        ..11..
        ......
        ......
        .....1
        """;

    [Fact]
    public void H26_AUnitHatchedOntoHighGround_ShouldStandUpThere()
    {
        var session = Scenario([Spawner, Tower], [Fighter]).WithMap(SpawnerNextToATower).Start();
        var peerA = session.Peer(A);
        var hatch = (Target)Play.EntityOf<Unit>(peerA, A, Spawner).GetAbility(Hatch)!;
        var high = hatch.GetTargetPositions().Select(position => peerA.Game.Map!.Grid.GetHighestTile(position))
            .OfType<LowAgeCore.Tile>().First(tile => tile.IsHighGroundTile);

        peerA.LocalPlayer.UseTarget(hatch, high, null).Message.Should().BeNullOrEmpty("no path is needed");
        Play.EndPlanningPhase(session);

        foreach (var peer in session.Peers)
        {
            var grub = GrubsOf(peer).Single();
            grub.PrimaryPosition.Should().Be(high.Position);
            grub.IsPointOnHighGround.Should().BeTrue();
        }
    }

    [Fact]
    public void H26_ASavedGame_ShouldContinueWithTheSameUnit()
    {
        var session = Scenario([Spawner], [Fighter]).WithMap(SpawnerField).Start();
        var peerA = session.Peer(A);
        peerA.LocalPlayer.UseTarget((Target)Play.Own(peerA, Spawner).GetAbility(Hatch)!,
            Ground(peerA, new Vector2Int(2, 1)), null).Message.Should().BeNullOrEmpty();
        Play.EndPlanningPhase(session);
        var grub = GrubsOf(peerA).Single();
        Play.UntilInAction(session, grub);
        Play.EndTurnOf(session, grub);

        var save = LowAgeCore.Save.Of(peerA.Game, SaveReplay.Serializer.Serialize, "test", DateTimeOffset.UtcNow);
        var continued = Scenario([Spawner], [Fighter]).WithMap(SpawnerField).Continuing(save).Start();
        var continuedGrub = GrubsOf(continued.Peer(A)).Should().ContainSingle().Subject;
        continuedGrub.InstanceId.Should().Be(grub.InstanceId, "drawn from the shared random while executing");
        continuedGrub.CreationToken.Should().Be(grub.CreationToken);
        Health(continuedGrub).Should().Be(6);

        Play.UntilInAction(continued, continuedGrub);
        Play.EndTurnOf(continued, continuedGrub);
        Health(GrubsOf(continued.Peer(B)).Single()).Should().Be(4, "it goes on decaying");
    }

    /// <summary>Faction A's spawner (2×2) and core (2×2) side by side, faction B far away.</summary>
    private const string SpawnerAndCore = """
        0000......
        0000......
        ..........
        ..........
        .........1
        """;

    [Fact]
    public void H30_ATargetWhoseOwnEffectsDestroyItsTarget_ShouldStayQueuedAsExecuted_UntilTheActionPhaseEnds()
    {
        var session = Scenario([Leader, Builder], [Fighter]).WithMap("""
            00..11
            00..11
            """).Start();
        var peerB = session.Peer(B);
        var smite = (Target)Play.Own(peerB, Fighter).GetAbility(Smite)!;
        var builder = Play.EntityOf<Actor>(peerB, A, Builder);
        peerB.LocalPlayer.UseTarget(smite, null, builder).Message.Should().BeNullOrEmpty();
        Play.EndPlanningPhase(session);

        foreach (var peer in session.Peers)
        {
            peer.Game.Entities.GetById(builder.InstanceId).Should().BeNull("smitten");
            var fighter = Play.EntityOf<Actor>(peer, B, Fighter);
            var peerSmite = (Target)fighter.GetAbility(Smite)!;
            peerSmite.FocusQueue.Should().ContainSingle(focus => peerSmite.HasExecuted(focus),
                "an executed focus stays queued, its fighter still working on it");
            peer.Game.Turns.CurrentInitiativeQueue.Should().NotContain(fighter, "its action went to the smite");
            BotChecks.Check(peer.Game).Where(finding => finding.Kind.StartsWith("References")).Should().BeEmpty();
        }

        Play.PlayActionPhase(session);
        foreach (var peer in session.Peers)
            ((Target)Play.EntityOf<Actor>(peer, B, Fighter).GetAbility(Smite)!).FocusQueue.Should().BeEmpty();
    }

    [Fact]
    public void H27_AHatchPlannedWhenTheResearchCompletes_ShouldHappenAsPlanned_ThenTheFartherOneTakesItsPlace()
    {
        var session = Scenario([Spawner, GameplayTestBlueprint.Core], [Fighter]).WithMap(SpawnerAndCore).Start();
        var peerA = session.Peer(A);
        var spawner = Play.EntityOf<Unit>(peerA, A, Spawner);
        var index = spawner.Abilities.ToList().FindIndex(ability => ability.Blueprint.Id.Equals(Hatch));
        var hatch = (Target)spawner.GetAbility(Hatch)!;
        var next = FreeHatchTile(peerA, hatch, adjacent: true);
        peerA.LocalPlayer.Research((Research)Play.Own(peerA, GameplayTestBlueprint.Core).GetAbility(Study)!, Brood)
            .IsValid.Should().BeTrue();
        peerA.LocalPlayer.UseTarget(hatch, next, null).Message.Should().BeNullOrEmpty();

        Play.EndPlanningPhase(session);
        foreach (var peer in session.Peers)
        {
            peer.Game.Research.GetResearchByPlayer(A).Should().Contain(Brood,
                "it completes when the planning phase ends");
            GrubsOf(peer).Should().ContainSingle().Which.PrimaryPosition.Should().Be(next.Position,
                "the planned hatch executes as planned");
            Play.EntityOf<Unit>(peer, A, Spawner).GetAbility(Hatch).Should().NotBeNull(
                "its executed focus keeps the spawner out of the action phase until it ends");
        }

        Play.PlayActionPhase(session);
        foreach (var peer in session.Peers)
        {
            var seen = Play.EntityOf<Unit>(peer, A, Spawner);
            seen.GetAbility(Hatch).Should().BeNull();
            seen.Abilities[index].Blueprint.Id.Should().Be(HatchFar, "in the old one's place");
            seen.Abilities[index].Cooldown.HasCompleted().Should().BeFalse("its cooldown carried over");
        }

        var far = (Target)spawner.GetAbility(HatchFar)!;
        var away = FreeHatchTile(peerA, far, adjacent: false);
        peerA.LocalPlayer.UseTarget(far, away, null).IsValid.Should().BeFalse("ready when the plain one would be");
        Play.Turn(session);
        peerA.LocalPlayer.UseTarget(far, away, null).Message.Should().BeNullOrEmpty("3 tiles away now");
        Play.EndPlanningPhase(session);
        foreach (var peer in session.Peers)
            GrubsOf(peer).Should().Contain(grub => grub.PrimaryPosition == away.Position);

        var save = LowAgeCore.Save.Of(peerA.Game, SaveReplay.Serializer.Serialize, "test", DateTimeOffset.UtcNow);
        var continued = Scenario([Spawner, GameplayTestBlueprint.Core], [Fighter]).WithMap(SpawnerAndCore)
            .Continuing(save).Start();
        Play.EntityOf<Unit>(continued.Peer(A), A, Spawner).Abilities[index].Blueprint.Id.Should().Be(HatchFar,
            "the save replays the research and the modification");
    }

    [Fact]
    public void H27_AnAbilityModifiedBeforeItsPlannedActivationWasSent_ShouldBeReplacedAtOnce_TheActivationRefunded()
    {
        // No content modifies an ability during a planning phase (research completes when it ends, after its player's
        // activations were sent): only the core's own call can show what every peer does then
        var session = Scenario([Spawner], [Fighter]).WithMap(SpawnerField).Start();
        var peerA = session.Peer(A);
        var spawner = Play.EntityOf<Unit>(peerA, A, Spawner);
        peerA.LocalPlayer.UseTarget((Target)spawner.GetAbility(Hatch)!, Ground(peerA, new Vector2Int(2, 1)), null)
            .Message.Should().BeNullOrEmpty();

        var far = peerA.Game.Content.Abilities.Single(ability => ability.Id.Equals(HatchFar));
        foreach (var peer in session.Peers)
        {
            var seen = Play.EntityOf<Unit>(peer, A, Spawner);
            seen.ReplaceAbility(seen.GetAbility(Hatch)!, far);
            seen.GetAbility(HatchFar).Should().NotBeNull("only its player's peer knew of the activation");
        }
        spawner.WorkingOn.Should().BeEmpty("the activation was cancelled and its action given back");

        Play.EndPlanningPhase(session);
        foreach (var peer in session.Peers)
        {
            GrubsOf(peer).Should().BeEmpty();
            peer.Game.Turns.CurrentInitiativeQueue.Should().Contain(actor => actor.InstanceId == spawner.InstanceId);
        }
    }

    /// <summary>Faction A's leader and core in the corner, faction B's fighters in a row going away.</summary>
    private const string LeaderAndARow = """
        000........
        000.1111111
        ...........
        """;

    [Fact]
    public void H27_AnAuraTurnedIntoAWiderOne_ShouldTakeTheOldOnesBack_AndApplyTheNewOne()
    {
        var session = Scenario([Leader, GameplayTestBlueprint.Core], [Fighter, Fighter, Fighter, Fighter, Fighter,
            Fighter, Fighter]).WithMap(LeaderAndARow).Start();
        var peerA = session.Peer(A);
        var leader = Play.EntityOf<Unit>(peerA, A, Leader);
        var near = peerA.Game.Areas.OfShape(new Circle(3), leader.PrimaryPosition, false)
            .Select(tile => tile.Position).ToHashSet();
        var wide = peerA.Game.Areas.OfShape(new Circle(5), leader.PrimaryPosition, false)
            .Select(tile => tile.Position).ToHashSet();
        var fighters = FightersOf(peerA, B).ToList();
        fighters.Count(fighter => wide.Contains(fighter.PrimaryPosition)
                                  && near.Contains(fighter.PrimaryPosition) is false)
            .Should().BePositive("the map puts some only within the wider aura");
        foreach (var fighter in fighters)
            Dreaded(fighter).Should().Be(near.Contains(fighter.PrimaryPosition));
        var dread = (LowAgeCore.Passive)leader.GetAbility(Dread)!;

        peerA.LocalPlayer.Research((Research)Play.Own(peerA, GameplayTestBlueprint.Core).GetAbility(Study)!, Brood)
            .IsValid.Should().BeTrue();
        Play.EndPlanningPhase(session);

        foreach (var peer in session.Peers)
        {
            var seen = Play.EntityOf<Unit>(peer, A, Leader);
            seen.GetAbility(Dread).Should().BeNull();
            seen.GetAbility(DreadWide).Should().NotBeNull("nothing was queued: it took the old one's place at once");
            foreach (var fighter in FightersOf(peer, B))
                Dreaded(fighter).Should().Be(wide.Contains(fighter.PrimaryPosition),
                    "the wider aura, from the phase start");
        }

        peerA.Game.TrackedEntitiesByPassive.Should().NotContainKey(dread, "the old aura no longer applies anything");
    }

    private static LowAgeCore.Tile FreeHatchTile(Peer peer, Target hatch, bool adjacent)
    {
        var spawner = hatch.Owner;
        return hatch.GetTargetPositions()
            .Where(position => adjacent == spawner.OccupyingPositions.Any(occupied
                => Math.Max(Math.Abs(occupied.X - position.X), Math.Abs(occupied.Y - position.Y)) <= 1))
            .Select(position => peer.Game.Map!.Grid.GetHighestTile(position)).OfType<LowAgeCore.Tile>()
            .First(tile => peer.Game.Map!.CanStandOn(peer.Game.Content.Entities.Units.Single(unit
                => unit.Id.Equals(Grub)), LowHighGroundConnector.Default, spawner.Player, tile));
    }

    private static List<Unit> GrubsOf(Peer peer) => peer.Game.Entities.All.OfType<Unit>()
        .Where(unit => unit.Blueprint.Id.Equals(Grub)).ToList();

    #endregion

    #region A structure's planning-phase instant healing around it

    /// <summary>
    /// Faction A's 2×2 beacon at (0,2) with its fighter (0,0), archer (0,1), bomber (1,0) and builder (2,3) around it;
    /// faction B's units two columns away.
    /// </summary>
    private const string BeaconField = """
        00111
        00111
        00111
        00111
        """;

    /// <summary>
    /// The first turn: A's archer pierces B's builder (6 → 3), A's bomber blasts the units next to it (A's fighter
    /// 10 → 7, A's archer 6 → 3), A's builder steps onto the beacon's corner tile (2,1); the next planning phase starts.
    /// </summary>
    /// <param name="factionB">Faction B's starting entities instead of its fighter, archer, bomber and builder.</param>
    /// <param name="planFirstTurn">What the players plan in the first planning phase.</param>
    private static Session HurtAroundTheBeacon(IList<EntityId>? factionB = null, Action<Session>? planFirstTurn = null)
    {
        var session = Scenario([Beacon, Fighter, Archer, Bomber, Builder], factionB ?? [Fighter, Archer, Bomber, Builder])
            .WithMap(BeaconField).Start();
        var peerA = session.Peer(A);
        planFirstTurn?.Invoke(session);

        var archer = Play.Own(peerA, Archer);
        Play.UntilInAction(session, archer);
        peerA.LocalPlayer.UseTarget((Target)archer.GetAbility(Pierce)!, null, Play.EntityOf<Unit>(peerA, B, Builder))
            .IsValid.Should().BeTrue();
        Play.EndTurnOf(session, archer);

        var bomber = Play.Own(peerA, Bomber);
        Play.UntilInAction(session, bomber);
        peerA.LocalPlayer.UseInstant((Instant)bomber.GetAbility(Blast)!).IsValid.Should().BeTrue();
        Play.EndTurnOf(session, bomber);

        var builder = (Unit)Play.Own(peerA, Builder);
        Play.UntilInAction(session, builder);
        peerA.LocalPlayer.RequestMove(builder, peerA.Game.Movement.GetMoveTargets(builder)
            .First(point => point.Position.Equals(new Vector2Int(2, 1)))).IsValid.Should().BeTrue();
        session.Run();
        Play.PlayActionPhase(session);
        return session;
    }

    [Fact]
    public void H28_AStructuresPlanningInstant_ShouldHealTheUnitsAroundIt_TheAdjacentOnesMore_CornersIncluded_AndWeakenThem()
    {
        var session = HurtAroundTheBeacon();
        var peerA = session.Peer(A);
        Play.EntityOf<Unit>(peerA, A, Archer).Stats.Health!.CurrentAmount.Should().Be(3, "blasted");
        Play.EntityOf<Unit>(peerA, A, Fighter).Stats.Health!.CurrentAmount.Should().Be(7, "blasted");
        Play.EntityOf<Unit>(peerA, B, Builder).Stats.Health!.CurrentAmount.Should().Be(3, "pierced");

        var beacon = Play.Own(peerA, Beacon);
        peerA.LocalPlayer.UseInstant((Instant)beacon.GetAbility(Pulse)!).IsValid.Should().BeTrue();
        beacon.ActionEconomy.CanUseAbilityAction.Should().BeFalse("the pulse is the beacon's planned action");
        Play.EndPlanningPhase(session);

        foreach (var peer in session.Peers)
        {
            var archer = Play.EntityOf<Unit>(peer, A, Archer);
            archer.Stats.Health!.CurrentAmount.Should().Be(6, "adjacent: 3 + 4, up to its 6");
            archer.Stats.Vision!.MaxAmount.Should().Be(6, "weakened: 7 − 1");
            IsWeakened(archer).Should().BeTrue();
            IsWeakened(Play.EntityOf<Unit>(peer, A, Builder)).Should().BeTrue("a corner is adjacent");
            Play.EntityOf<Unit>(peer, A, Fighter).Stats.Health!.CurrentAmount.Should().Be(9, "within 4: 7 + 2");
            IsWeakened(Play.EntityOf<Unit>(peer, A, Fighter)).Should().BeFalse("not adjacent");
            IsWeakened(Play.EntityOf<Unit>(peer, A, Bomber)).Should().BeFalse("not adjacent");
            Play.EntityOf<Unit>(peer, B, Builder).Stats.Health!.CurrentAmount.Should().Be(5, "enemies too: 3 + 2");
            IsWeakened(Play.EntityOf<Actor>(peer, A, Beacon)).Should().BeFalse("units only");
        }
    }

    [Fact]
    public void H28_AStructuresPlanningInstant_ShouldWaitForItsCooldown_ItsWeakeningLastingTwoActions_AppliedAgainAfter()
    {
        var session = HurtAroundTheBeacon();
        var peerA = session.Peer(A);
        var pulse = (Instant)Play.Own(peerA, Beacon).GetAbility(Pulse)!;
        peerA.LocalPlayer.UseInstant(pulse).IsValid.Should().BeTrue();
        Play.Turn(session); // the archer's first action since
        peerA.LocalPlayer.UseInstant(pulse).IsValid.Should()
            .BeFalse("until the end of the second action phase after the one it was used for");
        IsWeakened(Play.EntityOf<Unit>(peerA, A, Archer)).Should().BeTrue("one of its two actions done");

        var save = LowAgeCore.Save.Of(peerA.Game, SaveReplay.Serializer.Serialize, "test", DateTimeOffset.UtcNow);
        var continued = Scenario([Beacon, Fighter, Archer, Bomber, Builder], [Fighter, Archer, Bomber, Builder])
            .WithMap(BeaconField).Continuing(save).Start();
        var continuedA = continued.Peer(A);
        Play.Turn(continued); // the archer's second action
        foreach (var peer in continued.Peers)
        {
            var archer = Play.EntityOf<Unit>(peer, A, Archer);
            IsWeakened(archer).Should().BeFalse("it ends with its owner's second action");
            archer.Stats.Vision!.MaxAmount.Should().Be(7, "given back");
        }

        var continuedPulse = (Instant)Play.Own(continuedA, Beacon).GetAbility(Pulse)!;
        continuedA.LocalPlayer.UseInstant(continuedPulse).IsValid.Should().BeFalse("one action phase left");
        Play.Turn(continued);
        continuedA.LocalPlayer.UseInstant((Instant)Play.Own(continuedA, Beacon).GetAbility(Pulse)!).IsValid
            .Should().BeTrue("the cooldown is over");
        Play.EndPlanningPhase(continued);
        foreach (var peer in continued.Peers)
            IsWeakened(Play.EntityOf<Unit>(peer, A, Archer)).Should().BeTrue("weakened again");
    }

    [Fact]
    public void H28_AStructuresPlanningInstant_ShouldNotHealAUnitThatCannotBeHealed()
    {
        // Hexed in the first planning phase: until the end of the next action phase, past the pulse
        var session = HurtAroundTheBeacon([Fighter, Archer, Bomber, Builder, Leader], hexing => hexing.Peer(B).LocalPlayer
            .UseTarget((Target)Play.Own(hexing.Peer(B), Leader).GetAbility(Hex)!, null,
                Play.EntityOf<Unit>(hexing.Peer(B), A, Fighter)).IsValid.Should().BeTrue());
        var peerA = session.Peer(A);
        peerA.LocalPlayer.UseInstant((Instant)Play.Own(peerA, Beacon).GetAbility(Pulse)!).IsValid.Should().BeTrue();
        Play.EndPlanningPhase(session);

        foreach (var peer in session.Peers)
        {
            var fighter = Play.EntityOf<Unit>(peer, A, Fighter);
            fighter.CannotBeHealed.Should().BeTrue("hexed");
            fighter.Stats.Health!.CurrentAmount.Should().Be(7, "it cannot be healed");
            Play.EntityOf<Unit>(peer, A, Archer).Stats.Health!.CurrentAmount.Should().Be(6, "the others are");
        }
    }

    private static bool IsWeakened(Actor actor)
        => actor.Behaviours.Any(behaviour => behaviour.Blueprint.Id.Equals(Weakened));

    #endregion

    #region Toggles

    private static LowAgeCore.Toggle ToggleOf(Peer peer, Player owner, EntityId entity, AbilityId ability)
        => (LowAgeCore.Toggle)Play.EntityOf<Actor>(peer, owner, entity).GetAbility(ability)!;

    private static bool Has(Actor actor, BehaviourId behaviour)
        => actor.Behaviours.Any(each => each.Blueprint.Id.Equals(behaviour));

    [Fact]
    public void H31_AnAbilityDisabledAfterItExecuted_ShouldStaySpent_ItsActorKeepingOutOfTheActionPhase()
    {
        // The rally executes before the hex lands (both when the planning phase ends), so the hex disables an
        // executed ability
        var session = Scenario([Fighter, Builder], [Leader, Builder]).WithMap("""
            00..11
            00..11
            00..11
            """).Start();
        var peerA = session.Peer(A);
        var peerB = session.Peer(B);
        peerA.LocalPlayer.UseInstant((Instant)Play.Own(peerA, Fighter).GetAbility(Rally)!).IsValid.Should().BeTrue();
        peerB.LocalPlayer.UseTarget((Target)Play.Own(peerB, Leader).GetAbility(Hex)!, null,
            Play.EntityOf<Actor>(peerB, A, Fighter)).Message.Should().BeNullOrEmpty();
        Play.EndPlanningPhase(session);

        foreach (var peer in session.Peers)
        {
            var fighter = Play.EntityOf<Actor>(peer, A, Fighter);
            fighter.Behaviours.Select(behaviour => behaviour.Blueprint.Id).Should().Contain(Hexed);
            fighter.WorkingOn.Should().NotBeEmpty("its rally executed: it stays spent until the action phase ends");
            peer.Game.Turns.CurrentInitiativeQueue.Should().NotContain(fighter, "its action went to the rally");
        }
    }

    [Fact]
    public void H31_AnAbilityDisabledBeforeItExecutes_ShouldNotExecuteOnAnyPeer_ItsActorKeepingItsActionAndCost()
    {
        // The hex lands before the fury executes (both when the planning phase ends): it is already on its way
        var scenario = () => Scenario([Leader, Builder], [Fighter, Builder]).WithMap("""
            00..11
            00..11
            00..11
            """);
        var session = scenario().Start();
        var peerA = session.Peer(A);
        var peerB = session.Peer(B);
        var material = Play.Stockpile(peerB, B, Material);
        peerA.LocalPlayer.UseTarget((Target)Play.Own(peerA, Leader).GetAbility(Hex)!, null,
            Play.EntityOf<Actor>(peerA, B, Fighter)).Message.Should().BeNullOrEmpty();
        peerB.LocalPlayer.UseToggle(ToggleOf(peerB, B, Fighter, Fury)).IsValid.Should().BeTrue();
        Play.Stockpile(peerB, B, Material).Should().Be(material - 2, "the fury is paid when it is used");
        Play.EndPlanningPhase(session);

        foreach (var peer in session.Peers)
        {
            var fighter = Play.EntityOf<Actor>(peer, B, Fighter);
            Has(fighter, Hexed).Should().BeTrue();
            ToggleOf(peer, B, Fighter, Fury).IsOn.Should().BeFalse("it was silenced first");
            Play.Stockpile(peer, B, Material).Should().Be(material, "what never executed costs nothing");
            fighter.WorkingOn.Should().BeEmpty();
            peer.Game.Turns.CurrentInitiativeQueue.Should().Contain(fighter, "it still has its action");
        }

        var save = LowAgeCore.Save.Of(peerB.Game, SaveReplay.Serializer.Serialize, "test", DateTimeOffset.UtcNow);
        var continued = scenario().Continuing(save).Start();
        foreach (var peer in continued.Peers)
        {
            Play.Stockpile(peer, B, Material).Should().Be(material, "the loaded game skips it too");
            peer.Game.Turns.CurrentInitiativeQueue.Should().Contain(Play.EntityOf<Actor>(peer, B, Fighter));
        }

        Play.PlayActionPhase(continued);
    }

    [Fact]
    public void H31_AnAbilityWhoseTargetIsDestroyedBeforeItExecutes_ShouldNotExecuteOnAnyPeer_ItsActorKeepingItsAction()
    {
        // The smite lands before the plague executes (both when the planning phase ends)
        var session = Scenario([Fighter, Builder], [Leader, Archer]).WithMap("""
            00..11
            00..11
            00..11
            """).Start();
        var peerA = session.Peer(A);
        var peerB = session.Peer(B);
        peerA.LocalPlayer.UseTarget((Target)Play.Own(peerA, Fighter).GetAbility(Smite)!, null,
            Play.EntityOf<Actor>(peerA, B, Archer)).Message.Should().BeNullOrEmpty();
        peerB.LocalPlayer.UseTarget((Target)Play.Own(peerB, Leader).GetAbility(Plague)!, null, Play.Own(peerB, Archer))
            .Message.Should().BeNullOrEmpty();
        Play.EndPlanningPhase(session);

        foreach (var peer in session.Peers)
        {
            peer.Game.Entities.All.OfType<Unit>().Should().NotContain(unit => unit.Blueprint.Id.Equals(Archer));
            var leader = Play.EntityOf<Actor>(peer, B, Leader);
            leader.WorkingOn.Should().BeEmpty();
            peer.Game.Turns.CurrentInitiativeQueue.Should().Contain(leader, "it still has its action");
        }

        Play.PlayActionPhase(session);
    }

    [Fact]
    public void H29_AToggle_ShouldSwitchWhenThePlanningPhaseEnds_HurtingFromThatTurn_UntilSwitchedOff_AndCancelBeforeIt()
    {
        var session = Scenario([Palisade], [Fighter]).WithMap("0........1").Start();
        var peerA = session.Peer(A);
        var rot = ToggleOf(peerA, A, Palisade, Rot);

        peerA.LocalPlayer.UseToggle(rot).IsValid.Should().BeTrue();
        peerA.LocalPlayer.CancelActivations(rot).IsValid.Should().BeTrue();
        Play.EndPlanningPhase(session);
        foreach (var peer in session.Peers)
        {
            ToggleOf(peer, A, Palisade, Rot).IsOn.Should().BeFalse("its switch was cancelled");
            Play.EntityOf<Actor>(peer, A, Palisade).Stats.Health!.CurrentAmount.Should().Be(20);
        }

        peerA.LocalPlayer.UseToggle(rot).Message.Should().NotBeNullOrEmpty("a planning toggle in the action phase");
        Play.PlayActionPhase(session);

        peerA.LocalPlayer.UseToggle(rot).IsValid.Should().BeTrue();
        rot.IsOn.Should().BeFalse("it switches when the planning phase ends");
        Play.EndPlanningPhase(session);
        foreach (var peer in session.Peers)
        {
            ToggleOf(peer, A, Palisade, Rot).IsOn.Should().BeTrue();
            Play.EntityOf<Actor>(peer, A, Palisade).Stats.Health!.CurrentAmount.Should().Be(16, "hurt from that turn");
        }

        Play.PlayActionPhase(session);
        Play.EndPlanningPhase(session);
        foreach (var peer in session.Peers)
            Play.EntityOf<Actor>(peer, A, Palisade).Stats.Health!.CurrentAmount.Should().Be(12, "again");

        var save = LowAgeCore.Save.Of(peerA.Game, SaveReplay.Serializer.Serialize, "test", DateTimeOffset.UtcNow);
        var continued = Scenario([Palisade], [Fighter]).WithMap("0........1").Continuing(save).Start();
        var continuedA = continued.Peer(A);
        var continuedRot = ToggleOf(continuedA, A, Palisade, Rot);
        continuedRot.IsOn.Should().BeTrue("the switch replays");
        Play.PlayActionPhase(continued);

        continuedA.LocalPlayer.UseToggle(continuedRot).IsValid.Should().BeTrue("switched off");
        Play.EndPlanningPhase(continued);
        foreach (var peer in continued.Peers)
        {
            ToggleOf(peer, A, Palisade, Rot).IsOn.Should().BeFalse();
            Has(Play.EntityOf<Actor>(peer, A, Palisade), Rotting).Should().BeFalse("taken off");
            Play.EntityOf<Actor>(peer, A, Palisade).Stats.Health!.CurrentAmount.Should().Be(12, "taken off unhurt");
        }

        Play.PlayActionPhase(continued);
        Play.EndPlanningPhase(continued);
        foreach (var peer in continued.Peers)
            Play.EntityOf<Actor>(peer, A, Palisade).Stats.Health!.CurrentAmount.Should().Be(12, "no more");
    }

    [Fact]
    public void H29_AToggleSwitchedOn_ShouldDestroyItsOwnerByItsDecay_AndTheGameGoesOn()
    {
        var session = Scenario([Palisade, Fighter], [Fighter]).WithMap("""
            000........
            000.......1
            """).Start();
        var peerA = session.Peer(A);
        peerA.LocalPlayer.UseToggle(ToggleOf(peerA, A, Palisade, Rot)).IsValid.Should().BeTrue();
        for (var turn = 0; turn < 6 && peerA.Game.Entities.All.Any(e => e.Blueprint.Id.Equals(Palisade)); turn++)
            Play.Turn(session);

        foreach (var peer in session.Peers)
        {
            peer.Game.Entities.All.Should().NotContain(entity => entity.Blueprint.Id.Equals(Palisade), "rotted away");
            peer.Game.Defeat.IsDefeated(A).Should().BeFalse("its fighter goes on");
        }
    }

    [Fact]
    public void H29_AToggle_ShouldPayItsCostAndCooldownWhenSwitchedOnOnly_EndItsBuffAsItsDuration_AndStayOnWhenSilenced()
    {
        var session = Scenario([Fighter], [Leader]).WithMap("0....1").Start();
        var peerA = session.Peer(A);
        var peerB = session.Peer(B);
        var fury = ToggleOf(peerA, A, Fighter, Fury);
        var material = Play.Stockpile(peerA, A, Material);

        peerA.LocalPlayer.UseToggle(fury).IsValid.Should().BeTrue();
        Play.Stockpile(peerA, A, Material).Should().Be(material - 2, "switching on costs, paid now");
        peerA.LocalPlayer.CancelActivations(fury).IsValid.Should().BeTrue();
        Play.Stockpile(peerA, A, Material).Should().Be(material, "refunded");

        peerA.LocalPlayer.UseToggle(fury).IsValid.Should().BeTrue();
        Play.Turn(session);
        foreach (var peer in session.Peers)
        {
            ToggleOf(peer, A, Fighter, Fury).IsOn.Should().BeTrue();
            Play.Stockpile(peer, A, Material).Should().Be(material - 2, "paid once, not refunded once switched");
            Has(Play.EntityOf<Actor>(peer, A, Fighter), Furious).Should().BeTrue();
        }

        // Silenced while on: it stays on, and nothing can switch it meanwhile
        peerB.LocalPlayer.UseTarget((Target)Play.Own(peerB, Leader).GetAbility(Hex)!, null,
            Play.EntityOf<Unit>(peerB, A, Fighter)).IsValid.Should().BeTrue();
        Play.Turn(session);
        foreach (var peer in session.Peers)
        {
            Play.EntityOf<Actor>(peer, A, Fighter).AbilitiesDisabled.Should().BeTrue("hexed");
            ToggleOf(peer, A, Fighter, Fury).IsOn.Should().BeTrue("silenced, it stays on");
            Has(Play.EntityOf<Actor>(peer, A, Fighter), Furious).Should().BeTrue();
        }
        peerA.LocalPlayer.UseToggle(fury).IsValid.Should().BeFalse("silenced");
        Play.Turn(session);

        foreach (var peer in session.Peers)
            peer.Game.Resources.RequestPayment(A, [new Payment(Material, Play.Stockpile(peer, A, Material))], false);
        fury.IsAffordable.Should().BeTrue("switching off costs nothing");
        peerA.LocalPlayer.UseToggle(fury).IsValid.Should().BeTrue("switching off: no cooldown, no cost");
        Play.Stockpile(peerA, A, Material).Should().Be(0);
        Play.EndPlanningPhase(session);
        foreach (var peer in session.Peers)
        {
            var fighter = Play.EntityOf<Actor>(peer, A, Fighter);
            ToggleOf(peer, A, Fighter, Fury).IsOn.Should().BeFalse();
            Has(fighter, Furious).Should().BeFalse();
            Has(fighter, Bound).Should().BeTrue("ended as if its duration ran out: its final effect");
        }

        Play.PlayActionPhase(session);
        fury.IsAffordable.Should().BeFalse("switching on again costs material, and there is none");
    }

    [Fact]
    public void H29_AToggle_ShouldWaitForItsCooldownToSwitchOnAgain()
    {
        var session = Scenario([Fighter], [Fighter]).WithMap("0....1").Start();
        var peerA = session.Peer(A);
        var fury = ToggleOf(peerA, A, Fighter, Fury);
        peerA.LocalPlayer.UseToggle(fury).IsValid.Should().BeTrue();
        Play.Turn(session);
        peerA.LocalPlayer.UseToggle(fury).IsValid.Should().BeTrue("switched off at once");
        Play.Turn(session);

        peerA.LocalPlayer.UseToggle(fury).Message.Should().StartWith("Ability cannot be activated until cooldown",
            "on again only once the cooldown is over");
        Play.Turn(session);
        peerA.LocalPlayer.UseToggle(fury).IsValid.Should().BeTrue("the cooldown is over");
    }

    #endregion

    #region A unit reemerging as another when it dies (the rider, like the Surfer's Dismount); blowing up (the sapper)

    private static List<Unit> HoplitesOf(LowAgeRunner.Peer peer, Player player) => peer.Game.Entities.All.OfType<Unit>()
        .Where(unit => unit.Blueprint.Id.Equals(Hoplite) && unit.Player.Equals(player)).ToList();

    /// <summary>On every peer: the refusals its effects told (the player and the message).</summary>
    private static List<(Player Player, string Message)> RefusalsTold(Session session)
    {
        var told = new List<(Player, string)>();
        foreach (var peer in session.Peers)
            peer.Game.Effects.RefusalTold += (player, message) => told.Add((player, message));
        return told;
    }

    [Fact]
    public void H32_AUnitThatDies_ShouldReemergeAsAnother_OnItsTile_ForItsPlayer_WithFullHealth()
    {
        var session = Scenario([Fighter], [Rider]).WithMap("0..1").Start();
        var peerA = session.Peer(A);
        var rider = Play.EntityOf<Unit>(peerA, B, Rider);
        var at = rider.PrimaryPosition;
        var told = RefusalsTold(session);

        peerA.LocalPlayer.UseTarget((Target)Play.Own(peerA, Fighter).GetAbility(Smite)!, null, rider).IsValid
            .Should().BeTrue();
        Play.EndPlanningPhase(session);

        foreach (var peer in session.Peers)
        {
            peer.Game.Entities.All.Should().NotContain(entity => entity.Blueprint.Id.Equals(Rider));
            var hoplite = HoplitesOf(peer, B).Should().ContainSingle("a hoplite reemerged for the rider's player").Subject;
            hoplite.PrimaryPosition.Should().Be(at, "on the rider's tile");
            hoplite.Stats.Health!.CurrentAmount.Should().Be(hoplite.Stats.Health.MaxAmount, "a new unit, fresh");
        }

        told.Should().BeEmpty();
    }

    [Fact]
    public void H32_ADeathBlockingOnDeathBehaviours_ShouldReemergeNothing()
    {
        var session = Scenario([Fighter], [Rider]).WithMap("0..1").Start();
        foreach (var peer in session.Peers)
            peer.Game.Entities.All.OfType<Unit>().Single(unit => unit.Blueprint.Id.Equals(Rider))
                .Destroy(null, triggersOnDeathBehaviours: false);

        foreach (var peer in session.Peers)
            HoplitesOf(peer, B).Should().BeEmpty("its buff lasting until death runs no final effect");
    }

    /// <summary>Faction A's leech and faction B's rider, side by side.</summary>
    private const string LeechAndRiderField = """
        ........
        ..0..1..
        ........
        """;

    [Fact]
    public void H32_AUnitDyingWhereItsTileIsTaken_ShouldReemergeNextToIt_OnTheSameTileOnEveryPeer()
    {
        var session = Scenario([Leech], [Rider]).WithMap(LeechAndRiderField).Start();
        var peerA = session.Peer(A);
        var leech = Play.EntityOf<Unit>(peerA, A, Leech);
        var rider = Play.EntityOf<Unit>(peerA, B, Rider);
        MovementAndVisionScenarios.SeizeBeside(session, leech, rider);
        var at = Play.EntityOf<Unit>(peerA, B, Rider).PrimaryPosition;
        Play.EntityOf<Unit>(peerA, A, Leech).PrimaryPosition.Should().Be(at, "the leech is on its tile");

        var told = RefusalsTold(session);
        foreach (var peer in session.Peers)
            peer.Game.Entities.GetById(rider.InstanceId)!.Destroy(null);

        foreach (var peer in session.Peers)
        {
            HoplitesOf(peer, B).Should().ContainSingle("the freed leech stands on the rider's tile")
                .Which.PrimaryPosition.Should().Be(at - new Vector2Int(0, 1), "the first of the closest free tiles");
            Play.EntityOf<Unit>(peer, A, Leech).PrimaryPosition.Should().Be(at);
        }

        told.Should().BeEmpty();
        Play.Turn(session);
    }

    [Fact]
    public void H32_AUnitDyingWithNoFreeTileAround_ShouldReemergeNothing_AndItsPlayerIsToldWhy()
    {
        var session = Scenario([Fighter, Leech], [Rider]).WithMap("100").Start();
        var peerA = session.Peer(A);
        var leech = Play.EntityOf<Unit>(peerA, A, Leech);
        var rider = Play.EntityOf<Unit>(peerA, B, Rider);
        MovementAndVisionScenarios.SeizeBeside(session, leech, rider);
        var fighter = Play.EntityOf<Unit>(peerA, A, Fighter);
        Play.UntilInAction(session, fighter);
        peerA.LocalPlayer.RequestMove(fighter, peerA.Game.Movement.GetMoveTargets(fighter)
            .Single(point => point.Position.Equals(new Vector2Int(1, 0)))).Message.Should().BeNullOrEmpty();
        session.Run();

        var told = RefusalsTold(session);
        foreach (var peer in session.Peers)
            peer.Game.Entities.GetById(rider.InstanceId)!.Destroy(null);

        foreach (var peer in session.Peers)
            HoplitesOf(peer, B).Should().BeEmpty("the freed leech stands on the rider's tile, the fighter on the one next to it");
        told.Should().HaveCount(session.Peers.Count, "every peer tells it alike").And.OnlyContain(refusal =>
            refusal.Player.Equals(B) && refusal.Message.StartsWith("Hoplite couldn't be created"));
    }

    [Fact]
    public void H32_AContinuedGame_ShouldStillReemergeTheUnit()
    {
        var session = Scenario([Fighter], [Rider]).WithMap("0..1").Start();
        Play.Turn(session);
        var save = LowAgeCore.Save.Of(session.Peer(A).Game, SaveReplay.Serializer.Serialize, "test",
            DateTimeOffset.UtcNow);
        var continued = Scenario([Fighter], [Rider]).WithMap("0..1").Continuing(save).Start();
        var peerA = continued.Peer(A);

        peerA.LocalPlayer.UseTarget((Target)Play.Own(peerA, Fighter).GetAbility(Smite)!, null,
            Play.EntityOf<Unit>(peerA, B, Rider)).IsValid.Should().BeTrue();
        Play.EndPlanningPhase(continued);

        foreach (var peer in continued.Peers)
            HoplitesOf(peer, B).Should().ContainSingle("its buff came with the continued game");
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public void H32_ASapper_ShouldBlowUpOnce_WhenItsMeleeAttackDestroysIt_OrWhenItIsKilled_AlsoSilenced(
        bool byItsOwnAttack, bool silenced)
    {
        var session = Scenario([Sapper], [Fighter]).WithMap("01").Start();
        var peerA = session.Peer(A);
        var peerB = session.Peer(B);
        var sapper = Play.EntityOf<Unit>(peerA, A, Sapper);
        var fighter = Play.EntityOf<Unit>(peerA, B, Fighter);
        if (silenced)
            foreach (var peer in session.Peers)
                peer.Game.Entities.GetById(sapper.InstanceId)!.AddModificationFlag(Data.EntityModificationFlag.AbilitiesDisabled);

        if (byItsOwnAttack)
        {
            Play.UntilInAction(session, sapper);
            peerA.LocalPlayer.RequestAttack(sapper, fighter, AttackType.Melee).Message.Should().BeNullOrEmpty();
            session.Run();
        }
        else
        {
            peerB.LocalPlayer.UseTarget((Target)Play.Own(peerB, Fighter).GetAbility(Smite)!, null,
                Play.EntityOf<Unit>(peerB, A, Sapper)).IsValid.Should().BeTrue();
            Play.EndPlanningPhase(session);
        }

        foreach (var peer in session.Peers)
        {
            peer.Game.Entities.All.Should().NotContain(entity => entity.Blueprint.Id.Equals(Sapper));
            peer.Game.Entities.GetById(fighter.InstanceId)!.As<Unit>().Stats.Health!.CurrentAmount.Should()
                .Be(7, "its blast hurt once (3); its own attack's damage never lands, its on-hit effect blew it up first");
        }
    }

    #endregion

    #region A unit turning into another in its place (the rider alighting, like the Horrior's Mount)

    private static Unit RiderOf(LowAgeRunner.Peer peer) => peer.Game.Entities.All.OfType<Unit>()
        .Single(unit => unit.Blueprint.Id.Equals(Rider));

    private static void Alights(Session session)
    {
        var peerB = session.Peer(B);
        peerB.LocalPlayer.UseInstant((Instant)RiderOf(peerB).GetAbility(Alight)!).IsValid.Should().BeTrue();
    }

    [Fact]
    public void H33_AUnitTurningIntoAnother_ShouldSitOutUnableToAct_ThenAnotherTakesItsPlace_OnEveryPeer()
    {
        var session = Scenario([Fighter], [Rider]).WithMap("0...1").Start();
        Play.Turn(session);
        var rider = RiderOf(session.Peer(B));
        var at = rider.PrimaryPosition;
        var started = new List<Guid>();
        session.Peers[0].Game.Turns.AfterInitiativeActionStarted += actor => started.Add(actor.InstanceId);

        Alights(session);
        Play.EndPlanningPhase(session);
        foreach (var peer in session.Peers)
            RiderOf(peer).FullyDisabled.Should().BeTrue("unable to act while it alights");
        Play.PlayActionPhase(session);
        Play.Turn(session);
        Play.Turn(session);
        started.Should().NotContain(rider.InstanceId, "it sits out the three action phases it alights through");

        foreach (var peer in session.Peers)
        {
            peer.Game.Entities.All.Should().NotContain(entity => entity.Blueprint.Id.Equals(Rider));
            HoplitesOf(peer, B).Should().ContainSingle("the hoplite took its place, and it didn't reemerge as one")
                .Which.PrimaryPosition.Should().Be(at, "on its tile");
        }

        var hoplite = HoplitesOf(session.Peers[0], B).Single();
        Play.Turn(session);
        started.Should().Contain(hoplite.InstanceId, "it acts in the turn it appears");
    }

    [Fact]
    public void H33_AUnitKilledWhileTurning_ShouldNeverTurn()
    {
        var session = Scenario([Fighter], [Rider]).WithMap("0...1").Start();
        Play.Turn(session);
        Alights(session);
        Play.Turn(session);

        var peerA = session.Peer(A);
        peerA.LocalPlayer.UseTarget((Target)Play.Own(peerA, Fighter).GetAbility(Smite)!, null, RiderOf(peerA))
            .IsValid.Should().BeTrue();
        Play.Turn(session);
        Play.Turn(session);

        foreach (var peer in session.Peers)
            HoplitesOf(peer, B).Should().ContainSingle("only the one its death brought back: the turning never came");
    }

    [Fact]
    public void H33_ASilencedUnitTurning_ShouldStillTurn()
    {
        var session = Scenario([Leader], [Rider]).WithMap("0...1").Start();
        Play.Turn(session);
        Alights(session);
        Play.Turn(session);

        var peerA = session.Peer(A);
        peerA.LocalPlayer.UseTarget((Target)Play.Own(peerA, Leader).GetAbility(Hex)!, null, RiderOf(peerA))
            .IsValid.Should().BeTrue();
        Play.Turn(session);
        Play.Turn(session);

        foreach (var peer in session.Peers)
            HoplitesOf(peer, B).Should().ContainSingle("silencing stops abilities, not what they started");
    }

    [Fact]
    public void H33_WhereTheNewUnitCantStand_NothingShouldHappen_TheUnitFreeAgain_AndItsPlayerTold()
    {
        var session = Scenario([Leech], [Rider]).WithMap(LeechAndRiderField).Start();
        Play.Turn(session);
        Alights(session);
        Play.EndPlanningPhase(session);
        var peerA = session.Peer(A);
        MovementAndVisionScenarios.SeizeBeside(session, Play.EntityOf<Unit>(peerA, A, Leech), RiderOf(peerA));
        Play.PlayActionPhase(session);

        var told = RefusalsTold(session);
        Play.Turn(session);
        Play.Turn(session);

        foreach (var peer in session.Peers)
        {
            HoplitesOf(peer, B).Should().BeEmpty("the leech holds the rider's tile");
            RiderOf(peer).FullyDisabled.Should().BeFalse("free again: its alighting ended with its wait");
        }

        told.Should().HaveCount(session.Peers.Count).And.OnlyContain(refusal =>
            refusal.Player.Equals(B) && refusal.Message.StartsWith("Hoplite couldn't be created"));
    }

    [Fact]
    public void H33_AContinuedGame_ShouldStillTurnTheUnit()
    {
        var session = Scenario([Fighter], [Rider]).WithMap("0...1").Start();
        Play.Turn(session);
        Alights(session);
        Play.Turn(session);
        var save = LowAgeCore.Save.Of(session.Peer(B).Game, SaveReplay.Serializer.Serialize, "test",
            DateTimeOffset.UtcNow);

        var continued = Scenario([Fighter], [Rider]).WithMap("0...1").Continuing(save).Start();
        foreach (var peer in continued.Peers)
            RiderOf(peer).FullyDisabled.Should().BeTrue("still alighting");
        Play.Turn(continued);
        Play.Turn(continued);
        foreach (var peer in continued.Peers)
            HoplitesOf(peer, B).Should().ContainSingle();
    }

    #endregion

    #region A reload (the grenadier's rearm, like the Mortar's Reload)

    private static ScenarioBuilder RearmScenario(IList<EntityId> a, IList<EntityId> b)
        => Scenario(a, b).WithOptions(new GameOptions(DeterministicInitiative: true, UseLineOfSight: false,
            ResearchEnabled: true));

    private static int ShellsOf(Peer peer, Unit grenadier) => ((Unit)peer.Game.Entities.GetById(grenadier.InstanceId)!)
        .Behaviours.OfType<LowAgeCore.Ammunition>().Single().Amount;

    /// <summary>The grenadier's ranged attack on the target, as its own peer sees them; then its action ends.</summary>
    private static void Shoot(Session session, Unit grenadier, Unit target)
    {
        var peer = session.Peer(grenadier.Player);
        Play.UntilInAction(session, grenadier);
        peer.LocalPlayer.RequestAttack((Actor)peer.Game.Entities.GetById(grenadier.InstanceId)!,
            peer.Game.Entities.GetById(target.InstanceId)!, AttackType.Ranged).IsValid.Should().BeTrue();
        session.Run();
        Play.EndTurnOf(session, grenadier);
    }

    [Fact]
    public void H34_ARearm_ShouldBringTheShellsBackWhenItsActionEnds_NotBefore_NothingElseAfterIt()
    {
        var session = RearmScenario([Fighter], [Grenadier]).WithMap("..0..\n.....\n..1..").Start();
        var peerB = session.Peer(B);
        var grenadier = Play.EntityOf<Unit>(peerB, B, Grenadier);
        var fighter = Play.EntityOf<Unit>(peerB, A, Fighter);
        Shoot(session, grenadier, fighter);
        Shoot(session, grenadier, fighter);

        Play.UntilInAction(session, grenadier);
        peerB.LocalPlayer.UseInstant((Instant)grenadier.GetAbility(Rearm)!).IsValid.Should().BeTrue();
        session.Run();
        foreach (var peer in session.Peers)
            ShellsOf(peer, grenadier).Should().Be(0, "the shells come back when the action ends, not before");
        grenadier.ActionEconomy.RangedAttackActions.Should().Be(0);
        grenadier.ActionEconomy.MeleeAttackActions.Should().Be(0, "the rearm took its action, as its player sees it");
        grenadier.ActionEconomy.CanMove.Should().BeFalse();

        Play.EndTurnOf(session, grenadier);
        foreach (var peer in session.Peers)
            ShellsOf(peer, grenadier).Should().Be(2, "back to full when its action ended");
    }

    [Fact]
    public void H34_ARearmAtFull_ShouldChangeNothing()
    {
        var session = RearmScenario([Fighter], [Grenadier]).WithMap("..0..\n.....\n..1..").Start();
        var peerB = session.Peer(B);
        var grenadier = Play.EntityOf<Unit>(peerB, B, Grenadier);
        Play.UntilInAction(session, grenadier);
        peerB.LocalPlayer.UseInstant((Instant)grenadier.GetAbility(Rearm)!).IsValid.Should().BeTrue();
        session.Run();
        Play.EndTurnOf(session, grenadier);

        foreach (var peer in session.Peers)
            ShellsOf(peer, grenadier).Should().Be(2, "it can't hold more than its two");
    }

    [Fact]
    public void H34_AShellAimedAtAStructure_ShouldHurtIt_AndTheUnitsNextToIt()
    {
        var session = RearmScenario([Market, Fighter], [Grenadier]).WithMap("""
            .......
            ..00...
            .......
            ...1...
            """).Start();
        var peerB = session.Peer(B);
        var grenadier = Play.EntityOf<Unit>(peerB, B, Grenadier);
        var market = Play.EntityOf<Actor>(peerB, A, Market);
        var fighter = Play.EntityOf<Unit>(peerB, A, Fighter);
        var marketHealth = market.Stats.Health!.CurrentAmount;
        var fighterHealth = fighter.Stats.Health!.CurrentAmount;

        Play.UntilInAction(session, grenadier);
        peerB.LocalPlayer.RequestAttack(grenadier, market, AttackType.Ranged).IsValid.Should().BeTrue();
        session.Run();

        foreach (var peer in session.Peers)
        {
            ((Actor)peer.Game.Entities.GetById(market.InstanceId)!).Stats.Health!.CurrentAmount.Should()
                .BeLessThan(marketHealth, "the attack hits the structure");
            ((Unit)peer.Game.Entities.GetById(fighter.InstanceId)!).Stats.Health!.CurrentAmount.Should()
                .Be(fighterHealth - 3, "the splash hits the unit next to it");
        }
    }

    #endregion

    #region An aim an ability would do nothing to (H35)

    [Fact]
    public void H35_AnAimNoEffectFinds_ShouldBeRefusedWithTheReason_ItsOwnerKeepingItsAction()
    {
        var session = Scenario([Captain, Fighter, Archer], [Fighter])
            .WithOptions(new GameOptions(DeterministicInitiative: true, UseLineOfSight: false, ResearchEnabled: true))
            .WithMap("""
                00......
                0.....1.
                ........
                """).Start();
        var peerA = session.Peer(A);
        var captain = Play.Own(peerA, Captain);
        var inspire = (Target)captain.GetAbility(Inspire)!;
        Play.UntilInAction(session, captain);

        peerA.LocalPlayer.UseTarget(inspire, null, Play.Own(peerA, Fighter)).Message
            .Should().Be(LowAgeCore.AbilityValidator.EffectsFindTargets.NothingToActOn.Message,
                "within its area, but its only effect takes ranged units");
        session.Run();
        captain.ActionEconomy.CanMove.Should().BeTrue("a refused aim costs nothing");

        peerA.LocalPlayer.UseTarget(inspire, null, Play.Own(peerA, Archer)).Message
            .Should().BeNullOrEmpty("its effect takes the archer");
    }

    #endregion

    #region A repair (the mechanic's fix, like the Engineer's Repair) (H36)

    /// <summary>A walks its mechanics next to what they fix, the others in B's way as little as they can.</summary>
    private static ScenarioBuilder FixScenario(IList<EntityId> a, IList<EntityId> b)
        => Scenario(a, b).WithMap("""
            ...00...
            ...00...
            .1.00.1.
            .1....1.
            ........
            """);

    private static bool Fixes(Peer peer, Unit mechanic, Entity target, out string? why)
    {
        var result = peer.LocalPlayer.UseTarget((Target)Seen(peer, mechanic).GetAbility(Fix)!, null, Seen(peer, target));
        why = result.Message;
        return result.IsValid;
    }

    private static T Seen<T>(Peer peer, T entity) where T : Entity => (T)peer.Game.Entities.GetById(entity.InstanceId)!;

    private static List<Unit> UnitsOf(Peer peer, EntityId blueprint) => peer.Game.Entities.All.OfType<Unit>()
        .Where(unit => unit.Player.Equals(peer.Player) && unit.Blueprint.Id.Equals(blueprint)).ToList();

    /// <summary>The unit walks, an action a turn, until it stands next to the target.</summary>
    private static void ComeNextTo(Session session, Unit unit, Entity target)
    {
        var peer = session.Peer(unit.Player);
        for (var turn = 0; turn < 5 && DistanceFrom(unit.PrimaryPosition) > 1; turn++)
        {
            Play.UntilInAction(session, unit);
            peer.LocalPlayer.RequestMove(unit, peer.Game.Movement.GetMoveTargets(unit)
                .MinBy(point => DistanceFrom(point.Position))!).Message.Should().BeNullOrEmpty();
            session.Run();
            if (DistanceFrom(unit.PrimaryPosition) > 1)
                Play.EndTurnOf(session, unit);
        }

        DistanceFrom(unit.PrimaryPosition).Should().BeLessThanOrEqualTo(1, "it came next to it");
        return;

        int DistanceFrom(Vector2Int position) => target.OccupyingPositions.Min(tile =>
            Math.Max(Math.Abs(tile.X - position.X), Math.Abs(tile.Y - position.Y)));
    }

    /// <summary>The fighter comes next to the target and hits it, in its action.</summary>
    private static void Hits(Session session, Unit fighter, Entity target)
    {
        var peer = session.Peer(fighter.Player);
        ComeNextTo(session, fighter, Seen(peer, target));
        Play.UntilInAction(session, fighter);
        peer.LocalPlayer.RequestAttack(fighter, Seen(peer, target), AttackType.Melee).Message.Should().BeNullOrEmpty();
        session.Run();
        if (session.Peers[0].Game.Turns.ActorInAction is { } inAction && inAction.Equals(fighter))
            Play.EndTurnOf(session, fighter);
    }

    private static void HealthShouldBe(Session session, Actor actor, int health, string because)
    {
        foreach (var peer in session.Peers)
            Seen(peer, actor).Stats.Health!.CurrentAmount.Should().Be(health, because);
    }

    [Fact]
    public void H36_AFix_ShouldGiveHealth_AtTheNextPlanningPhasesStart_EachItsOwn_UpToTheMaximum_AlsoInAContinuedGame()
    {
        IList<EntityId> a = [Yard, Mechanic, Mechanic], b = [Fighter, Fighter];
        var session = FixScenario(a, b).Start();
        var (peerA, peerB) = (session.Peer(A), session.Peer(B));
        var yard = Play.EntityOf<Actor>(peerA, A, Yard);
        var mechanics = UnitsOf(peerA, Mechanic);
        Play.EndPlanningPhase(session);
        foreach (var mechanic in mechanics)
            ComeNextTo(session, mechanic, yard);
        Fixes(peerA, mechanics[0], yard, out _).Should().BeFalse("only in the planning phase");
        foreach (var fighter in UnitsOf(peerB, Fighter))
            ComeNextTo(session, fighter, Seen(peerB, yard));
        Play.PlayActionPhase(session);
        Fixes(peerA, mechanics[0], yard, out var why).Should().BeFalse();
        why.Should().Be("Target has full health.");
        Fixes(peerA, mechanics[0], UnitsOf(peerB, Fighter)[0], out _).Should().BeFalse("no structure, and an enemy's");

        foreach (var fighter in UnitsOf(peerB, Fighter))
            Hits(session, fighter, yard);
        Play.PlayActionPhase(session);
        HealthShouldBe(session, yard, 14, "each 3 against 1 armour, and 1 on hit");

        var started = new List<Guid>();
        session.Peers[0].Game.Turns.AfterInitiativeActionStarted += actor => started.Add(actor.InstanceId);
        Fixes(peerA, mechanics[0], yard, out why).Should().BeTrue(why);
        Play.EndPlanningPhase(session);
        HealthShouldBe(session, yard, 14, "not yet");
        foreach (var peer in session.Peers)
            Seen(peer, yard).Behaviours.Should().ContainSingle(behaviour => behaviour.Blueprint.Id.Equals(Fixed));
        Play.PlayActionPhase(session);
        HealthShouldBe(session, yard, 16, "fixed by one");
        started.Should().NotContain(mechanics[0].InstanceId, "fixing took its action").And
            .Contain(mechanics[1].InstanceId);

        Hits(session, UnitsOf(peerB, Fighter)[0], yard);
        Play.PlayActionPhase(session);
        HealthShouldBe(session, yard, 13, "hit again");
        foreach (var mechanic in mechanics)
            Fixes(peerA, mechanic, yard, out why).Should().BeTrue(why);
        Play.EndPlanningPhase(session);

        var save = LowAgeCore.Save.Of(peerA.Game, SaveReplay.Serializer.Serialize, "test", DateTimeOffset.UtcNow);
        var continued = FixScenario(a, b).Continuing(save).Start();
        Hits(continued, UnitsOf(continued.Peer(B), Fighter)[0], yard);
        Play.PlayActionPhase(continued);
        HealthShouldBe(continued, yard, 14, "hit once more, fixed by both");

        foreach (var expected in new[] { 18, 20 })
        {
            foreach (var mechanic in mechanics)
                Fixes(continued.Peer(A), mechanic, yard, out why).Should().BeTrue(why);
            Play.Turn(continued);
            HealthShouldBe(continued, yard, expected, "fixed by both, not over its maximum");
        }

        Play.Turn(continued);
        HealthShouldBe(continued, yard, 20, "a fix gives once");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void H36_AFix_ShouldGiveNothing_WhenItsMechanicIsSilencedOrKilledBeforeThen(bool silenced)
    {
        var session = FixScenario([Yard, Mechanic], [Fighter, Fighter, Bomber]).Start();
        var (peerA, peerB) = (session.Peer(A), session.Peer(B));
        var yard = Play.EntityOf<Actor>(peerA, A, Yard);
        var mechanic = Play.Own(peerA, Mechanic).As<Unit>();
        var fighters = UnitsOf(peerB, Fighter);
        ComeNextTo(session, mechanic, yard);
        Play.PlayActionPhase(session);
        foreach (var fighter in fighters)
        {
            ComeNextTo(session, fighter, Seen(peerB, mechanic));
            Play.PlayActionPhase(session);
        }

        Hits(session, fighters[0], yard);
        Play.PlayActionPhase(session);
        HealthShouldBe(session, yard, 17, "hit");

        Fixes(peerA, mechanic, yard, out var why).Should().BeTrue(why);
        Play.EndPlanningPhase(session);
        if (silenced)
        {
            var bomber = Play.Own(peerB, Bomber);
            Play.UntilInAction(session, bomber);
            peerB.LocalPlayer.UseTarget((Target)bomber.GetAbility(Hush)!, null, Seen(peerB, mechanic)).Message.Should()
                .BeNullOrEmpty();
            Play.EndTurnOf(session, bomber);
        }
        else
        {
            foreach (var fighter in fighters)
                Hits(session, fighter, mechanic);
            foreach (var peer in session.Peers)
                peer.Game.Entities.GetById(mechanic.InstanceId).Should().BeNull("killed: 6 health, 3 damage twice");
        }

        Play.PlayActionPhase(session);
        HealthShouldBe(session, yard, 17, "the fix never landed");
    }

    [Fact]
    public void H36_AMachine_ShouldBeFixed_AlsoWhenItCantBeHealed_AnEnemysNot()
    {
        var session = FixScenario([Rig, Mechanic], [Fighter, Bomber, Mechanic]).Start();
        var (peerA, peerB) = (session.Peer(A), session.Peer(B));
        var rig = Play.Own(peerA, Rig);
        var mechanic = Play.Own(peerA, Mechanic).As<Unit>();
        var enemys = Play.Own(peerB, Mechanic).As<Unit>();
        ComeNextTo(session, mechanic, rig);
        Play.PlayActionPhase(session);
        ComeNextTo(session, enemys, Seen(peerB, rig));
        Play.PlayActionPhase(session);
        Hits(session, Play.Own(peerB, Fighter).As<Unit>(), rig);
        Play.PlayActionPhase(session);
        HealthShouldBe(session, rig, 6, "3 without armour, and 1 on hit");
        Fixes(peerB, enemys, rig, out _).Should().BeFalse("A's rig");

        Fixes(peerA, mechanic, rig, out var why).Should().BeTrue(why);
        var bomber = Play.Own(peerB, Bomber);
        Play.UntilInAction(session, bomber);
        peerB.LocalPlayer.UseTarget((Target)bomber.GetAbility(Hush)!, null, Seen(peerB, rig)).Message.Should()
            .BeNullOrEmpty();
        Play.PlayActionPhase(session);

        HealthShouldBe(session, rig, 8, "a change of its health, not a heal");
    }

    [Theory]
    [InlineData(0, 3)]
    [InlineData(1, 2)]
    public void H36_ATurningUnit_ShouldTurnATurnSooner_WhenFixed(int fixes, int turns)
    {
        IList<EntityId> a = [Rider, Mechanic], b = [Fighter, Mechanic];
        var session = FixScenario(a, b).Start();
        var peerA = session.Peer(A);
        var rider = Play.Own(peerA, Rider).As<Unit>();
        var mechanic = Play.Own(peerA, Mechanic).As<Unit>();
        ComeNextTo(session, mechanic, rider);
        Play.PlayActionPhase(session);
        Fixes(peerA, mechanic, rider, out var why).Should().BeFalse();
        why.Should().Be("Could not find Alighting which must exist.");

        peerA.LocalPlayer.UseInstant((Instant)rider.GetAbility(Alight)!).IsValid.Should().BeTrue();
        Play.Turn(session);
        for (var fix = 0; fix < fixes; fix++)
            Fixes(peerA, mechanic, rider, out why).Should().BeTrue(why);
        Play.EndPlanningPhase(session);

        var save = LowAgeCore.Save.Of(peerA.Game, SaveReplay.Serializer.Serialize, "test", DateTimeOffset.UtcNow);
        foreach (var played in new[] { session, FixScenario(a, b).Continuing(save).Start() })
        {
            for (var turn = 2; turn < turns; turn++)
            {
                Play.PlayActionPhase(played);
                foreach (var peer in played.Peers)
                    HoplitesOf(peer, A).Should().BeEmpty("still alighting");
                Play.EndPlanningPhase(played);
            }

            Play.PlayActionPhase(played);
            foreach (var peer in played.Peers)
            {
                HoplitesOf(peer, A).Should().ContainSingle("it turned as its wait ran out")
                    .Which.FullyDisabled.Should().BeFalse();
                peer.Game.Entities.GetById(rider.InstanceId).Should().BeNull();
            }
        }
    }

    //   0123456789
    // 4 ...ssRB...    steps s up to a rampart R next to a belfry B with a turret on it, both hurt: the mechanic below
    // 5 ......m...    the belfry (m) fixes the belfry, not the turret; the one up on the rampart fixes the turret
    [Fact]
    public void H36_ATower_ShouldBeFixedFromTheGround_TheMachineOnIt_OnlyFromUpNextToIt()
    {
        var session = Scenario([Yard, Leader, Mechanic, Mechanic], [Archer]).WithMap(Fortifications.FortField)
            .Start();
        var (peerA, peerB) = (session.Peer(A), session.Peer(B));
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
        var belfry = peerA.Game.Entities.All.OfType<Structure>().Single(each => each.Blueprint.Id.Equals(Belfry));
        var archer = UnitsOf(peerB, Archer).Single();
        Fortifications.WalkTo(session, archer, new Vector2Int(9, 6), highGround: false);
        Play.PlayActionPhase(session);

        HealthShouldBe(session, turret, 6, "assembled");
        Play.UntilInAction(session, archer);
        peerB.LocalPlayer.RequestAttack(archer, Seen(peerB, turret), AttackType.Ranged).Message.Should()
            .BeNullOrEmpty();
        session.Run();
        Play.PlayActionPhase(session);
        HealthShouldBe(session, turret, 4, "no armour against 2 damage");
        var towersHealth = (int)belfry.Stats.Health!.CurrentAmount;

        Fixes(peerA, below, turret, out _).Should().BeFalse("its crowbar doesn't reach up there");
        Fixes(peerA, below, belfry, out var why).Should().BeTrue(why);
        Fixes(peerA, up, turret, out why).Should().BeTrue(why);
        Play.Turn(session);

        HealthShouldBe(session, turret, 6, "fixed from up next to it");
        HealthShouldBe(session, belfry, towersHealth + 2, "fixed from the ground");
    }

    #endregion

    #region H37: attack overrides, aiming

    /// <summary>A's units in a row on the left, B's facing them, two tiles apart.</summary>
    private static ScenarioBuilder DuelScenario(IList<EntityId> a, IList<EntityId> b, string map)
        => Scenario(a, b).WithMap(map).WithOptions(new GameOptions(DeterministicInitiative: true, UseLineOfSight: false,
            ResearchEnabled: true));

    private const string Duel = """
        00.11...
        00.11...
        ........
        ........
        """;

    private static ValidationResult Attacks(Session session, Unit attacker, Entity target, AttackType type)
    {
        var peer = session.Peer(attacker.Player);
        Play.UntilInAction(session, attacker);
        var result = peer.LocalPlayer.RequestAttack(attacker, Seen(peer, target), type);
        session.Run();
        return result;
    }

    private static void EndActionOf(Session session, Unit unit)
    {
        if (session.Peers[0].Game.Turns.ActorInAction is { } inAction && inAction.Equals(unit))
            Play.EndTurnOf(session, unit);
    }

    [Theory]
    [InlineData(true, 5)]
    [InlineData(false, 1)]
    public void H37_AttackingWithAnAttackAnAbilityStandsInFor_ShouldExecuteIt_AsTheActionEnds_SpendingThatAttack(
        bool melee, int damage)
    {
        var session = DuelScenario([Duellist], [Fighter], Duel).Start();
        var peerA = session.Peer(A);
        var duellist = Play.Own(peerA, Duellist).As<Unit>();
        var fighter = Play.Own(session.Peer(B), Fighter).As<Unit>();
        var type = melee ? AttackType.Melee : AttackType.Ranged;
        Walk(session, duellist, fighter, 2);
        Play.UntilInAction(session, duellist);
        peerA.LocalPlayer.UseTarget((Target)duellist.GetAbility(melee ? Lunge : Volley)!, null, Seen(peerA, fighter))
            .Message.Should().Be("This ability is used by attacking.");
        peerA.LocalPlayer.CanUse(duellist.GetAbility(melee ? Lunge : Volley)!).Should().BeFalse();
        Seen(peerA, fighter).As<Actor>().Vitals.PreviewAttack(duellist, type).Should().ContainSingle()
            .Which.Damage.Should().Be(damage, "what the ability does, not the attack");

        Attacks(session, duellist, fighter, type).Message.Should().BeNullOrEmpty();

        EndActionOf(session, duellist);
        HealthShouldBe(session, fighter, 10 - damage, "the ability's damage, once");
        session.Log.OfType<EntityAttackedEvent>().Should().BeEmpty("it isn't an attack");
        session.Log.OfType<AbilityExecutionRequestedEvent>().Should()
            .ContainSingle(execution => execution.SourceActorId == duellist.InstanceId);
    }

    [Fact]
    public void H37_EachOverride_ShouldReachItsOwnArea_AndFallBackToTheAttack_OnlyWhereItsDataSays()
    {
        var session = DuelScenario([Duellist], [Fighter], Duel).Start();
        var peerA = session.Peer(A);
        var duellist = Play.Own(peerA, Duellist).As<Unit>();
        var fighter = Play.Own(session.Peer(B), Fighter).As<Unit>();
        Walk(session, duellist, fighter, 2);
        Attacks(session, duellist, fighter, AttackType.Melee).IsValid.Should().BeTrue("2 away, in the lunge's circle");
        EndActionOf(session, duellist);
        HealthShouldBe(session, fighter, 5, "lunged at");

        Attacks(session, duellist, fighter, AttackType.Melee).Message.Should()
            .Be("Invalid attack target.", "the lunge cools down, and its melee attack doesn't reach 2 away");
        Walk(session, duellist, fighter, 1);
        Attacks(session, duellist, fighter, AttackType.Melee).Message.Should().BeNullOrEmpty();

        session.Log.OfType<EntityAttackedEvent>().Should().ContainSingle("the attack itself, after the move");
        HealthShouldBe(session, fighter, 2, "its melee attack");
    }

    [Fact]
    public void H37_AUnitThatMustAttack_ShouldHaveToUseTheAbilityStandingIn_WhereItReaches()
    {
        var session = DuelScenario([Duellist], [Bomber, Fighter], Duel).Start();
        var (peerA, peerB) = (session.Peer(A), session.Peer(B));
        var duellist = Play.Own(peerA, Duellist).As<Unit>();
        var fighter = Play.Own(peerB, Fighter).As<Unit>();
        var bomber = Play.Own(peerB, Bomber).As<Unit>();
        peerB.LocalPlayer.UseTarget((Target)bomber.GetAbility(Goad)!, null, Seen(peerB, duellist)).Message.Should()
            .BeNullOrEmpty();
        Play.EndPlanningPhase(session);
        Play.UntilInAction(session, duellist);

        LocalPlayer.MustAttack(duellist).Should().BeTrue();
        peerA.LocalPlayer.EndTurn().Message.Should().Be("This unit must attack.");
        peerA.LocalPlayer.LegalAttacks(duellist).Should().Contain(attack => attack.AttackType.Equals(AttackType.Ranged)
                                                                            && attack.Target.Equals(fighter));
        Attacks(session, duellist, fighter, AttackType.Ranged).Message.Should().BeNullOrEmpty();
        EndActionOf(session, duellist);

        HealthShouldBe(session, fighter, 9, "the volley");
        session.Peers[0].Game.Turns.ActorInAction.Should().NotBe(duellist, "it attacked, so its action could end");
    }

    private const string AimField = """
        00.11.....
        00.11.....
        ..........
        ..........
        """;

    /// <summary>On every peer: the arbalests aiming at the unit.</summary>
    private static void AimedAtBy(Session session, Unit target, string because, params Unit[] arbalests)
    {
        foreach (var peer in session.Peers)
            Seen(peer, target).Behaviours.Where(behaviour => behaviour.Blueprint.Id.Equals(AimedAt))
                .Select(behaviour => behaviour.BelongsTo!.InstanceId).Should()
                .BeEquivalentTo(arbalests.Select(arbalest => arbalest.InstanceId), because);
    }

    private static void Shoots(Session session, Unit arbalest, Unit target)
    {
        Attacks(session, arbalest, target, AttackType.Ranged).Message.Should().BeNullOrEmpty();
        EndActionOf(session, arbalest);
    }

    [Fact]
    public void H37_AnArbalest_ShouldAimAtANewTarget_AndHitItEachActionAfter_AlsoInAContinuedGame()
    {
        IList<EntityId> a = [Arbalest], b = [Brute, Archer];
        var session = DuelScenario(a, b, AimField).Start();
        var arbalest = Play.Own(session.Peer(A), Arbalest).As<Unit>();
        var brute = Play.Own(session.Peer(B), Brute).As<Unit>();
        var archer = Play.Own(session.Peer(B), Archer).As<Unit>();

        Shoots(session, arbalest, archer);
        HealthShouldBe(session, archer, 6, "only aimed at");
        AimedAtBy(session, archer, "aimed at", arbalest);
        AimedAtBy(session, brute, "not aimed at");
        Play.PlayActionPhase(session);

        var save = LowAgeCore.Save.Of(session.Peer(A).Game, SaveReplay.Serializer.Serialize, "test", DateTimeOffset.UtcNow);
        foreach (var played in new[] { session, DuelScenario(a, b, AimField).Continuing(save).Start() })
        {
            var shooter = Seen(played.Peer(A), arbalest);
            Seen(played.Peer(A), archer).As<Actor>().Vitals.PreviewAttack(shooter, AttackType.Ranged).Should()
                .ContainSingle().Which.Damage.Should().Be(2);
            Seen(played.Peer(A), brute).As<Actor>().Vitals.PreviewAttack(shooter, AttackType.Ranged).Should().BeEmpty();

            Shoots(played, shooter, archer);
            HealthShouldBe(played, archer, 4, "hit: aimed at already");
            Play.PlayActionPhase(played);
            Shoots(played, shooter, archer);
            HealthShouldBe(played, archer, 2, "hit each action");
            Play.PlayActionPhase(played);
        }
    }

    [Fact]
    public void H37_AnAim_ShouldEnd_WhenTheTargetWalksOutOfTheArbalestsDistance_NotWhileItStaysWithin()
    {
        var session = DuelScenario([Arbalest], [Archer], AimField).Start();
        var arbalest = Play.Own(session.Peer(A), Arbalest).As<Unit>();
        var archer = Play.Own(session.Peer(B), Archer).As<Unit>();
        Shoots(session, arbalest, archer);
        Play.PlayActionPhase(session);

        Fortifications.WalkTo(session, archer, new Vector2Int(3, 2), highGround: false);
        AimedAtBy(session, archer, "still within the distance", arbalest);
        Shoots(session, arbalest, archer);
        HealthShouldBe(session, archer, 4, "hit");
        Play.PlayActionPhase(session);

        Fortifications.WalkTo(session, archer, new Vector2Int(6, 2), highGround: false);
        AimedAtBy(session, archer, "out of the distance");
    }

    [Fact]
    public void H37_AnAim_ShouldEnd_WhenTheTargetIsPushedOutOfTheArbalestsDistance()
    {
        var session = DuelScenario([Arbalest, Ram], [Archer], """
            ..........
            0000......
            00001.....
            0000......
            """).Start();
        var arbalest = Play.Own(session.Peer(A), Arbalest).As<Unit>();
        var archer = Play.Own(session.Peer(B), Archer).As<Unit>();
        var ram = Play.Own(session.Peer(A), Ram).As<Unit>();
        Fortifications.WalkTo(session, arbalest, new Vector2Int(0, 2), highGround: false);
        archer.PrimaryPosition.Should().Be(new Vector2Int(4, 2));
        Shoots(session, arbalest, archer);
        AimedAtBy(session, archer, "4 away", arbalest);
        Play.PlayActionPhase(session);

        Play.UntilInAction(session, ram);
        UseAt(session, ram, Shove, archer.PrimaryPosition);

        archer.PrimaryPosition.Should().Be(arbalest.PrimaryPosition + new Vector2Int(5, 0));
        AimedAtBy(session, archer, "pushed out");
    }

    [Fact]
    public void H37_TwoArbalests_ShouldAimEachOnItsOwn_AndADestroyedOnesAim_ShouldEnd()
    {
        var session = DuelScenario([Arbalest, Arbalest], [Brute, Bomber], AimField).Start();
        var arbalests = UnitsOf(session.Peer(A), Arbalest);
        var brute = Play.Own(session.Peer(B), Brute).As<Unit>();

        Shoots(session, arbalests[0], brute);
        AimedAtBy(session, brute, "one aims", arbalests[0]);
        var (health, shields) = (brute.Stats.Health!.CurrentAmount, brute.Stats.Shields?.CurrentAmount);
        Play.UntilInAction(session, arbalests[1]);
        Shoots(session, arbalests[1], brute);
        AimedAtBy(session, brute, "each its own", arbalests[0], arbalests[1]);
        (brute.Stats.Health.CurrentAmount, brute.Stats.Shields?.CurrentAmount).Should()
            .Be((health, shields), "the other's aim isn't its own");
        Play.PlayActionPhase(session);

        foreach (var peer in session.Peers)
            Seen(peer, arbalests[0]).Destroy(null);

        AimedAtBy(session, brute, "the destroyed one's ended", arbalests[1]);
    }

    //   0123456789
    // 4 ...ssRB...    a turret on the belfry B shoots a tile farther than on the ground; the belfry destroyed, it falls:
    //                 the aim it had only from up there ends
    [Fact]
    public void H37_ATurretOnABelfry_ShouldAimATileFarther_UntilTheBelfryIsDestroyed()
    {
        var session = Scenario([Yard, Leader, Mechanic, Mechanic], [Brute]).WithMap(Fortifications.FortField).Start();
        var (peerA, peerB) = (session.Peer(A), session.Peer(B));
        Fortifications.RaiseSteps(peerA, new Vector2Int(3, 4), new Vector2Int(4, 4));
        Fortifications.RaiseOn(peerA, Rampart, new Vector2Int(5, 4));
        Fortifications.RaiseOn(peerA, Belfry, new Vector2Int(6, 4));
        Play.EndPlanningPhase(session);
        var mechanics = PlacementAndBuildingScenarios.Mechanics(peerA);
        Fortifications.WalkTo(session, mechanics[0], new Vector2Int(5, 4), highGround: true);
        Play.PlayActionPhase(session);
        var preview = peerA.LocalPlayer.BeginPlacement(PlacementAndBuildingScenarios.AssembleOf(mechanics[0]), Turret);
        preview.MoveTo(new Vector2Int(6, 4)).Should().BeTrue();
        peerA.LocalPlayer.ConfirmPlacement(preview).Message.Should().BeNullOrEmpty();
        var turret = (Unit)preview.Entity;
        Play.Turn(session);
        Play.UntilInAction(session, mechanics[0]);
        peerA.LocalPlayer.UseTarget((Target)mechanics[0].GetAbility(Man)!, null, turret).Message.Should()
            .BeNullOrEmpty();
        session.Run();
        EndActionOf(session, mechanics[0]);
        var brute = Play.Own(peerB, Brute).As<Unit>();
        Fortifications.WalkTo(session, brute, new Vector2Int(11, 4), highGround: false);
        Play.PlayActionPhase(session);

        turret.IsOnHighGround.Should().BeTrue();
        Shoots(session, turret, brute);
        AimedAtBy(session, brute, "5 away, from up there", turret);
        Play.PlayActionPhase(session);

        foreach (var peer in session.Peers)
            peer.Game.Entities.All.OfType<Structure>().Single(each => each.Blueprint.Id.Equals(Belfry)).Destroy(null);
        Play.Turn(session);

        turret.IsOnHighGround.Should().BeFalse("it fell");
        AimedAtBy(session, brute, "out of its distance on the ground");
        Play.UntilInAction(session, turret);
        peerA.LocalPlayer.RequestAttack(turret, Seen(peerA, brute), AttackType.Ranged).Message.Should()
            .Be("Target must be within the allowed range.");
    }

    //   01234567890
    // 0 BB.....f...    the bombard marks a tile 6 away in the fog, where a fighter stands: its player sees that
    // 1 BB.........    tile alone until the blast at its next action's end
    private const string Range = """
        00.....1...
        00.....1...
        ...........
        ...........
        """;

    private static List<Doodad> ZonesOf(Peer peer) => peer.Game.Entities.All.OfType<Doodad>()
        .Where(doodad => doodad.Blueprint.Id.Equals(BlastZone)).ToList();

    private static void Bombards(Session session, Unit bombard, Vector2Int at, bool highGround = false)
    {
        var peer = session.Peer(bombard.Player);
        Play.UntilInAction(session, bombard);
        peer.LocalPlayer.RequestAttack(bombard, peer.Game.Map!.Grid.GetTile(at, highGround)!, AttackType.Ranged).Message
            .Should().BeNullOrEmpty();
        session.Run();
        EndActionOf(session, bombard);
    }

    //   01234567
    // 0 00.....1    the bombard (0) marks the fighter's tile (1), out of sight of the third player's (2)
    // 1 00......
    // 2 ........
    // 3 22......
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void H38_AMarkedTile_ShouldBeSeenByTheBombardsAllies_NotByAnotherTeam(bool allied)
    {
        var third = new Player
        {
            Id = 3, StableId = 2, Name = "Third", Faction = A.Faction, Ready = true,
            Team = allied ? A.Team : new Team(3)
        };
        var session = new ScenarioBuilder(Content([Bombard], [Fighter])).WithPlayers(A, B, third)
            .WithOptions(new GameOptions(DeterministicInitiative: true, UseLineOfSight: false, ResearchEnabled: true))
            .WithMap("""
            00.....1
            00......
            ........
            22......
            """).Start();
        var bombard = Play.Own(session.Peer(A), Bombard).As<Unit>();
        var fighter = Play.Own(session.Peer(B), Fighter).As<Unit>();
        var at = fighter.PrimaryPosition;
        Play.UntilInAction(session, bombard);
        Ground(session.Peer(third), at).IsVisibleTo(third).Should().BeFalse("it is in the fog for them");

        Bombards(session, bombard, at);

        foreach (var peer in session.Peers)
        {
            Ground(peer, at).IsVisibleTo(A).Should().BeTrue();
            Ground(peer, at).IsVisibleTo(third).Should().Be(allied);
        }
        var seenByThird = session.Peer(third);
        seenByThird.LocalPlayer.Sees(ZonesOf(seenByThird).Single()).Should().Be(allied, "the zone is on the tile");
    }

    [Fact]
    public void H38_ABombard_ShouldMarkATileInTheFog_SeeThatTile_AndBlastItAtTheEndOfItsNextAction()
    {
        IList<EntityId> a = [Bombard], b = [Fighter];
        var session = DuelScenario(a, b, Range).Start();
        var (peerA, peerB) = (session.Peer(A), session.Peer(B));
        var bombard = Play.Own(peerA, Bombard).As<Unit>();
        var fighter = Play.Own(peerB, Fighter).As<Unit>();
        var at = fighter.PrimaryPosition;
        bombard.Size.Should().Be(new Vector2Int(2, 2));
        Play.UntilInAction(session, bombard);
        peerA.LocalPlayer.Sees(Seen(peerA, fighter)).Should().BeFalse("it is in the fog");
        peerA.LocalPlayer.RequestAttack(bombard, Seen(peerA, fighter), AttackType.Ranged).Message.Should()
            .Be("The target is not visible.");

        Bombards(session, bombard, at);

        foreach (var peer in session.Peers)
        {
            var zone = ZonesOf(peer).Should().ContainSingle().Subject;
            (zone.PrimaryPosition, zone.Size).Should().Be((at, Vector2Int.One), "one tile, whatever the bombard's size");
            peer.LocalPlayer.Sees(zone).Should().BeTrue("both see its tile");
            foreach (var around in new[] { new Vector2Int(-1, 0), new Vector2Int(1, 0), new Vector2Int(0, 1) })
                Ground(peer, at + around).IsVisibleTo(A).Should().BeFalse($"{at + around} is only next to the zone");
        }
        HealthShouldBe(session, fighter, 10, "not blasted yet");
        peerA.LocalPlayer.Sees(Seen(peerA, fighter)).Should().BeTrue();
        Play.PlayActionPhase(session);

        var save = LowAgeCore.Save.Of(peerA.Game, SaveReplay.Serializer.Serialize, "test", DateTimeOffset.UtcNow);
        foreach (var played in new[] { session, DuelScenario(a, b, Range).Continuing(save).Start() })
        {
            var loading = Seen(played.Peer(A), bombard);
            var endedBefore = ActionsEnded(played, loading);
            HealthShouldBe(played, fighter, 10, "not until its action ends");

            Play.EndPlanningPhase(played);
            while (played.Peers[0].Game.Turns.ActorInAction is { } inAction)
            {
                inAction.Should().NotBe(loading, "its action, which goes to loading, ends by itself");
                HealthShouldBe(played, fighter, ActionsEnded(played, loading) > endedBefore ? 7 : 10,
                    "the bombard's ranged damage, as its action ended");
                Play.EndTurnOf(played, inAction);
            }

            ActionsEnded(played, loading).Should().Be(endedBefore + 1);
            HealthShouldBe(played, fighter, 7, "blasted once");
            foreach (var peer in played.Peers)
            {
                ZonesOf(peer).Should().BeEmpty();
                Ground(peer, at).IsVisibleTo(A).Should().BeFalse("the zone gave the vision");
            }
            Play.UntilInAction(played, loading);
            loading.ActionEconomy.CanMove.Should().BeTrue("it is done loading");
            loading.ActionEconomy.CanRangedAttack.Should().BeTrue();
        }
        session.Log.OfType<EntityAttackedEvent>().Should().BeEmpty("the blast is no attack");
    }

    [Fact]
    public void H38_ATileHoldingAPuddle_ShouldBeMarkedAndMuddiedAllTheSame()
    {
        var session = DuelScenario([Bombard], [Archer], Range).Start();
        var (peerA, peerB) = (session.Peer(A), session.Peer(B));
        var bombard = Play.Own(peerA, Bombard).As<Unit>();
        var archer = Play.Own(peerB, Archer).As<Unit>();
        var at = archer.PrimaryPosition;
        Play.UntilInAction(session, archer);
        peerB.LocalPlayer.UseTarget((Target)archer.GetAbility(Spill)!, Ground(peerB, at), null).Message.Should()
            .BeNullOrEmpty();
        EndActionOf(session, archer);

        Bombards(session, bombard, at);

        foreach (var peer in session.Peers)
        {
            ZonesOf(peer).Should().ContainSingle("a puddle there doesn't block it").Which.PrimaryPosition.Should().Be(at);
            peer.Game.Entities.All.OfType<Doodad>().Should().Contain(doodad => doodad.Blueprint.Id.Equals(Puddle));
        }
    }

    [Fact]
    public void H38_TwoBombards_ShouldBothMarkTheSameTile_AndBothBlastIt()
    {
        var session = DuelScenario([Bombard, Bombard], [Brute], """
            0000..11
            0000..11
            ........
            """).Start();
        var peerA = session.Peer(A);
        var brute = Play.Own(session.Peer(B), Brute).As<Unit>();
        var at = brute.PrimaryPosition;
        foreach (var bombard in UnitsOf(peerA, Bombard))
            Bombards(session, bombard, at);

        foreach (var peer in session.Peers)
            ZonesOf(peer).Should().HaveCount(2, "any number of it can be on a tile")
                .And.OnlyContain(zone => zone.PrimaryPosition.Equals(at));
        var before = brute.Stats.Health!.CurrentAmount + brute.Stats.Shields!.CurrentAmount;
        Play.PlayActionPhase(session);
        Play.Turn(session);

        foreach (var peer in session.Peers)
        {
            ZonesOf(peer).Should().BeEmpty();
            var seen = (Actor)Seen(peer, brute);
            (seen.Stats.Health!.CurrentAmount + seen.Stats.Shields!.CurrentAmount).Should()
                .Be(before - 2 * (3 - 1), "3 ranged damage less 1 armour, twice");
        }
    }

    // Whatever is aimed at a tile (a targeted ability, an attack standing in for one: above) may be aimed into the fog;
    // whatever is aimed at an entity needs it seen
    [Fact]
    public void H39_AnAbilityAimedAtATile_ShouldBeUsableInTheFog_OneAimedAtAnEntityNot()
    {
        var session = DuelScenario([Archer], [Fighter], """
            00.11...
            00.11...
            ........
            ........
            """).Start();
        var peerA = session.Peer(A);
        var archer = Play.Own(peerA, Archer).As<Unit>();
        var fighter = Seen(peerA, Play.Own(session.Peer(B), Fighter));
        var at = fighter.PrimaryPosition;
        Play.UntilInAction(session, archer);
        foreach (var peer in session.Peers)
            Ground(peer, at).ClearVisibleToPlayers();
        peerA.LocalPlayer.Sees(fighter).Should().BeFalse();

        peerA.LocalPlayer.UseTarget((Target)archer.GetAbility(Strike)!, Ground(peerA, at), fighter).Message.Should()
            .Be("The target is not visible.");
        peerA.LocalPlayer.UseTarget((Target)archer.GetAbility(Spill)!, Ground(peerA, at), fighter).Message.Should()
            .BeNullOrEmpty();
        EndActionOf(session, archer);

        foreach (var peer in session.Peers)
            peer.Game.Entities.All.OfType<Doodad>().Should().ContainSingle(doodad
                => doodad.Blueprint.Id.Equals(Puddle) && doodad.OccupyingPositions.Contains(at));
    }

    private static int ActionsEnded(Session session, Actor actor) => session.Log.OfType<ActionEndedRequestEvent>()
        .Count(end => end.ActorInAction == actor.InstanceId);

    [Theory]
    [InlineData("silenced")]
    [InlineData("stunned")]
    [InlineData("destroyed")]
    public void H38_AnInterruptedOrDestroyedBombard_ShouldNotBlast_AndItsZoneShouldGo(string how)
    {
        var session = DuelScenario([Bombard, Fighter], [Fighter, Bomber], Range).Start();
        var (peerA, peerB) = (session.Peer(A), session.Peer(B));
        var bombard = Play.Own(peerA, Bombard).As<Unit>();
        var fighter = Play.Own(peerB, Fighter).As<Unit>();
        var bomber = Play.Own(peerB, Bomber).As<Unit>();
        Bombards(session, bombard, fighter.PrimaryPosition);
        ZonesOf(peerB).Should().ContainSingle();

        if (how == "destroyed")
            foreach (var peer in session.Peers)
                Seen(peer, bombard).Destroy(null);
        else
        {
            Play.UntilInAction(session, bomber);
            Ground(peerB, bombard.PrimaryPosition).AddVisibleTo(B);
            peerB.LocalPlayer.UseTarget((Target)bomber.GetAbility(how == "silenced" ? Hush : Daze)!, null,
                Seen(peerB, bombard)).Message.Should().BeNullOrEmpty();
            Play.EndTurnOf(session, bomber);
        }

        foreach (var peer in session.Peers)
        {
            ZonesOf(peer).Should().BeEmpty(how);
            peer.Game.Entities.All.OfType<Actor>().Any(actor => Has(actor, Loading)).Should().BeFalse("nothing to load");
        }
        for (var turn = 0; turn < 3; turn++)
            Play.Turn(session);
        HealthShouldBe(session, fighter, 10, "never blasted");
    }

    [Fact]
    public void H38_ALedBombard_ShouldReachATileFarther()
    {
        var session = DuelScenario([Bombard, Captain], [Fighter], """
            00.......1..
            00.......1..
            ............
            ............
            """).Start();
        var peerA = session.Peer(A);
        var bombard = Play.Own(peerA, Bombard).As<Unit>();
        var captain = Play.Own(peerA, Captain).As<Unit>();
        var tooFar = Ground(peerA, bombard.PrimaryPosition + new Vector2Int(8, 0));
        Play.UntilInAction(session, bombard);
        peerA.LocalPlayer.RequestAttack(bombard, tooFar, AttackType.Ranged).Message.Should()
            .Be("Target must be within the allowed range.");
        EndActionOf(session, bombard);
        Play.UntilInAction(session, captain);
        peerA.LocalPlayer.UseTarget((Target)captain.GetAbility(Inspire)!, null, bombard).Message.Should()
            .BeNullOrEmpty();
        Play.EndTurnOf(session, captain);
        Play.PlayActionPhase(session);

        Bombards(session, bombard, tooFar.Position);

        ZonesOf(session.Peer(B)).Should().ContainSingle();
    }

    [Fact]
    public void H38_ABlast_ShouldHitEverythingOnItsTile_OnBothLevels_StructuresHarder()
    {
        var session = Scenario([Yard, Leader, Bombard, Fighter], [Brute]).WithMap(Fortifications.FortField).Start();
        var peerA = session.Peer(A);
        Fortifications.RaiseSteps(peerA, new Vector2Int(3, 4), new Vector2Int(4, 4));
        Fortifications.RaiseOn(peerA, Rampart, new Vector2Int(5, 4));
        Play.EndPlanningPhase(session);
        var bombard = Play.Own(peerA, Bombard).As<Unit>();
        var fighter = Play.Own(peerA, Fighter).As<Unit>();
        Fortifications.WalkTo(session, fighter, new Vector2Int(5, 4), highGround: true);
        var rampart = peerA.Game.Entities.All.OfType<Structure>().Single(each => each.Blueprint.Id.Equals(Rampart));
        foreach (var peer in session.Peers)
            Seen(peer, rampart).Stats.Heal(20, isShields: false);
        var (fightersHealth, rampartsHealth) = (Health(fighter), (int)rampart.Stats.Health!.CurrentAmount);
        Play.PlayActionPhase(session);

        Bombards(session, bombard, new Vector2Int(5, 4));
        Play.PlayActionPhase(session);
        Play.Turn(session);

        HealthShouldBe(session, fighter, fightersHealth - 3, "its own player's, up on the rampart");
        HealthShouldBe(session, rampart, rampartsHealth - 6, "below, with the bonus against structures, less its armour");
    }

    /// <summary>The unit walks until it is so many tiles away from the target, its last action not ended.</summary>
    private static void Walk(Session session, Unit unit, Entity target, int away)
    {
        var peer = session.Peer(unit.Player);
        for (var turn = 0; turn < 5 && Away(unit.PrimaryPosition) != away; turn++)
        {
            Play.UntilInAction(session, unit);
            var to = peer.Game.Movement.GetMoveTargets(unit).Where(point => Away(point.Position) >= away)
                .MinBy(point => Away(point.Position))!;
            peer.LocalPlayer.RequestMove(unit, to).Message.Should().BeNullOrEmpty();
            session.Run();
            if (away > 1 || Away(unit.PrimaryPosition) != away)
                EndActionOf(session, unit);
        }

        Away(unit.PrimaryPosition).Should().Be(away);
        return;

        int Away(Vector2Int position) => Seen(peer, target).OccupyingPositions
            .Min(at => Math.Max(Math.Abs(at.X - position.X), Math.Abs(at.Y - position.Y)));
    }

    #endregion

    [Fact]
    public void H40_ABarrage_ShouldHitItsTargetSeveralTimes_EachReducedByItsArmour_AsPreviewed()
    {
        var session = Scenario([Reactor], [Hauler]).WithMap("""
            ..............
            .00....1......
            .00...........
            ..............
            """).Start();
        var peerA = session.Peer(A);
        PlacementAndBuildingScenarios.Overhauled(session);
        Play.PlayActionPhase(session);
        var barrage = (Target)Play.Own(peerA, ReactorPrime).GetAbility(Barrage)!;
        var hauler = Play.EntityOf<Unit>(peerA, B, Hauler);

        barrage.PreviewDamage(null, hauler)[hauler].Should().Be((6, false), "3 hits of 3, each reduced by 1 armour");
        peerA.LocalPlayer.UseTarget(barrage, null, hauler).Message.Should().BeNullOrEmpty();
        Play.EndPlanningPhase(session);

        foreach (var peer in session.Peers)
            Play.EntityOf<Unit>(peer, B, Hauler).Stats.Health!.CurrentAmount.Should().Be(2);
    }
}
