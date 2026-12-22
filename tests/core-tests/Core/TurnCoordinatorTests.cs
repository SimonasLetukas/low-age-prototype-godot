using FluentAssertions;
using LowAgeCommon;
using Moq;

namespace LowAgeTests.Core;

public class TurnCoordinatorTests
{
    private readonly List<int> _players = [0, 1];
    private readonly List<IGameEvent> _raised = [];
    private readonly TurnCoordinator _sut;

    public TurnCoordinatorTests()
    {
        _sut = new TurnCoordinator(() => _players.ToList());
        _sut.EventRaised += e => _raised.Add(e);
    }

    [Fact]
    public void PlanningPhase_ShouldEnd_OnlyAfterEveryPlayerRequestedIt()
    {
        _sut.HandleEvent(PlanningEnd(player: 0));
        _sut.HandleEvent(PlanningEnd(player: 0));
        _raised.Should().BeEmpty();

        _sut.HandleEvent(PlanningEnd(player: 1));

        _raised.Should().ContainSingle().Which.Should().BeOfType<PlanningPhaseEndedResponseEvent>()
            .Which.CancelledCandidateEntities.Should().BeEmpty();
    }

    [Fact]
    public void PlanningPhaseEnd_ShouldConfirmPlacements_WithIncreasingCreationTokens()
    {
        var first = PlacementRequest(player: 0);
        var second = PlacementRequest(player: 1);
        _sut.HandleEvent(first);
        _sut.HandleEvent(second);

        EndPlanningPhase(keepRaised: true);

        _raised.OfType<EntityPlacedResponseEvent>().Select(e => (e.InstanceId, e.CreationToken))
            .Should().Equal((first.InstanceId, 1), (second.InstanceId, 2));
        _raised.Last().Should().BeOfType<PlanningPhaseEndedResponseEvent>();
    }

    [Fact]
    public void PlanningPhaseEnd_ShouldCancelCandidatesOfDifferentPlayersThatOverlap()
    {
        var mine = PlacementRequest(player: 0);
        var theirs = PlacementRequest(player: 1);
        var elsewhere = PlacementRequest(player: 1);
        _sut.HandleEvent(mine);
        _sut.HandleEvent(theirs);
        _sut.HandleEvent(elsewhere);

        _sut.HandleEvent(PlanningEnd(player: 0, Candidate(mine.InstanceId, new Vector2Int(5, 5), new Vector2Int(5, 6))));
        _sut.HandleEvent(PlanningEnd(player: 1, Candidate(theirs.InstanceId, new Vector2Int(5, 6)), 
            Candidate(elsewhere.InstanceId, new Vector2Int(9, 9))));

        _raised.OfType<EntityPlacedResponseEvent>().Should().ContainSingle()
            .Which.InstanceId.Should().Be(elsewhere.InstanceId);
        _raised.OfType<PlanningPhaseEndedResponseEvent>().Single().CancelledCandidateEntities
            .Should().BeEquivalentTo([mine.InstanceId, theirs.InstanceId]);
    }

    [Fact]
    public void PlanningPhaseEnd_ShouldNotConfirmPlacementsCancelledByTheirPlayer()
    {
        var cancelled = PlacementRequest(player: 0);
        _sut.HandleEvent(cancelled);
        _sut.HandleEvent(new EntityCandidatePlacementCancelledEvent 
            { InstanceId = cancelled.InstanceId, PlayerStableId = 0 });

        EndPlanningPhase(keepRaised: true);

        _raised.OfType<EntityPlacedResponseEvent>().Should().BeEmpty();
    }

    [Fact]
    public void PlannedActions_ShouldEnd_AfterEveryPlayerResolvedThePlanningPhaseEnd_ThenTheActionPhaseStarts()
    {
        EndPlanningPhase(turn: 3);

        _sut.HandleEvent(new PlanningPhaseEndResolvedEvent { PlayerStableId = 0 });
        _raised.Should().BeEmpty();
        
        _sut.HandleEvent(new PlanningPhaseEndResolvedEvent { PlayerStableId = 1 });
        _raised.Should().ContainSingle().Which.Should().BeOfType<PlannedActionsEndedEvent>()
            .Which.Turn.Should().Be(3);
        _raised.Clear();

        _sut.HandleEvent(new ActionEndResolvedEvent { PlayerStableId = 0 });
        _raised.Should().BeEmpty();
        _sut.HandleEvent(new ActionEndResolvedEvent { PlayerStableId = 1 });

        _raised.Should().ContainSingle().Which.Should().BeOfType<ActionPhaseStartedEvent>()
            .Which.Turn.Should().Be(3);
    }

    [Fact]
    public void PlannedActions_ShouldWaitForTheirAbilityExecutionsOnEveryPeer()
    {
        EndPlanningPhase();
        var execution = AbilityExecution();
        _sut.HandleEvent(execution);
        ResolvePlanningPhaseEnd();
        _raised.Should().BeEmpty();

        _sut.HandleEvent(Completed(execution, player: 0));
        _raised.Should().BeEmpty();
        _sut.HandleEvent(Completed(execution, player: 1));

        _raised.Should().ContainSingle().Which.Should().BeOfType<PlannedActionsEndedEvent>();
    }

    [Fact]
    public void ActionPhase_ShouldWaitForTheExecutionsThePlannedActionsEndRequested()
    {
        EndPlanningPhase();
        ResolvePlanningPhaseEnd();
        _raised.Clear();
        var execution = AbilityExecution();
        _sut.HandleEvent(execution);
        ResolvePlannedActionsEnd();
        _sut.HandleEvent(Completed(execution, player: 0));
        _raised.Should().BeEmpty();

        _sut.HandleEvent(Completed(execution, player: 1));

        _raised.Should().ContainSingle().Which.Should().BeOfType<ActionPhaseStartedEvent>();
    }

    [Fact]
    public void ASaveWithoutThePlannedActionsEnd_ShouldGoOn_FromItsActionPhaseStart()
    {
        EndPlanningPhase();
        ResolvePlanningPhaseEnd();
        _sut.HandleEvent(new ActionPhaseStartedEvent { Turn = 1 });
        _raised.Clear();
        var actor = Guid.NewGuid();

        _sut.HandleEvent(new ActionEndedRequestEvent { ActorInAction = actor });
        _sut.HandleEvent(new ActionEndResolvedEvent { PlayerStableId = 0 });
        _sut.HandleEvent(new ActionEndResolvedEvent { PlayerStableId = 1 });

        _raised.Should().ContainSingle().Which.Should().BeOfType<ActionEndedResponseEvent>()
            .Which.ActorInAction.Should().Be(actor, "the action's resolutions aren't taken for the planned actions'");
    }

    [Fact]
    public void NextAction_ShouldStart_AfterEveryPlayerResolvedTheActionEnd_AndAbilityExecutionsCompleted()
    {
        StartActionPhase();
        var actor = Guid.NewGuid();
        _sut.HandleEvent(new ActionEndedRequestEvent { ActorInAction = actor });
        var execution = AbilityExecution();
        _sut.HandleEvent(execution);

        _sut.HandleEvent(new ActionEndResolvedEvent { PlayerStableId = 0 });
        _sut.HandleEvent(new ActionEndResolvedEvent { PlayerStableId = 1 });
        _sut.HandleEvent(Completed(execution, player: 0));
        _raised.Should().BeEmpty();
        _sut.HandleEvent(Completed(execution, player: 1));

        _raised.Should().ContainSingle().Which.Should().BeOfType<ActionEndedResponseEvent>()
            .Which.ActorInAction.Should().Be(actor);
        
        _sut.HandleEvent(new ActionEndResolvedEvent { PlayerStableId = 1 });
        _raised.Should().ContainSingle("the action end was already responded to");
    }

    [Fact]
    public void ActionEndResolved_ShouldBeIgnored_WhilePlanningPhaseEndIsUnresolved()
    {
        _sut.HandleEvent(new ActionEndedRequestEvent { ActorInAction = Guid.NewGuid() });
        EndPlanningPhase();

        _sut.HandleEvent(new ActionEndResolvedEvent { PlayerStableId = 0 });
        _sut.HandleEvent(new ActionEndResolvedEvent { PlayerStableId = 1 });

        _raised.Should().BeEmpty();
    }

    private void EndPlanningPhase(int turn = 1, bool keepRaised = false)
    {
        foreach (var player in _players)
            _sut.HandleEvent(PlanningEnd(player, turn: turn));
        
        if (keepRaised is false)
            _raised.Clear();
    }

    private void ResolvePlanningPhaseEnd()
    {
        foreach (var player in _players)
            _sut.HandleEvent(new PlanningPhaseEndResolvedEvent { PlayerStableId = player });
    }

    private void ResolvePlannedActionsEnd()
    {
        foreach (var player in _players)
            _sut.HandleEvent(new ActionEndResolvedEvent { PlayerStableId = player });
    }

    private void StartActionPhase()
    {
        EndPlanningPhase();
        ResolvePlanningPhaseEnd();
        ResolvePlannedActionsEnd();
        _raised.Clear();
    }

    private static PlanningPhaseEndedRequestEvent PlanningEnd(int player, params CandidateEntity[] candidates)
        => PlanningEnd(player, turn: 1, candidates);

    private static PlanningPhaseEndedRequestEvent PlanningEnd(int player, int turn, 
        params CandidateEntity[] candidates) => new()
    {
        Turn = turn,
        PlayerStableId = player,
        CandidateEntities = candidates
    };

    private static CandidateEntity Candidate(Guid entityId, params Vector2Int[] positions) => new()
    {
        EntityId = entityId,
        OccupyingPositions = positions
    };

    private static EntityPlacedRequestEvent PlacementRequest(int player) => new()
    {
        BlueprintId = UnitId.Slave,
        MapPosition = new Vector2Int(0, 0),
        Cost = [],
        InstanceId = Guid.NewGuid(),
        ActorRotation = IsometricRotation.BottomRight,
        PlayerStableId = player
    };

    private static AbilityExecutionRequestedEvent AbilityExecution() => new()
    {
        SourceActorId = Guid.NewGuid(),
        AbilityId = new AbilityId("test", true),
        Focus = Mock.Of<IAbilityFocus>()
    };

    private static AbilityExecutionCompletedEvent Completed(AbilityExecutionRequestedEvent execution, int player) => new()
    {
        PlayerStableId = player,
        AbilityExecutionRequestedEventId = execution.Id
    };
}
