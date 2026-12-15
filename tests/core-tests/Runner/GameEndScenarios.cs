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
/// Scenario section J (testing.md, "Scenario sections and names") (game end), on the gameplay test blueprint. Losing the key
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
}
