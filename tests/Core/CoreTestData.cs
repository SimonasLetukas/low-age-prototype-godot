using LowAgeData;
using MultipurposePathfinding;

namespace LowAgeTests.Core;

/// <summary>
/// Players for engine-independent core tests (content is built per test, see <see cref="TestContent"/>).
/// </summary>
public static class CoreTestData
{
    public static Player Revelators { get; } = CreatePlayer(stableId: 0, FactionId.Revelators);
    public static Player Uee { get; } = CreatePlayer(stableId: 1, FactionId.Uee);

    public static Player CreatePlayer(int stableId, FactionId faction) => new()
    {
        Id = stableId + 1,
        StableId = stableId,
        Name = $"Player {stableId}",
        Faction = faction,
        Team = new Team(stableId + 1),
        Ready = true
    };
}
