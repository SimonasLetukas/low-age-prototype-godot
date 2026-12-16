using FluentAssertions;
using MultipurposePathfinding;

namespace LowAgeTests;

/// <summary>AI seats' ids and names in the lobby, and when a player leaving ends the game (<see cref="AiSeats"/>).</summary>
public class AiSeatsTests
{
    [Fact]
    public void AnAiSeatsId_ShouldBeOneNoNetworkPeerHas_AndTheFirstFree()
    {
        AiSeats.NextId([1, 1563412]).Should().Be(-1, "peers' ids are positive");
        AiSeats.NextId([1, -1, -2]).Should().Be(-3);
        AiSeats.NextId([1, -2]).Should().Be(-1, "a removed seat's id is reused");
        AiSeats.IsAiSeatId(-1).Should().BeTrue();
        AiSeats.IsAiSeatId(1).Should().BeFalse("the server's id");
    }

    [Fact]
    public void AnAiSeatsName_ShouldBeTheFirstFree()
    {
        AiSeats.NextName(["Simonas"]).Should().Be("AI 1");
        AiSeats.NextName(["Simonas", "AI 1", "AI 3"]).Should().Be("AI 2");
    }

    [Fact]
    public void AnAiSeatsName_ShouldBeMarked_WhereItIsShown()
    {
        AiSeats.DisplayName(Ai(-1)).Should().Be("AI 1 (AI)");
        AiSeats.DisplayName(Human(3)).Should().Be("Player 3");
    }

    private const int Host = 2;

    private static Player Human(int id) => new()
    {
        Id = id, StableId = id, Name = $"Player {id}", Faction = FactionId.Revelators, Team = new Team(id), Ready = true
    };

    private static Player Ai(int id) => new()
    {
        Id = id, StableId = 10 - id, Name = $"AI {-id}", Faction = FactionId.Uee, Team = new Team(10 - id),
        Ready = true, IsAi = true
    };

    [Fact]
    public void TheHostLeaving_ShouldEndTheGame_WhileAiSeatsRemain()
    {
        AiSeats.GameEndsWhenPlayerLeft(Host, Host, [Human(3), Ai(-1)]).Should()
            .BeTrue("only the host's client plays the AI seats");
        AiSeats.GameEndsWhenPlayerLeft(Host, Host, [Human(3), Human(4)]).Should()
            .BeFalse("without AI seats the host is a player like any other");
    }

    [Fact]
    public void AnotherPlayerLeaving_ShouldEndTheGame_OnlyWhenTooFewOrOnlyAiSeatsRemain()
    {
        AiSeats.GameEndsWhenPlayerLeft(3, Host, [Human(Host), Ai(-1)]).Should().BeFalse("the host plays on");
        AiSeats.GameEndsWhenPlayerLeft(3, Host, [Human(Host)]).Should().BeTrue("too few players");
        AiSeats.GameEndsWhenPlayerLeft(3, Host, [Ai(-1), Ai(-2)]).Should().BeTrue("only AI seats");
    }
}
