using FluentAssertions;

namespace LowAgeTests;

/// <summary>AI seats' ids and names in the lobby (<see cref="AiSeats"/>).</summary>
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
}
