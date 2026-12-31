using FluentAssertions;
using LowAgeAI;
using LowAgeRunner;
using LowAgeTests.Core;
using MultipurposePathfinding;

namespace LowAgeTests.Runner;

/// <summary>
/// K: AI seats. One human player's peer hosts them (as the host's client does in the game): they get every event the
/// host receives, play their seats on their own (the random bot) and their games stay the same as the peers'.
/// </summary>
public class AiSeatScenarios
{
    private static Player Human => CoreTestData.Revelators;
    private static Player SecondHuman => CoreTestData.CreatePlayer(stableId: 2, FactionId.Revelators);

    private static Player Ai => new()
    {
        Id = -1, StableId = 1, Name = "AI 1", Faction = FactionId.Uee, Team = new Team(2), Ready = true, IsAi = true
    };

    private const string ThreePlayers = """
        ....................
        .0000..........1111.
        .0000..........1111.
        .0000..........1111.
        .0000..........1111.
        ....................
        ....................
        ........2222........
        ........2222........
        ........2222........
        ........2222........
        ....................
        """;

    [Fact]
    public void K1_AHumanAgainstAnAiSeat_ShouldPlayTurns_TheAiPlanningAndActingOnItsOwn()
    {
        var ai = Ai;
        var session = new ScenarioBuilder(GameplayTestBlueprint.Content())
            .WithPlayers(Human, ai)
            .WithOptions(new GameOptions(UseLineOfSight: false))
            .WithAiSeatsHostedBy(Human)
            .Start();

        PlayUntilTurn(session, 4);

        session.Peers.Should().ContainSingle("the AI seat has no peer");
        var seat = session.AiSeats!.Seats.Should().ContainSingle().Subject;
        seat.Player.Should().Be(ai);
        session.Log.OfType<PlanningPhaseEndedRequestEvent>().Count(e => e.PlayerStableId == ai.StableId)
            .Should().BeGreaterThanOrEqualTo(4, "it ended its planning in turns 0 to 3");
        seat.Controller.Bot.Accepted.Values.Sum().Should().BeGreaterThan(0, "it gave commands the game accepted");
        session.Peer(Human).Game.Entities.All.Should().Contain(entity => entity.Player.Equals(ai),
            "the human sees the AI's entities");
        session.ConsistencyChecks.Should().BeGreaterThan(0);
    }

    [Fact]
    public void K1_AnAiSeatWhoseGameDiffers_ShouldBeFound_AtTheNextSyncPoint()
    {
        var session = new ScenarioBuilder(GameplayTestBlueprint.Content())
            .WithPlayers(Human, Ai)
            .WithOptions(new GameOptions(UseLineOfSight: false))
            .WithAiSeatsHostedBy(Human)
            .Start();
        var seatGame = session.AiSeats!.Seats.Single().Game;

        seatGame.Entities.All.OfType<LowAgeCore.Actor>().First().Stats.Health!.Apply(Change.SubtractCurrent, 1);

        var playing = () => PlayUntilTurn(session, 2);
        playing.Should().Throw<AiSeatDivergedException>();
    }

    [Fact]
    public void K2_TwoHumansAndAnAiSeat_ShouldPlayTurns_TheFirstHumanHostingTheAi()
    {
        var ai = Ai;
        var session = new ScenarioBuilder(GameplayTestBlueprint.Content())
            .WithPlayers(Human, ai, SecondHuman)
            .WithMap(ThreePlayers)
            .WithOptions(new GameOptions(UseLineOfSight: false))
            .WithAiSeatsHostedBy(Human)
            .WithShuffledDelivery(7)
            .Start();

        PlayUntilTurn(session, 4);

        session.Peers.Select(peer => peer.Player).Should().BeEquivalentTo([Human, SecondHuman]);
        session.AiHost!.Player.Should().Be(Human);
        session.Log.OfType<PlanningPhaseEndedRequestEvent>().Count(e => e.PlayerStableId == ai.StableId)
            .Should().BeGreaterThanOrEqualTo(4);
        session.AiSeats!.Seats.Single().Controller.Bot.Accepted.Values.Sum().Should().BeGreaterThan(0);
        foreach (var peer in session.Peers)
            peer.Game.Entities.All.Should().Contain(entity => entity.Player.Equals(ai));
        session.ConsistencyChecks.Should().BeGreaterThan(0);
    }

    [Fact]
    public void K5_AnAiSeat_ShouldPlanAtOnce_ButWaitBeforeEachStepInTheActionPhase()
    {
        var ai = Ai;
        var session = new ScenarioBuilder(GameplayTestBlueprint.Content())
            .WithPlayers(Human, ai)
            .WithOptions(new GameOptions(UseLineOfSight: false))
            .WithAiSeatsHostedBy(Human)
            .Start();
        session.AiSeats!.ActionStepDelay = TimeSpan.FromSeconds(1);
        var game = session.Peer(Human).Game;

        session.RunWithAiSeats();
        session.Log.OfType<PlanningPhaseEndedRequestEvent>()
            .Should().Contain(e => e.PlayerStableId == ai.StableId && e.Turn == 1, "it plans without waiting");

        session.Peer(Human).LocalPlayer.EndTurn();
        for (var round = 0; round < 200 && game.Turns.ActorInAction is not { Player.IsAi: true }; round++)
        {
            session.RunWithAiSeats();
            if (game.Turns.ActorInAction is { Player.IsAi: false } actor)
                session.Peer(actor.Player).LocalPlayer.EndTurn();
        }

        game.Turns.ActorInAction!.Player.Should().Be(ai);
        session.RunWithAiSeats().TickAiSeats(TimeSpan.Zero).Should().BeFalse("its actor just came into action");
        session.TickAiSeats(TimeSpan.FromSeconds(0.6)).Should().BeFalse("not a second yet");
        session.TickAiSeats(TimeSpan.FromSeconds(0.6)).Should().BeTrue("a second passed: it acts");
        session.Run().TickAiSeats(TimeSpan.FromSeconds(0.5)).Should().BeFalse("it waits again after its step");
    }

    [Fact]
    public void K5_AnAiSeat_ShouldTakeSeveralPlanningStepsPerTick_WhileTheyRequestNothing()
    {
        var ai = Ai;
        var session = new ScenarioBuilder(GameplayTestBlueprint.Content())
            .WithPlayers(Human, ai)
            .WithOptions(new GameOptions(UseLineOfSight: false))
            .WithAiSeatsHostedBy(Human, (_, game) => new EmptySteps(game, steps: 30))
            .Start();

        var ticks = 0;
        while (session.Log.OfType<PlanningPhaseEndedRequestEvent>().Any(e => e.PlayerStableId == ai.StableId
                                                                             && e.Turn == 1) is false && ticks < 100)
        {
            session.TickAiSeats(TimeSpan.Zero);
            session.Run();
            ticks++;
        }

        ticks.Should().BeLessThanOrEqualTo(2, "its 30 steps request nothing to wait for: they don't take a tick each");
    }

    [Fact]
    public void K6_AnAiSeatsPreyWithNothingToDo_ShouldHaveItsActionEndedByTheSeatsOwnGame_ItsBotNeverEndingIt()
    {
        var ai = Ai;
        var session = new ScenarioBuilder(GameplayTestBlueprint.Content([GameplayTestBlueprint.Leech],
                [GameplayTestBlueprint.Tusker]))
            .WithPlayers(Human, ai)
            .WithOptions(new GameOptions(UseLineOfSight: false))
            .WithMap("""
                ...........
                ...00.11...
                ...00.11...
                ...........
                ...........
                """)
            .WithAiSeatsHostedBy(Human, (_, game) => new NeverEndingActions(game))
            .Start();
        var human = session.Peer(Human);
        var leech = human.Game.Entities.All.OfType<LowAgeCore.Unit>()
            .Single(unit => unit.Blueprint.Id.Equals(GameplayTestBlueprint.Leech));
        var tusker = human.Game.Entities.All.OfType<LowAgeCore.Unit>()
            .Single(unit => unit.Blueprint.Id.Equals(GameplayTestBlueprint.Tusker));
        human.LocalPlayer.EndTurn();
        session.RunWithAiSeats();
        human.Game.Turns.ActorInAction.Should().Be(leech, "the leech acts first");

        var beside = human.Game.Movement.GetMoveTargets(leech).Where(point => point.IsLowGround
                && Follower.FootprintDistance(point.Position, 1, tusker.PrimaryPosition, tusker.Size.X) == 1)
            .MinBy(point => Math.Abs(point.Position.X - leech.PrimaryPosition.X));
        human.LocalPlayer.RequestMove(leech, beside!).IsValid.Should().BeTrue();
        session.RunWithAiSeats();
        human.LocalPlayer.RequestAttack(leech, tusker, AttackType.Melee).Message.Should().BeNullOrEmpty();
        session.RunWithAiSeats();
        tusker.Behaviours.OfType<LowAgeCore.Tether>().Should().ContainSingle("the tusker is seized");
        human.LocalPlayer.EndTurn();
        session.RunWithAiSeats();

        session.Log.OfType<ActionEndedRequestEvent>().Count(end => end.ActorInAction == tusker.InstanceId).Should()
            .Be(1, "the seat's own game ended the action of its unit, which had nothing to do; its bot never ends one");
        human.Game.Turns.CurrentPhase.Should().Be(TurnPhase.Planning, "the action phase went on to its end");
    }

    [Fact]
    public void K7_AnAiSeatThatEndedItsPlanning_ShouldGiveNoMoreOrders_WhileTheHumanStillPlans()
    {
        PlanningOn? decisions = null;
        var session = new ScenarioBuilder(GameplayTestBlueprint.Content())
            .WithPlayers(Human, Ai)
            .WithOptions(new GameOptions(UseLineOfSight: false))
            .WithAiSeatsHostedBy(Human, (_, game) => decisions = new PlanningOn(game))
            .Start();

        for (var round = 0; round < 5; round++)
            session.RunWithAiSeats();

        session.Peer(Human).Game.Turns.CurrentPhase.Should().Be(TurnPhase.Planning, "the human still plans");
        decisions!.StepsAfterTheEnd.Should().Be(0, "the rest of a decision is dropped once its phase was ended");
        session.AiSeats!.Seats.Single().Controller.IsDeciding.Should().BeFalse();
    }

    /// <summary>Ends its planning phases at once, but would go on deciding.</summary>
    private sealed class PlanningOn(Game game) : IAiDecisions
    {
        public int StepsAfterTheEnd { get; private set; }
        public Dictionary<string, int> Accepted { get; } = [];
        public Dictionary<string, Dictionary<string, int>> Refused { get; } = [];
        public event Action<AiCommand> Issuing = delegate { };
        public event Action<AiCommand, ValidationResult> Issued = delegate { };

        public IEnumerable<AiStep> PlanPlanningPhase()
        {
            game.LocalPlayer!.EndTurn();
            yield return AiStep.Wait;
            for (; StepsAfterTheEnd < 100; StepsAfterTheEnd++)
                yield return AiStep.Wait;
        }

        public IEnumerable<AiStep> Act(LowAgeCore.Actor actor)
        {
            game.LocalPlayer!.EndTurn();
            yield break;
        }
    }

    /// <summary>Ends its planning phases, never an action: it waits through them.</summary>
    private sealed class NeverEndingActions(Game game) : IAiDecisions
    {
        public Dictionary<string, int> Accepted { get; } = [];
        public Dictionary<string, Dictionary<string, int>> Refused { get; } = [];
        public event Action<AiCommand> Issuing = delegate { };
        public event Action<AiCommand, ValidationResult> Issued = delegate { };

        public IEnumerable<AiStep> PlanPlanningPhase()
        {
            game.LocalPlayer!.EndTurn();
            yield break;
        }

        public IEnumerable<AiStep> Act(LowAgeCore.Actor actor)
        {
            for (var step = 0; step < 1000; step++)
                yield return AiStep.Wait;
        }
    }

    /// <summary>
    /// Plans that many steps giving no command, then ends the planning phase; acts by ending the action.
    /// </summary>
    private sealed class EmptySteps(Game game, int steps) : IAiDecisions
    {
        public Dictionary<string, int> Accepted { get; } = [];
        public Dictionary<string, Dictionary<string, int>> Refused { get; } = [];
        public event Action<AiCommand> Issuing = delegate { };
        public event Action<AiCommand, ValidationResult> Issued = delegate { };

        public IEnumerable<AiStep> PlanPlanningPhase()
        {
            for (var step = 0; step < steps; step++)
                yield return AiStep.Wait;
            game.LocalPlayer!.EndTurn();
        }

        public IEnumerable<AiStep> Act(LowAgeCore.Actor actor)
        {
            game.LocalPlayer!.EndTurn();
            yield break;
        }
    }

    [Fact]
    public void K3_ASavedGameWithAnAiSeat_ShouldRecordIt_AndContinue_WithTheAiSeatHostedAgain()
    {
        var ai = Ai;
        var save = SavedAt(turn: 3, ai);
        save.Players[ai.StableId].IsAi.Should().BeTrue();
        save.Players[Human.StableId].IsAi.Should().BeFalse();

        var session = new ScenarioBuilder(GameplayTestBlueprint.Content())
            .WithPlayers(Human, Ai)
            .WithOptions(new GameOptions(UseLineOfSight: false))
            .WithAiSeatsHostedBy(Human)
            .Continuing(save)
            .Start();
        PlayUntilTurn(session, 5);

        var seat = session.AiSeats!.Seats.Single();
        session.Log.Skip(save.Events.Count).OfType<PlanningPhaseEndedRequestEvent>()
            .Where(e => e.PlayerStableId == ai.StableId).Select(e => e.Turn)
            .Should().Contain([3, 4], "the AI planned on from where the save left off");
        seat.Controller.Bot.Accepted.Values.Sum().Should().BeGreaterThan(0);
        session.ConsistencyChecks.Should().BeGreaterThan(0, "the AI seat's game matches the human's");
    }

    [Fact]
    public void K4_ASavedGameWithAnAiSeat_ShouldLetAHumanTakeItOver()
    {
        var ai = Ai;
        var save = SavedAt(turn: 3, ai);
        var takingOver = CoreTestData.Uee; // the AI's stable id, a human

        var session = new ScenarioBuilder(GameplayTestBlueprint.Content())
            .WithPlayers(Human, takingOver)
            .WithOptions(new GameOptions(UseLineOfSight: false))
            .Continuing(save)
            .Start();
        PlayUntilTurn(session, 5);

        session.AiSeats.Should().BeNull();
        session.Log.Skip(save.Events.Count).OfType<PlanningPhaseEndedRequestEvent>()
            .Where(e => e.PlayerStableId == takingOver.StableId).Select(e => e.Turn)
            .Should().Contain([3, 4], "the human plays the seat now");
        session.Peer(takingOver).Game.Entities.All.Should().Contain(entity => entity.Player.Equals(takingOver),
            "the AI's entities are the human's");
    }

    /// <summary>
    /// A game of the human against the AI seat, saved when the turn's planning phase starts (when the game saves).
    /// </summary>
    private static Save SavedAt(int turn, Player ai)
    {
        var session = new ScenarioBuilder(GameplayTestBlueprint.Content())
            .WithPlayers(Human, ai)
            .WithOptions(new GameOptions(UseLineOfSight: false))
            .WithAiSeatsHostedBy(Human)
            .Build();
        var game = session.AiHost!.Game;
        Save? saved = null;
        game.SaveDue += () =>
        {
            if (game.Turns.CurrentTurn == turn)
                saved ??= Save.Of(game, SaveReplay.Serializer.Serialize, "test", DateTimeOffset.UtcNow);
        };

        session.Start();
        PlayUntilTurn(session, turn);
        return saved ?? throw new InvalidOperationException($"The game wasn't saved in turn {turn}.");
    }

    /// <summary>
    /// The human players end their planning and their actors' actions, the AI seats play on their own, until the
    /// planning phase of the turn.
    /// </summary>
    private static void PlayUntilTurn(Session session, int turn)
    {
        var game = session.Peers[0].Game;
        for (var round = 0; round < 1000; round++)
        {
            session.RunWithAiSeats();
            if (game.Turns.CurrentTurn >= turn && game.Turns.CurrentPhase.Equals(TurnPhase.Planning))
                return;

            if (game.Turns.CurrentPhase.Equals(TurnPhase.Planning))
            {
                foreach (var peer in session.Peers)
                    peer.LocalPlayer.EndTurn();
                continue;
            }

            if (game.Turns.ActorInAction is { Player.IsAi: false } actor)
                session.Peer(actor.Player).LocalPlayer.EndTurn();
        }

        throw new InvalidOperationException($"Turn {turn} never started.");
    }
}
