using FluentAssertions;
using LowAgeRunner;
using LowAgeTests.Core;
using static LowAgeTests.Runner.GameplayTestBlueprint;

namespace LowAgeTests.Runner;

/// <summary>
/// The liveness and runaway checks of the bot games (<see cref="Liveness"/>): each is triggered on purpose, and a
/// correct game passes them.
/// </summary>
public class LivenessTests
{
    private static Player A => CoreTestData.Revelators;

    private static Session Start() => Scenario([Leader, Fighter, Builder]).WithMap("""
        000.....
        000.....
        ........
        ........
        .....111
        .....111
        """).Start();

    [Fact]
    public void ACorrectGame_ShouldPassTheLivenessChecks_AndBeMeasuredPerTurn()
    {
        var session = Start();
        var liveness = Liveness.Of(session);
        var found = new List<string>();
        liveness.Found += (_, finding) => found.Add(finding.Kind);

        for (var turn = 0; turn < 3; turn++)
        {
            Play.Turn(session);
            liveness.Verify();
        }
        liveness.Finish();

        found.Should().BeEmpty();
        liveness.Turns.Should().NotBeEmpty().And.OnlyContain(turn => turn.Events > 0 && turn.DominantEvents != "");
    }

    [Fact]
    public void AnExecutionNotAcknowledgedByEveryPlayer_ShouldBeFound()
    {
        var requested = new AbilityExecutionRequestedEvent
        {
            SourceActorId = Guid.NewGuid(),
            AbilityId = Hex,
            Focus = new LowAgeCore.InstantFocus
            {
                Reservation = new AbilityReservationResult
                    { PlayerStableId = 0, ActionWasReserved = false, ReservedConsumableResources = [] }
            }
        };
        List<IGameEvent> log =
        [
            requested,
            new AbilityExecutionCompletedEvent { PlayerStableId = 0, AbilityExecutionRequestedEventId = requested.Id }
        ];
        var liveness = new Liveness([0, 1], () => log);
        var found = new List<string>();
        liveness.Found += (_, finding) => found.Add(finding.Kind);

        liveness.Verify();

        found.Should().Equal("Liveness: an ability execution wasn't acknowledged by every player");
    }

    [Fact]
    public void AnActionPhaseWithMoreActionsThanActors_ShouldBeFound()
    {
        var session = Start();
        Play.EndPlanningPhase(session);
        var game = session.Peer(A).Game;
        var liveness = new Liveness([0, 1], () => session.Log);
        var found = new List<string>();
        liveness.Found += (_, finding) => found.Add(finding.Kind);

        liveness.Applied(game, new ActionPhaseStartedEvent { Turn = game.Turns.CurrentTurn });
        for (var action = 0; action <= game.Turns.CurrentInitiativeQueue.Count; action++)
            liveness.Applied(game, new ActionEndedRequestEvent { ActorInAction = Guid.NewGuid() });

        found.Should().Equal("Liveness: an action phase took more actions than it had actors");
    }

    [Fact]
    public void ARunawayTurn_ShouldBeStopped_AndReportedWithItsDominantEvents()
    {
        var game = Start().Peer(A).Game;
        var liveness = new Liveness([0, 1], () => [], maximumEventsPerTurn: 10);
        var found = new List<BotFinding>();
        liveness.Found += (_, finding) => found.Add(finding);

        var applying = () =>
        {
            for (var trigger = 0; trigger < 20; trigger++)
                liveness.Applied(game, new EntityAttackedEvent
                    { SourceId = Guid.NewGuid(), TargetId = Guid.NewGuid(), AttackType = AttackType.Melee });
        };

        applying.Should().Throw<RunawayException>();
        found.Should().ContainSingle(finding => finding.Kind == "Runaway: too many events in a turn"
                                                && finding.Detail.Contains("EntityAttackedEvent 11"));
    }
}
