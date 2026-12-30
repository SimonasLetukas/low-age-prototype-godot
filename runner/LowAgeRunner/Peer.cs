namespace LowAgeRunner;

/// <summary>
/// One player's peer in a session: a core game seen from the player's perspective, applying the session's events in
/// order (its own event queue), with a recording host and map view instead of the engine's.
/// </summary>
public sealed class Peer
{
    public Player Player { get; }
    public Game Game { get; }
    public LocalPlayer LocalPlayer => Game.LocalPlayer!;
    public RecordingHost Host { get; } = new();
    public int PendingCount => Game.Events.PendingCount;

    /// <summary>Raised right before the peer applies an event.</summary>
    public event Action<Peer, IGameEvent> EventApplying = delegate { };

    /// <summary>Raised right after the peer applied an event (with the number of events it applied so far).</summary>
    public event Action<Peer, IGameEvent, int> EventApplied = delegate { };

    /// <summary>How many events the peer applied so far.</summary>
    public int AppliedCount { get; private set; }

    /// <summary>Shared snapshots taken right after applying each sync point event (by the event's id).</summary>
    internal Dictionary<Guid, string> SyncSnapshots { get; } = [];

    internal bool TakesSnapshots { get; set; } = true;

    internal Peer(Player player, Game game, Action<Peer, IGameEvent> request)
    {
        Player = player;
        Game = game;
        Game.EventRequested += gameEvent => request(this, gameEvent);
    }

    /// <summary>Applies pending events in order, at most <paramref name="limit"/> of them.</summary>
    /// <returns>How many it applied.</returns>
    internal int ApplyPending(int limit = int.MaxValue)
    {
        var applied = 0;
        Game.Events.ExecutePending(Apply, () => true, () => applied < limit);
        return applied;

        void Apply(IGameEvent gameEvent)
        {
            applied++;
            EventApplying(this, gameEvent);
            Game.Apply(gameEvent, Host);

            if (gameEvent is MapCreatedEvent)
                Game.ConfirmMapReady(); // no views to wait for

            if (TakesSnapshots && Session.IsSyncPoint(gameEvent))
                SyncSnapshots[gameEvent.Id] = GameSnapshot.Capture(Game, sharedOnly: true);

            AppliedCount++;
            EventApplied(this, gameEvent, AppliedCount);
        }
    }

    public override string ToString() => $"peer of player {Player.StableId}";
}
