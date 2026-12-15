namespace LowAgeRunner;

/// <summary>
/// Replays a saved game headlessly, like the Godot replay tool: the save's players, one core game seen from a player's
/// perspective, and every saved event applied in order while the game is loading (so it sends no requests).
/// </summary>
public static class SaveReplay
{
    /// <summary>Reads saved events (every game event and focus type is a core type).</summary>
    public static GameEventSerializer Serializer { get; } = new([typeof(IGameEvent).Assembly]);

    /// <summary>Replays the save as the player with the stable id sees it.</summary>
    /// <param name="content">The content the save is played with (the real content for real saves).</param>
    /// <param name="options">
    /// The gameplay options (saves from before v0.6.6 don't hold them: the replaying peer's own, the defaults here).
    /// </param>
    public static Game Replay(Data.Blueprint content, Save save, int perspectiveStableId, IGameOptions? options = null)
    {
        var game = Load(content, save, perspectiveStableId, options, out var host);
        while (game.Events.LoadingSavedGame || game.Events.PendingCount > 0)
            game.Events.ExecutePending(gameEvent => game.Apply(gameEvent, host), () => true, () => true);

        return game;
    }

    /// <summary>
    /// Replays the save like <see cref="Replay"/>, stopping after each of the given numbers of events to look at the
    /// game (e.g. to compare it with the live game at that point).
    /// </summary>
    public static void ReplayInSteps(Data.Blueprint content, Save save, int perspectiveStableId,
        IEnumerable<int> stopsAfterEvents, Action<int, Game> atStop, IGameOptions? options = null)
    {
        var game = Load(content, save, perspectiveStableId, options, out var host);
        var applied = 0;
        foreach (var stop in stopsAfterEvents.Order())
        {
            while (applied < stop && (game.Events.LoadingSavedGame || game.Events.PendingCount > 0))
            {
                var before = applied;
                game.Events.ExecutePending(gameEvent =>
                {
                    game.Apply(gameEvent, host);
                    applied++;
                }, () => true, () => applied < stop);
                if (applied == before)
                    break;
            }

            atStop(stop, game);
        }
    }

    private static Game Load(Data.Blueprint content, Save save, int perspectiveStableId, IGameOptions? options,
        out RecordingHost host)
    {
        var players = save.Players
            .OrderBy(pair => pair.Key)
            .Select(pair => new Player
            {
                Id = pair.Key + 1,
                StableId = pair.Key,
                Name = pair.Value.OriginalName,
                Faction = pair.Value.FactionId,
                Team = new MultipurposePathfinding.Team(pair.Value.Team),
                Ready = true
            })
            .ToList();
        var game = new Game(content, players, players.Single(player => player.StableId == perspectiveStableId),
            options);
        host = new RecordingHost();
        game.Events.Load(save.Events.Select(Serializer.Deserialize));
        return game;
    }
}
