using FluentAssertions;
using LowAgeData.Domain.Factions;
using MultipurposePathfinding;

namespace LowAgeTests;

public class PlayerTests
{
    private static Player Create(int id, int stableId) => new()
    {
        Id = id,
        StableId = stableId,
        Name = $"Player {stableId}",
        Faction = FactionId.Revelators,
        Team = new Team(stableId + 1),
        Ready = true
    };

    [Fact]
    public void Equals_ShouldBeTrueAndHashCodesEqual_WhenSameStableIdButDifferentPeerId()
    {
        var original = Create(id: 1, stableId: 0);
        var reconnected = Create(id: 42, stableId: 0);

        original.Equals(reconnected).Should().BeTrue();
        original.GetHashCode().Should().Be(reconnected.GetHashCode());
    }

    [Fact]
    public void Equals_ShouldBeFalse_WhenDifferentStableIdButSamePeerId()
    {
        Create(id: 1, stableId: 0).Equals(Create(id: 1, stableId: 1)).Should().BeFalse();
    }

    [Fact]
    public void DictionaryLookup_ShouldFindValue_WhenKeyedByAnotherInstanceOfTheSamePlayer()
    {
        var stockpile = new Dictionary<Player, int> { [Create(id: 1, stableId: 0)] = 17 };

        stockpile.TryGetValue(Create(id: 2, stableId: 0), out var amount).Should().BeTrue();
        amount.Should().Be(17);
    }

    [Fact]
    public void HashSet_ShouldContainPlayerOnce_WhenAddedAsDifferentInstancesOfTheSamePlayer()
    {
        var players = new HashSet<Player> { Create(id: 1, stableId: 3), Create(id: 7, stableId: 3) };

        players.Should().HaveCount(1);
    }
}
