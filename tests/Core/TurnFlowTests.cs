using FluentAssertions;
using LowAgeCommon;
using LowAgeData.Domain.Common;

namespace LowAgeTests.Core;

public class TurnFlowTests
{
    private const int LocalPlayer = 0;
    private const int OtherPlayer = 1;

    private readonly List<TestActor> _actors = [];
    private readonly List<CandidateEntity> _candidates = [];
    private readonly List<string> _log = [];
    private readonly List<IGameEvent> _sent = [];
    private readonly TurnFlow<TestActor> _sut;

    public TurnFlowTests()
    {
        _sut = new TurnFlow<TestActor>(() => _actors.ToList(), () => _candidates.ToList(), () => LocalPlayer);
        
        _sut.PlanningPhaseEndRequested += e => _sent.Add(e);
        _sut.PlanningPhaseEndResolved += e => _sent.Add(e);
        _sut.ActionEndRequested += e => _sent.Add(e);
        _sut.ActionEndResolved += e => _sent.Add(e);
        
        _sut.PhaseStarted += (turn, phase) => _log.Add($"started {turn} {phase}");
        _sut.PhaseEnded += (turn, phase) => _log.Add($"ended {turn} {phase}");
        _sut.ActionStarted += actor => _log.Add($"action started {actor.Name}");
        _sut.ActionEnded += actor => _log.Add($"action ended {actor.Name}");
        _sut.InitiativeQueueUpdated += queue => _log.Add($"queue [{string.Join(",", queue.Select(a => a.Name))}]");
    }

    [Fact]
    public void InitializationRound_ShouldEndTurnZero_AndStartFirstPlanningPhase()
    {
        _actors.Add(new TestActor("a", LocalPlayer));
        
        _sut.RequestEnd();
        _sut.HandleEvent(new PlanningPhaseEndedResponseEvent { CancelledCandidateEntities = [] });
        _sut.HandleEvent(new ActionPhaseStartedEvent { Turn = 0 });

        _log.Should().Equal("ended 0 TurnPhase.Planning", "started 0 TurnPhase.Action", "queue []", "ended 0 TurnPhase.Action", 
            "started 1 TurnPhase.Planning");
        _sut.CurrentTurn.Should().Be(1);
        _sut.CurrentPhase.Should().Be(TurnPhase.Planning);
        _sent.Select(e => e.GetType()).Should().Equal(typeof(PlanningPhaseEndedRequestEvent), 
            typeof(PlanningPhaseEndResolvedEvent));
    }

    [Fact]
    public void RequestEnd_InPlanningPhase_ShouldSendCandidatesOnce_UntilTheActionPhaseStarts()
    {
        StartFirstPlanningPhase();
        var candidate = new CandidateEntity { EntityId = Guid.NewGuid(), OccupyingPositions = [new Vector2Int(1, 2)] };
        _candidates.Add(candidate);

        _sut.RequestEnd();
        _sut.RequestEnd();

        _sent.Should().ContainSingle().Which.Should().BeOfType<PlanningPhaseEndedRequestEvent>()
            .Which.Should().BeEquivalentTo(new { Turn = 1, PlayerStableId = LocalPlayer, 
                CandidateEntities = new[] { candidate } });
    }

    [Fact]
    public void ActionPhase_ShouldGiveActorsTheirActionInInitiativeOrder_ThenStartNextPlanningPhase()
    {
        StartFirstPlanningPhase();
        var a = new TestActor("a", LocalPlayer);
        var b = new TestActor("b", OtherPlayer);
        _actors.AddRange([a, b]);

        StartActionPhase(turn: 1);
        _sut.RequestEnd();
        EndAction(a);
        EndAction(b);

        _log.Should().Equal("ended 1 TurnPhase.Planning", "started 1 TurnPhase.Action", "queue [a,b]", "action started a", 
            "action ended a", "queue [b]", "action started b", 
            "action ended b", "queue []", "queue []", "ended 1 TurnPhase.Action", "started 2 TurnPhase.Planning");
        _sent.OfType<ActionEndedRequestEvent>().Should().ContainSingle().Which.ActorInAction.Should().Be(a.InstanceId);
        _sent.OfType<ActionEndResolvedEvent>().Should().HaveCount(2).And.OnlyContain(e => e.PlayerStableId == LocalPlayer);
        _sut.CurrentTurn.Should().Be(2);
    }

    [Fact]
    public void ActionPhase_ShouldEndImmediately_WhenThereAreNoActors()
    {
        StartFirstPlanningPhase();

        StartActionPhase(turn: 1);

        _log.Should().Equal("ended 1 TurnPhase.Planning", "started 1 TurnPhase.Action", "queue []", "ended 1 TurnPhase.Action", 
            "started 2 TurnPhase.Planning");
    }

    [Fact]
    public void OnActorDestroyed_ShouldRemoveWaitingActorFromQueue()
    {
        StartFirstPlanningPhase();
        var a = new TestActor("a", LocalPlayer);
        var b = new TestActor("b", OtherPlayer);
        _actors.AddRange([a, b]);
        StartActionPhase(turn: 1);

        _sut.OnActorDestroyed(b);

        _sut.CurrentInitiativeQueue.Should().Equal(a);
        _log.Last().Should().Be("queue [a]");
    }

    [Fact]
    public void OnActorDestroyed_ShouldRequestActionEnd_OnlyFromTheOwnerOfTheActorInAction()
    {
        StartFirstPlanningPhase();
        var mine = new TestActor("mine", LocalPlayer);
        var theirs = new TestActor("theirs", OtherPlayer);
        _actors.AddRange([theirs, mine]);
        StartActionPhase(turn: 1);

        _sut.OnActorDestroyed(theirs);
        _sent.OfType<ActionEndedRequestEvent>().Should().BeEmpty();
        
        EndAction(theirs);
        _sut.OnActorDestroyed(mine);
        _sent.OfType<ActionEndedRequestEvent>().Should().ContainSingle()
            .Which.ActorInAction.Should().Be(mine.InstanceId);
    }

    private void StartFirstPlanningPhase()
    {
        _sut.RequestEnd();
        _sut.HandleEvent(new PlanningPhaseEndedResponseEvent { CancelledCandidateEntities = [] });
        _sut.HandleEvent(new ActionPhaseStartedEvent { Turn = 0 });
        _log.Clear();
        _sent.Clear();
    }

    private void StartActionPhase(int turn)
    {
        _sut.HandleEvent(new PlanningPhaseEndedResponseEvent { CancelledCandidateEntities = [] });
        _sut.HandleEvent(new ActionPhaseStartedEvent { Turn = turn });
    }

    private void EndAction(TestActor actor)
    {
        _sut.HandleEvent(new ActionEndedRequestEvent { ActorInAction = actor.InstanceId });
        _sut.HandleEvent(new ActionEndedResponseEvent { ActorInAction = actor.InstanceId });
    }

    private sealed class TestActor(string name, int playerStableId) : ITurnActor
    {
        public string Name { get; } = name;
        public Guid InstanceId { get; } = Guid.NewGuid();
        public Player Player { get; } = CoreTestData.CreatePlayer(playerStableId, 
            LowAgeData.Domain.Factions.FactionId.Uee);
    }
}
