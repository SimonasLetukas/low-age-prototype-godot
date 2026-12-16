using System.Collections.Generic;
using System.Linq;

/// <summary>
/// AI seats in the lobby: players the computer plays, listed with the human players. An AI seat has an id no network
/// peer has (peers' ids are positive, so AI seats count down from -1) and a name of its own ("AI 1", "AI 2", …); it is
/// always ready, and any player can add or remove one or change its faction and team (through the server). In the game,
/// the host's client plays the AI seats (<see cref="Client.HostId"/>, <see cref="LowAgeAI.AiSeatHost"/>). See
/// docs/claude/bot-verification-plan.md, AI player milestones.
/// </summary>
public static class AiSeats
{
    /// <summary>The most seats (humans and AIs) a lobby holds, until maps tell how many starting areas they have.</summary>
    public const int MaxSeats = 4;

    /// <summary>
    /// Whether a game can't go on once a player left: fewer than 2 players remain, only AI seats remain, or the host
    /// left while AI seats remain (only its client plays them).
    /// </summary>
    /// <param name="leftPlayerId">The peer id of the player who left.</param>
    /// <param name="hostId">The host's peer id.</param>
    /// <param name="remaining">The players still in the game.</param>
    public static bool GameEndsWhenPlayerLeft(int leftPlayerId, int hostId, IReadOnlyCollection<Player> remaining)
        => remaining.Count < 2
           || remaining.All(player => player.IsAi)
           || (leftPlayerId == hostId && remaining.Any(player => player.IsAi));

    /// <summary>The player's name as shown (lobby, initiative and entity panels): an AI seat's is marked.</summary>
    public static string DisplayName(Player player) => player.IsAi ? $"{player.Name} (AI)" : player.Name;

    /// <summary>Whether the player id is an AI seat's (no network peer has it).</summary>
    public static bool IsAiSeatId(int playerId) => playerId < 0;

    /// <summary>The id of a new AI seat: the first of -1, -2, … that no player has.</summary>
    public static int NextId(IEnumerable<int> playerIds)
    {
        var used = playerIds.ToHashSet();
        var id = -1;
        while (used.Contains(id))
            id--;
        return id;
    }

    /// <summary>The name of a new AI seat: the first of "AI 1", "AI 2", … that no player has.</summary>
    public static string NextName(IEnumerable<string> playerNames)
    {
        var used = playerNames.ToHashSet();
        var number = 1;
        while (used.Contains($"AI {number}"))
            number++;
        return $"AI {number}";
    }
}
