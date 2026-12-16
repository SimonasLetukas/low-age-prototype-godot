using FluentAssertions;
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

    /// <summary>
    /// The human players end their planning and their actors' actions, the AI seats play on their own, until the
    /// planning phase of the turn.
    /// </summary>
    private static void PlayUntilTurn(Session session, int turn)
    {
        var game = session.AiHost!.Game;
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
