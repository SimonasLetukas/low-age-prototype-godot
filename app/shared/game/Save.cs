using System;
using System.Collections.Generic;
using LowAgeData.Domain.Factions;

public record Save
{
    public required Guid GameId { get; init; }
    public required string MapLocation { get; init; }
    public required DateTimeOffset SavedAtUtc { get; init; }
    public required Dictionary<int, SavePlayer> Players { get; init; }
    public required IList<string> Events { get; init; }

    /// <summary>
    /// <see cref="Constants.GameVersion"/> the save was created with. Null for saves created before this was tracked.
    /// </summary>
    public string? GameVersion { get; init; }

    /// <summary>
    /// <see cref="LowAgeData.Blueprint.ComputeHash"/> of the data blueprint the save was created with. Null for saves
    /// created before this was tracked.
    /// </summary>
    public string? DataHash { get; init; }
}

public record SavePlayer
{
    public required FactionId FactionId { get; init; }
    public required int Team { get; init; }
    public required string OriginalName { get; init; }
}