using FluentAssertions;

namespace LowAgeTests.Core;

using Ability = LowAgeCore.Ability;

/// <summary>
/// The core focus queue lifecycle of active abilities: execution requests, payment, requeueing, clean-up and
/// cancelling, from the perspective of the local player.
/// </summary>
public class ActiveAbilityLifecycleTests
{
    private const int LocalPlayer = 1;
    private const int OtherPlayer = 2;

    private readonly ResourceLedger _resources = new(TestContent.Default, [CoreTestData.Revelators]);
    private readonly List<BuildFocus> _queue = [];
    private readonly FakeHost _host;
    private bool _loading;

    public ActiveAbilityLifecycleTests() => _host = new FakeHost(_queue);

    private ActiveAbilityLifecycle<string, BuildFocus> Create(TurnPhase phase, bool loops = false)
    {
        var ability = new Ability(new Data.Instant(new AbilityId("test-ability"), phase, "Test", "", [],
            loops: loops), _resources);
        return new ActiveAbilityLifecycle<string, BuildFocus>(_host, ability, _queue,
            () => LocalPlayer, () => _loading);
    }

    private static BuildFocus Focus(int player, string name, bool requeued = false) => new()
    {
        EntityToBuildId = FakeHost.IdOf(name),
        Requeued = requeued,
        Reservation = new AbilityReservationResult
        {
            PlayerStableId = player,
            ActionWasReserved = true,
            ReservedConsumableResources = []
        }
    };

    [Fact]
    public void RequestExecution_ShouldDropOtherPlayersFocuses_AndRequestTheLocalOnes()
    {
        var sut = Create(TurnPhase.Planning);
        _queue.AddRange([Focus(OtherPlayer, "theirs"), Focus(LocalPlayer, "mine")]);
        var removed = new List<BuildFocus>();
        sut.FocusRemoved += removed.Add;

        sut.RequestExecution();

        removed.Should().ContainSingle().Which.EntityToBuildId.Should().Be(FakeHost.IdOf("theirs"));
        _host.Log.Should().Equal("request mine");
    }

    [Fact]
    public void RemovingTheLastFocus_ShouldStopWorkingOnTheAbility()
    {
        var sut = Create(TurnPhase.Planning);
        _queue.Add(Focus(OtherPlayer, "theirs"));

        sut.RequestExecution();

        _host.Log.Should().Equal("stop working on");
        sut.IsActivated.Should().BeFalse();
    }

    [Fact]
    public void Execution_ShouldExecuteAPaidFocus_AndRequeueAnUnpaidOneOnlyForItsOwner()
    {
        var sut = Create(TurnPhase.Planning);
        var paid = Focus(LocalPlayer, "paid");
        var unpaidLocal = Focus(LocalPlayer, "unpaid-local");
        var unpaidRemote = Focus(OtherPlayer, "unpaid-remote");
        _host.Unpaid.UnionWith([unpaidLocal.EntityToBuildId, unpaidRemote.EntityToBuildId]);

        sut.OnExecutionRequested(paid);
        sut.OnExecutionRequested(unpaidLocal);
        sut.OnExecutionRequested(unpaidRemote);

        // The other player's action and resources are spent when its execution arrives
        _host.Log.Should().Equal("execute paid", "reserve unpaid-remote");
        paid.Requeued.Should().BeFalse();
        unpaidLocal.Requeued.Should().BeTrue();
        unpaidRemote.Requeued.Should().BeFalse("its owner requeues it and sends it again");
    }

    [Fact]
    public void Execution_OfAnOwnFocusCancelledOnItsWay_ShouldSpendItAgain_AsEveryOtherPeerDoes()
    {
        var sut = Create(TurnPhase.Planning);
        var focus = Focus(LocalPlayer, "mine");

        sut.OnExecutionRequested(focus, wasCancelledHere: true);

        _host.Log.Should().Equal("reserve mine", "execute mine");
        sut.IsPaidByEveryPeer(focus).Should().BeTrue();
    }

    [Fact]
    public void Execution_OfALoopingAbility_ShouldRequeueAfterExecuting()
    {
        var sut = Create(TurnPhase.Planning, loops: true);
        var focus = Focus(LocalPlayer, "loop");

        sut.OnExecutionRequested(focus);

        _host.Log.Should().Equal("execute loop");
        focus.Requeued.Should().BeTrue();
    }

    [Fact]
    public void EndOfActionPhase_ShouldCancelNonRequeuedFocuses_AndReserveRequeuedOnesAgain()
    {
        var sut = Create(TurnPhase.Planning);
        var done = Focus(LocalPlayer, "done");
        var requeued = Focus(LocalPlayer, "requeued", requeued: true);
        var invalid = Focus(LocalPlayer, "invalid", requeued: true);
        _host.Invalid.Add(invalid.EntityToBuildId);
        _queue.AddRange([done, requeued, invalid]);

        sut.OnPhaseEnded(TurnPhase.Action);

        _host.Log.Should().Equal("cancel done", "reserve requeued (requeue)", "cancel invalid (requeue)");
        requeued.Requeued.Should().BeFalse();
        requeued.Reservation.PlayerStableId.Should().Be(LocalPlayer);
    }

    [Fact]
    public void EndOfActionPhase_ShouldFinishAFocusThatHelpersAlreadyCompleted_AndRefundTheAction()
    {
        var sut = Create(TurnPhase.Planning);
        var completed = Focus(LocalPlayer, "completed", requeued: true);
        _host.Completed.Add(completed.EntityToBuildId);
        _queue.Add(completed);

        sut.OnPhaseEnded(TurnPhase.Action);

        _host.Log.Should().Equal("execute completed", "stop working on", "refund action");
        _queue.Should().BeEmpty();
    }

    [Fact]
    public void EndOfPlanningPhase_WhileLoading_ShouldCancelAllFocuses_TheReplayRecreatesThem()
    {
        var sut = Create(TurnPhase.Planning);
        _queue.Add(Focus(LocalPlayer, "mine"));
        _loading = true;

        sut.OnPhaseEnded(TurnPhase.Planning);

        _host.Log.Should().Equal("cancel mine");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EndOfActionPhase_WhileLoading_ShouldQueueAgain_AsInTheGameThatWasSaved(bool loading)
    {
        var sut = Create(TurnPhase.Planning);
        _queue.AddRange([Focus(LocalPlayer, "unfinished", requeued: true), Focus(LocalPlayer, "spent")]);
        _loading = loading;

        sut.OnPhaseEnded(TurnPhase.Action);

        _host.Log.Should().Contain("cancel spent").And.Contain(entry => entry.Contains("reserve unfinished"));
        _queue.Single().Requeued.Should().BeFalse();
    }

    [Fact]
    public void OwnerActionEnded_ShouldRequestExecution_OnlyForActionPhaseAbilities()
    {
        var planning = Create(TurnPhase.Planning);
        _queue.Add(Focus(LocalPlayer, "mine"));

        planning.OnOwnerActionEnded();
        _host.Log.Should().BeEmpty();

        var action = Create(TurnPhase.Action);
        action.OnOwnerActionEnded();
        _host.Log.Should().Equal("request mine");
    }

    [Fact]
    public void CancelActivations_ShouldCancelEveryFocus_AndNotify()
    {
        var sut = Create(TurnPhase.Planning);
        _queue.AddRange([Focus(LocalPlayer, "a"), Focus(LocalPlayer, "b")]);
        var cancelled = 0;
        sut.ActivationsCancelled += () => cancelled++;

        sut.CancelActivations();

        _host.Log.Should().Equal("cancel a", "cancel b");
        cancelled.Should().Be(1);
    }

    /// <summary>
    /// Requests are the focus names (with "(requeue)" when for a requeue); every step is logged. Cancelling removes
    /// the focus from the queue, like the abilities do.
    /// </summary>
    private class FakeHost(List<BuildFocus> queue) : IActiveAbilityHost<string, BuildFocus>
    {
        private static readonly Dictionary<string, Guid> Ids = [];
        private static readonly Dictionary<Guid, string> Names = [];

        public static Guid IdOf(string name)
        {
            lock (Ids)
            {
                if (Ids.TryGetValue(name, out var id))
                    return id;
                id = Guid.NewGuid();
                Ids[name] = id;
                Names[id] = name;
                return id;
            }
        }

        private static string NameOf(BuildFocus focus)
        {
            lock (Ids)
                return Names[focus.EntityToBuildId];
        }

        public List<string> Log { get; } = [];
        public HashSet<Guid> Unpaid { get; } = [];
        public HashSet<Guid> Invalid { get; } = [];
        public HashSet<Guid> Completed { get; } = [];

        public ValidationResult ValidateActivation(string request) => Invalid.Contains(IdOf(Strip(request)))
            ? ValidationResult.Invalid("invalid")
            : ValidationResult.Valid;

        public AbilityReservationResult HandleReservation(string request)
        {
            Log.Add($"reserve {request}");
            return new AbilityReservationResult
            {
                PlayerStableId = LocalPlayer,
                ActionWasReserved = true,
                ReservedConsumableResources = []
            };
        }

        public void CancelActivation(string request)
        {
            Log.Add($"cancel {request}");
            queue.RemoveAll(f => f.EntityToBuildId.Equals(IdOf(Strip(request))));
        }

        public string ToActivationRequest(BuildFocus focus, bool forRequeue)
            => forRequeue ? $"{NameOf(focus)} (requeue)" : NameOf(focus);

        public void RequestExecution(BuildFocus focus) => Log.Add($"request {NameOf(focus)}");

        public bool ExecutePostPaymentAndDetermineIfPaymentCompleted(BuildFocus focus)
            => Unpaid.Contains(focus.EntityToBuildId) is false;

        public void ExecuteFocus(BuildFocus focus) => Log.Add($"execute {NameOf(focus)}");

        public bool WasAlreadyCompleted(BuildFocus focus) => Completed.Contains(focus.EntityToBuildId);

        public void StopWorkingOn() => Log.Add("stop working on");

        public void RefundAction() => Log.Add("refund action");

        private static string Strip(string request) => request.Replace(" (requeue)", "");
    }
}
