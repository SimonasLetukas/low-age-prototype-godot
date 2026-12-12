using FluentAssertions;
using LowAgeTests.Core;
using static LowAgeTests.Runner.GameplayTestBlueprint;

namespace LowAgeTests.Runner;

using Actor = LowAgeCore.Actor;
using Structure = LowAgeCore.Structure;
using Target = LowAgeCore.Target;

/// <summary>
/// Catalogue section H of the headless runner plan (abilities), on the gameplay test blueprint. The rest of the
/// section comes with the abilities pack (milestone 4).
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
}
