using Newtonsoft.Json;

namespace LowAgeBalance;

/// <summary>
/// Makes a saved game's metrics by replaying it, for games from before the metrics told as much, or whose metrics are
/// missing.
/// </summary>
public static class SaveMetrics
{
    /// <returns>Why they may not be what was played, if there is a reason.</returns>
    public static IReadOnlyList<string> Write(Save save, ContentHistory history, MetricsFiles files)
    {
        var doubts = new List<string>();
        if (save.GameVersion != Save.CurrentGameVersion)
            doubts.Add($"It was played with {save.GameVersion ?? "an old version"} and is replayed with {Save.CurrentGameVersion}.");
        var content = save.DataHash is { } hash ? history.Find(hash) : null;
        if (content is null || IsReadable(content) is false)
        {
            doubts.Add($"Its content ({save.DataHash ?? "unknown"}) can't be had any more, so it is replayed with today's.");
            content = history.Current;
        }

        var ai = save.Players.Where(player => player.Value.IsAi).Select(player => player.Key).ToHashSet();
        SaveReplay.ReplayInSteps(ArenaContent.Read(content), save, save.Players.Keys.Min(), [0, int.MaxValue], (stop, game) =>
        {
            if (stop == 0)
                WriteTo(files, game, save.GameId, save.MapLocation, save.DataHash ?? "", save.SavedAtUtc, ai.Contains, save.GameVersion ?? "unknown");
        });
        return doubts;
    }

    /// <summary>From now on, what the game's metrics publish is written.</summary>
    /// <param name="isAi">Whether the computer plays the player with the stable id.</param>
    public static void WriteTo(MetricsFiles files, Game game, Guid id, string map, string dataHash, DateTimeOffset playedAt, Func<int, bool> isAi,
        string version = Save.CurrentGameVersion)
    {
        game.Metrics.Published += row =>
        {
            (row.Map, row.DataHash, row.PlayedAtUtc, row.IsAi, row.GameVersion)
                = (Path.GetFileNameWithoutExtension(map), dataHash, playedAt, isAi(row.PlayerStableId), version);
            files.Add(id, row);
        };
        game.Metrics.HappeningsPublished += happenings => files.Add(id, happenings);
    }

    private static bool IsReadable(string content)
    {
        try
        {
            return ArenaContent.Read(content) is not null;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
