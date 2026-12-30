using LowAgeCommon.Copying;
using MultipurposePathfinding;

namespace LowAgeCore;

/// <summary>
/// The rules for copying running games (<see cref="ObjectCopier"/>): everything a game is made of is copied; its content,
/// its players, the events it applied and its pathfinding's configuration never change while it runs, so copies share
/// them. Whoever listens from elsewhere (views) isn't copied.
/// </summary>
public static class GameCopies
{
    /// <param name="holders">The types that hold the games and are copied with them (e.g. the runner's session).</param>
    public static CopyRules Rules(params Type[] holders) => new(
        [
            typeof(Game).Assembly, typeof(LowAgeCommon.Vector2Int).Assembly, typeof(Pathfinding).Assembly,
            typeof(DijkstraMap.Dijkstra).Assembly, typeof(NetTopologySuite.Geometries.Envelope).Assembly
        ],
        holders,
        [typeof(Blueprint).Assembly],
        [typeof(IGameEvent), typeof(Player), typeof(Configuration)]);
}
