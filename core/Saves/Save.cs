using Newtonsoft.Json;

namespace LowAgeCore;

/// <summary>
/// A saved game: its id, map, players and every game event so far in order (loading a save replays them), with the
/// game version and content hash it was created with. Where it is stored is up to the engine.
/// </summary>
public record Save
{
    /// <summary>
    /// The game version saves are created with. Bump it whenever an existing game event's shape changes (saves are
    /// event lists, so such a change breaks older saves).
    /// </summary>
    public const string CurrentGameVersion = "v0.6.6";

    public required Guid GameId { get; init; }
    public required string MapLocation { get; init; }
    public required DateTimeOffset SavedAtUtc { get; init; }
    public required Dictionary<int, SavePlayer> Players { get; init; }
    public required IList<string> Events { get; init; }

    /// <summary>
    /// <see cref="CurrentGameVersion"/> the save was created with. Null for saves created before this was tracked.
    /// </summary>
    public string? GameVersion { get; init; }

    /// <summary>
    /// <see cref="LowAgeData.Blueprint.ComputeHash"/> of the content the save was created with. Null for saves
    /// created before this was tracked.
    /// </summary>
    public string? DataHash { get; init; }

    /// <summary>The save of a game so far: its players and every event it recorded, serialized in order.</summary>
    /// <param name="serialize">Writes a game event (see <see cref="GameEventSerializer"/>).</param>
    /// <param name="dataHash">The hash of the content the game is played with.</param>
    public static Save Of(Game game, Func<IGameEvent, string> serialize, string dataHash, DateTimeOffset savedAtUtc)
        => new()
        {
            GameId = game.GameId,
            MapLocation = game.MapLocation,
            SavedAtUtc = savedAtUtc,
            Players = game.Players.ToDictionary(player => player.StableId, player => new SavePlayer
            {
                FactionId = player.Faction,
                Team = player.Team.Value,
                OriginalName = player.Name,
                IsAi = player.IsAi
            }),
            Events = game.Events.Events.Select(serialize).ToList(),
            GameVersion = CurrentGameVersion,
            DataHash = dataHash
        };

    public string ToJson() => JsonConvert.SerializeObject(this);

    public static Save FromJson(string json) => JsonConvert.DeserializeObject<Save>(json)
                                                ?? throw new InvalidOperationException("Save deserialized to null.");
}

public record SavePlayer
{
    public required FactionId FactionId { get; init; }
    public required int Team { get; init; }
    public required string OriginalName { get; init; }

    /// <summary>
    /// Whether the computer played this seat (an AI seat). Continuing the save, it is an AI seat again unless a human
    /// takes it over. False in saves made before AI seats were recorded.
    /// </summary>
    public bool IsAi { get; init; }
}
