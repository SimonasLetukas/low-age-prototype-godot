using FluentAssertions;
using LowAgeRunner;
using LowAgeTests.Core;
using static LowAgeTests.Runner.GameplayTestBlueprint;

namespace LowAgeTests.Runner;

using Actor = LowAgeCore.Actor;
using Instant = LowAgeCore.Instant;
using Target = LowAgeCore.Target;
using Unit = LowAgeCore.Unit;

/// <summary>
/// Scenario section J (testing.md, "Scenario sections and names") (game end), on the gameplay test blueprint: losing the
/// key unit (J1) or the last entity on the map (J3), resigning (J6). Losing the key
/// structure is in <see cref="BlueprintSmokeScenarios"/>; enemies appearing and hiding (J2) in
/// <see cref="MovementAndVisionScenarios"/> (F6).
/// </summary>
public class GameEndScenarios
{
    private static Player A => CoreTestData.Revelators;
    private static Player B => CoreTestData.Uee;

    [Fact]
    public void J1_LosingTheKeyUnit_ShouldEndTheGameOnEveryPeer_RefuseFurtherCommands_AndReplayToTheSameResult()
    {
        IList<EntityId> startingEntities = [Leader, Fighter];
        var session = Scenario(startingEntities).WithMap("00..11").Start();
        var peerB = session.Peer(B);
        peerB.LocalPlayer.UseTarget((Target)Play.Own(peerB, Fighter).GetAbility(Smite)!, null,
            Play.EntityOf<Actor>(peerB, A, Leader)).IsValid.Should().BeTrue();

        Play.EndPlanningPhase(session);

        foreach (var peer in session.Peers)
        {
            peer.Game.Defeat.IsDefeated(A).Should().BeTrue("faction A's leader died: its champion buff's final effect");
            peer.Game.Defeat.IsDefeated(B).Should().BeFalse();
            peer.Game.Defeat.IsGameOver.Should().BeTrue();
            peer.Game.Entities.All.Should().NotContain(entity => entity.Player.Equals(A), "the loser's entities go");
            peer.Game.Entities.All.Should().Contain(entity => entity.Player.Equals(B));
        }

        var fighterB = (Unit)Play.Own(peerB, Fighter);
        peerB.LocalPlayer.EndTurn().Message.Should().Be("The game is over.");
        peerB.LocalPlayer.UseInstant((Instant)fighterB.GetAbility(Rally)!).IsValid.Should().BeFalse();
        peerB.LocalPlayer.RequestMove(fighterB, peerB.Game.Map!.Grid.GetTile(fighterB.PrimaryPosition, false)!.Point!)
            .Message.Should().Be("The game is over.");

        // The game's own save replays to the same end, from every player's perspective
        var save = Save.Of(peerB.Game, SaveReplay.Serializer.Serialize, "", DateTimeOffset.UnixEpoch);
        var expected = GameSnapshot.Capture(peerB.Game, sharedOnly: true);
        foreach (var player in new[] { A, B })
        {
            var replayed = SaveReplay.Replay(Content(startingEntities), Save.FromJson(save.ToJson()), player.StableId,
                new GameOptions(UseLineOfSight: false));
            replayed.Defeat.IsDefeated(A).Should().BeTrue();
            GameSnapshot.Capture(replayed, sharedOnly: true).Should().Be(expected);
        }
    }

    [Fact]
    public void J1_LosingTheKeyUnitAtTheStartOfItsOwnAction_ShouldEndTheGame_WithNoActionOrPhaseAfterIt()
    {
        IList<EntityId> startingEntities = [Leader, Archer];
        var session = Scenario(startingEntities).WithMap("""
            ........
            ..0011..
            ..0011..
            ........
            """).Start();
        var peerB = session.Peer(B);
        var leaderA = Play.EntityOf<Unit>(peerB, A, Leader);
        var archerB = Play.Own(peerB, Archer);
        Play.UntilInAction(session, archerB);
        peerB.LocalPlayer.UseTarget((Target)archerB.GetAbility(Spill)!,
            peerB.Game.Map!.Grid.GetTile(leaderA.PrimaryPosition, false)!, null).Message.Should().BeNullOrEmpty();
        session.Run();
        Play.EndTurnOf(session, archerB);
        foreach (var peer in session.Peers)
            ((Unit)peer.Game.Entities.GetById(leaderA.InstanceId)!).Stats.Health!.Apply(Change.SetCurrent, 1);
        var afterTheEnd = new List<string>();
        foreach (var peer in session.Peers)
        {
            var game = peer.Game;
            game.Turns.WhenActionStarted += actor =>
            {
                if (game.Defeat.IsGameOver)
                    afterTheEnd.Add($"{actor.Blueprint.Id}'s action started");
            };
            game.Turns.WhenPhaseStarted += (turn, phase) =>
            {
                if (game.Defeat.IsGameOver)
                    afterTheEnd.Add($"turn {turn}'s {phase} phase started");
            };
        }

        for (var actions = 0; actions < 20 && peerB.Game.Defeat.IsGameOver is false; actions++)
        {
            if (peerB.Game.Turns.CurrentPhase.Equals(TurnPhase.Planning))
                Play.EndPlanningPhase(session);
            else
                Play.EndTurnOf(session, peerB.Game.Turns.ActorInAction!);
        }

        session.Run();
        session.Log.OfType<GameLostEvent>().Should().ContainSingle()
            .Which.PlayerStableId.Should().Be(A.StableId, "the mud hurt faction A's leader when its action started");
        session.Log.SkipWhile(e => e is not GameLostEvent).OfType<ActionEndedResponseEvent>().Should()
            .NotBeEmpty("the server still ends the action the loss came in");
        afterTheEnd.Should().BeEmpty();
        foreach (var peer in session.Peers)
        {
            peer.Game.Defeat.IsGameOver.Should().BeTrue();
            peer.Game.Turns.CurrentTurn.Should().Be(2);
            peer.Game.Turns.CurrentPhase.Should().Be(TurnPhase.Action);
        }

        var save = Save.Of(peerB.Game, SaveReplay.Serializer.Serialize, "", DateTimeOffset.UnixEpoch);
        var expected = GameSnapshot.Capture(peerB.Game, sharedOnly: true);
        foreach (var player in new[] { A, B })
            GameSnapshot.Capture(SaveReplay.Replay(Content(startingEntities), Save.FromJson(save.ToJson()),
                    player.StableId, new GameOptions(UseLineOfSight: false)), sharedOnly: true)
                .Should().Be(expected);
    }
    [Fact]
    public void J3_LosingTheLastEntity_ShouldEndTheGameOnEveryPeer_AndReplayToTheSameResult()
    {
        IList<EntityId> entitiesA = [Leader, Fighter];
        IList<EntityId> entitiesB = [Fighter];
        var session = Scenario(entitiesA, entitiesB).WithMap("00..11").Start();
        var peerA = session.Peer(A);
        peerA.LocalPlayer.UseTarget((Target)Play.Own(peerA, Fighter).GetAbility(Smite)!, null,
            Play.EntityOf<Actor>(peerA, B, Fighter)).IsValid.Should().BeTrue();

        Play.EndPlanningPhase(session);

        session.Log.OfType<GameLostEvent>().Should().ContainSingle()
            .Which.PlayerStableId.Should().Be(B.StableId, "faction B's only entity was destroyed");
        foreach (var peer in session.Peers)
        {
            peer.Game.Defeat.IsDefeated(B).Should().BeTrue();
            peer.Game.Defeat.IsDefeated(A).Should().BeFalse();
            peer.Game.Defeat.IsGameOver.Should().BeTrue();
        }

        var save = Save.Of(peerA.Game, SaveReplay.Serializer.Serialize, "", DateTimeOffset.UnixEpoch);
        var expected = GameSnapshot.Capture(peerA.Game, sharedOnly: true);
        foreach (var player in new[] { A, B })
        {
            var replayed = SaveReplay.Replay(Content(entitiesA, entitiesB), Save.FromJson(save.ToJson()),
                player.StableId, new GameOptions(UseLineOfSight: false));
            replayed.Defeat.IsDefeated(B).Should().BeTrue();
            GameSnapshot.Capture(replayed, sharedOnly: true).Should().Be(expected);
        }
    }

    [Fact]
    public void J3_LosingTheKeyUnit_AsTheLastEntity_ShouldBeOneLoss()
    {
        var session = Scenario([Leader], [Fighter]).WithMap("00..11").Start();
        var peerB = session.Peer(B);
        peerB.LocalPlayer.UseTarget((Target)Play.Own(peerB, Fighter).GetAbility(Smite)!, null,
            Play.EntityOf<Actor>(peerB, A, Leader)).IsValid.Should().BeTrue();

        Play.EndPlanningPhase(session);

        session.Log.OfType<GameLostEvent>().Should().ContainSingle(
                "the leader's death and having no entity left are the same loss")
            .Which.PlayerStableId.Should().Be(A.StableId);
        session.Peers.Should().OnlyContain(peer => peer.Game.Defeat.IsGameOver);
    }

    [Fact]
    public void J4_ADefeatedPlayersEntities_ShouldSetNothingOff()
    {
        var session = Scenario([Leader, Rider], [Fighter]).WithMap("00..11").Start();
        var peerB = session.Peer(B);
        peerB.LocalPlayer.UseTarget((Target)Play.Own(peerB, Fighter).GetAbility(Smite)!, null,
            Play.EntityOf<Actor>(peerB, A, Leader)).IsValid.Should().BeTrue();

        Play.EndPlanningPhase(session);

        foreach (var peer in session.Peers)
        {
            peer.Game.Defeat.IsDefeated(A).Should().BeTrue();
            peer.Game.Entities.All.Should().NotContain(entity => entity.Player.Equals(A),
                "the loser's rider went without reemerging: a defeat sets nothing off");
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void J5_AKeyStructureReplacedByAnother_ShouldNotLoseTheGame_AsTheOnlyEntityEither_ButItsSuccessorsLossShould(
        bool isTheOnlyOne)
    {
        IList<EntityId> entitiesOfA = isTheOnlyOne ? [Reactor] : [Reactor, Fighter];
        ScenarioBuilder Field() => Scenario(entitiesOfA, [Fighter]).WithMap(Fortifications.FortField);
        var session = Field().Start();

        PlacementAndBuildingScenarios.Overhauled(session);
        Play.PlayActionPhase(session);
        Play.Turn(session);

        session.Log.OfType<GameLostEvent>().Should().BeEmpty();
        foreach (var peer in session.Peers)
        {
            peer.Game.Defeat.IsDefeated(A).Should().BeFalse();
            peer.Game.Entities.All.Count(entity => entity.Player.Equals(A)).Should().Be(entitiesOfA.Count);
        }

        var save = Save.Of(session.Peer(A).Game, SaveReplay.Serializer.Serialize, "test", DateTimeOffset.UtcNow);
        foreach (var going in new[] { session, Field().Continuing(save).Start() })
        {
            foreach (var peer in going.Peers)
                Play.EntityOf<Actor>(peer, A, ReactorPrime).Behaviours.Should()
                    .ContainSingle(behaviour => behaviour.Blueprint.Id.Equals(CoreBuff));
            var peerB = going.Peer(B);
            Fortifications.WalkTo(going, (Unit)Play.Own(peerB, Fighter),
                Play.EntityOf<Actor>(peerB, A, ReactorPrime).PrimaryPosition + new LowAgeCommon.Vector2Int(3, 3), false);
            Play.PlayActionPhase(going);
            peerB.LocalPlayer.UseTarget((Target)Play.Own(peerB, Fighter).GetAbility(Smite)!, null,
                Play.EntityOf<Actor>(peerB, A, ReactorPrime)).Message.Should().BeNullOrEmpty();
            Play.EndPlanningPhase(going);

            going.Log.OfType<GameLostEvent>().Should().ContainSingle().Which.PlayerStableId.Should().Be(A.StableId);
            foreach (var peer in going.Peers)
                peer.Game.Defeat.IsDefeated(A).Should().BeTrue("the new one is the key structure");
        }
    }

    [Theory]
    [InlineData("while planning")]
    [InlineData("after ending the planning phase")]
    [InlineData("in the other's action")]
    public void J6_Resigning_ShouldLoseTheGameOnEveryPeer_AtAnyTime_AndReplayToTheSameResult(string when)
    {
        IList<EntityId> startingEntities = [Leader, Fighter];
        var session = Scenario(startingEntities).WithMap("00..11").Start();
        var (peerA, peerB) = (session.Peer(A), session.Peer(B));
        var fighterB = (Unit)Play.Own(peerB, Fighter);
        if (when == "after ending the planning phase")
            peerA.LocalPlayer.EndTurn().IsValid.Should().BeTrue();
        if (when == "in the other's action")
            Play.UntilInAction(session, fighterB);

        peerA.LocalPlayer.CanResign().IsValid.Should().BeTrue();
        peerA.LocalPlayer.Resign().IsValid.Should().BeTrue();
        peerA.LocalPlayer.Resign().Message.Should().Be("You already lost.");
        session.Run();

        session.Log.OfType<GameLostEvent>().Should().ContainSingle().Which.Should().BeOfType<PlayerResignedEvent>()
            .Which.PlayerStableId.Should().Be(A.StableId);
        foreach (var peer in session.Peers)
        {
            peer.Game.Defeat.IsDefeated(A).Should().BeTrue();
            peer.Game.Defeat.IsDefeated(B).Should().BeFalse();
            peer.Game.Defeat.IsGameOver.Should().BeTrue();
            peer.Game.Entities.All.Should().OnlyContain(entity => entity.Player.Equals(B));
            peer.LocalPlayer.CanResign().Message.Should().Be("The game is over.");
        }

        var save = Save.Of(peerB.Game, SaveReplay.Serializer.Serialize, "", DateTimeOffset.UnixEpoch);
        var expected = GameSnapshot.Capture(peerB.Game, sharedOnly: true);
        foreach (var player in new[] { A, B })
        {
            var replayed = SaveReplay.Replay(Content(startingEntities), Save.FromJson(save.ToJson()), player.StableId,
                new GameOptions(UseLineOfSight: false));
            replayed.Defeat.IsDefeated(A).Should().BeTrue();
            GameSnapshot.Capture(replayed, sharedOnly: true).Should().Be(expected);
        }
    }

    [Fact]
    public void J6_WhatWasRequestedBeforeAResignationArrived_ShouldChangeNothing_NorShouldTheOtherLoseByResigningToo()
    {
        var session = Scenario([Leader, Fighter]).WithMap("00..11").Start();
        var (peerA, peerB) = (session.Peer(A), session.Peer(B));
        var fighterB = (Unit)Play.Own(peerB, Fighter);
        Play.UntilInAction(session, fighterB);
        var from = fighterB.PrimaryPosition;

        peerA.LocalPlayer.Resign().IsValid.Should().BeTrue();
        peerB.LocalPlayer.RequestMove(fighterB, peerB.LocalPlayer.GetMoveTargets(fighterB)
            .First(point => point.Position != from)).IsValid.Should().BeTrue("the resignation didn't arrive yet");
        peerB.LocalPlayer.Resign().IsValid.Should().BeTrue();
        session.Run();

        session.Log.SkipWhile(e => e is not PlayerResignedEvent).Select(e => e.GetType()).Should()
            .ContainInOrder(typeof(PlayerResignedEvent), typeof(UnitMovedAlongPathEvent), typeof(PlayerResignedEvent));
        foreach (var peer in session.Peers)
        {
            peer.Game.Defeat.IsDefeated(A).Should().BeTrue();
            peer.Game.Defeat.IsDefeated(B).Should().BeFalse("the first to resign lost");
            peer.Game.Entities.GetById(fighterB.InstanceId)!.PrimaryPosition.Should().Be(from);
        }
    }

    [Fact]
    public void J6_WhatIsPlacedWhenAResignationArrives_ShouldNotComeToTheMap()
    {
        var session = Scenario([Leader, Builder]).WithMap(PlacementAndBuildingScenarios.Field).Start();
        foreach (var peer in session.Peers)
        {
            var construct = (LowAgeCore.Build)Play.Own(peer, Builder).GetAbility(Construct)!;
            PlacementAndBuildingScenarios.TryPlace(peer, peer.LocalPlayer.BeginPlacement(construct, Marker))
                .Message.Should().BeNullOrEmpty();
        }
        var before = session.Peers[0].Game.Entities.All.Count(entity => entity.Player.Equals(B));

        // B ends the phase before A's resignation arrives there: the server still places what both planned
        session.Peer(A).LocalPlayer.EndTurn();
        session.Peer(A).LocalPlayer.Resign().IsValid.Should().BeTrue();
        session.Peer(B).LocalPlayer.EndTurn();
        session.Run();
        session.Log.SkipWhile(e => e is not PlayerResignedEvent).OfType<EntityPlacedResponseEvent>().Should().NotBeEmpty();

        foreach (var peer in session.Peers)
        {
            peer.Game.Entities.All.Should().OnlyContain(entity => entity.Player.Equals(B));
            peer.Game.Entities.All.Count(entity => entity.Lifecycle.IsOnEveryPeer).Should().Be(before);
        }
    }

    [Fact]
    public void J6_WhatTheOtherPlannedWhenAResignationArrives_ShouldStayTheirOwn_AndReplayToTheSameSharedState()
    {
        var session = Scenario([Leader, Builder]).WithMap(PlacementAndBuildingScenarios.Field).Start();
        var peerB = session.Peer(B);
        var before = Play.Stockpile(peerB, B, Material);
        PlacementAndBuildingScenarios.TryPlace(peerB, peerB.LocalPlayer.BeginPlacement(
            (LowAgeCore.Build)Play.Own(peerB, Builder).GetAbility(Construct)!, Marker)).Message.Should().BeNullOrEmpty();
        Play.Stockpile(peerB, B, Material).Should().BeLessThan(before, "the plan has paid already");

        session.Peer(A).LocalPlayer.Resign().IsValid.Should().BeTrue();
        session.Run();

        var expected = GameSnapshot.Capture(peerB.Game, sharedOnly: true);
        GameSnapshot.Capture(session.Peer(A).Game, sharedOnly: true).Should().Be(expected);
        var save = Save.Of(peerB.Game, SaveReplay.Serializer.Serialize, "", DateTimeOffset.UnixEpoch);
        foreach (var player in new[] { A, B })
            GameSnapshot.Capture(SaveReplay.Replay(Content([Leader, Builder]), Save.FromJson(save.ToJson()), player.StableId,
                new GameOptions(UseLineOfSight: false)), sharedOnly: true).Should().Be(expected);
    }
}
