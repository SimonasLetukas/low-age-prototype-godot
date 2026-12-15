using LowAgeAI;

namespace LowAgeRunner;

/// <summary>
/// A game played by bots, one per peer, until it is over or a number of turns was played: each peer's game is played
/// by the AI that plays in the game (<see cref="AiController"/> with a <see cref="RandomBot"/>), ticked here and the
/// session run after each of its steps, so every command is relayed and applied before the bot decides again.
/// </summary>
public sealed class BotGame
{
    public Session Session { get; }

    /// <summary>The AI playing each peer's player (in peer order).</summary>
    public IReadOnlyList<AiController> Controllers { get; }

    public int Seed { get; }

    /// <summary>Every this many turns, the live game is compared with its save's replay (and at the end).</summary>
    public const int CheckpointTurns = 5;

    /// <summary>Runs after each session run (e.g. checks of what was just played).</summary>
    private Action _afterRun = () => { };

    public BotGame(Session session, int seed, BotWeights? weights = null)
    {
        Session = session;
        Seed = seed;
        Controllers = session.Peers.Select(peer => new AiController(peer.Game, new RandomBot(peer.Game,
                new Random(seed * 31 + peer.Player.StableId), weights)))
            .ToList();
    }

    /// <summary>
    /// Plays until the game is over or <paramref name="maximumTurns"/> turns were played; it stops right when an
    /// action phase starts (a sync point), so its peers can be compared with a replay of its save.
    /// </summary>
    /// <returns>The last turn played.</returns>
    public int Play(int maximumTurns)
    {
        var game = Session.Peers[0].Game;
        for (var steps = 0; steps < maximumTurns * 200; steps++)
        {
            if (game.Defeat.IsGameOver)
                return game.Turns.CurrentTurn;

            if (game.Turns.CurrentPhase.Equals(Data.TurnPhase.Planning))
            {
                // Each player plans in turn (peer order), then the session runs on into the action phase
                foreach (var controller in Controllers)
                    Decide(controller);
                Run();
                if (game.Turns.CurrentTurn >= maximumTurns)
                    return game.Turns.CurrentTurn;
                continue;
            }

            // The owner of the actor in action acts (the others have nothing to decide); nobody else decides before
            // the session ran on (e.g. the next planning phase, if the action ended the action phase)
            foreach (var controller in Controllers)
                if (Decide(controller))
                    break;
            Run();
        }

        throw new InvalidOperationException("The bot game made no progress.");
    }

    /// <summary>
    /// Where two event logs of the same seed part (none: the same game), with entity and event ids (random GUIDs)
    /// renamed in the order they first appear, so only what happened is compared.
    /// </summary>
    public static string? FirstDifference(IReadOnlyList<IGameEvent> first, IReadOnlyList<IGameEvent> second)
    {
        var a = Canonical(first);
        var b = Canonical(second);
        for (var i = 0; i < Math.Max(a.Count, b.Count); i++)
        {
            var left = a.ElementAtOrDefault(i);
            var right = b.ElementAtOrDefault(i);
            if (left == right)
                continue;

            var at = Enumerable.Range(0, Math.Min(left?.Length ?? 0, right?.Length ?? 0))
                .FirstOrDefault(c => left![c] != right![c]);
            return $"event {i + 1} of {a.Count} and {b.Count}: " +
                   $"`…{(left is null ? "(none)" : Excerpt(left, at))}…` and " +
                   $"`…{(right is null ? "(none)" : Excerpt(right, at))}…`";
        }

        return null;
    }

    private static List<string> Canonical(IReadOnlyList<IGameEvent> log)
    {
        var names = new Dictionary<string, string>();
        return log.Select(gameEvent => Guids.Replace(SaveReplay.Serializer.Serialize(gameEvent),
                match => names.TryGetValue(match.Value, out var name) ? name : names[match.Value] = $"#{names.Count}"))
            .ToList();
    }

    private static readonly System.Text.RegularExpressions.Regex Guids =
        new("[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}");

    /// <summary>Some text around a position (to show where two texts differ).</summary>
    private static string Excerpt(string text, int at)
        => text.Substring(Math.Max(0, at - 60), Math.Min(text.Length - Math.Max(0, at - 60), 120));

    /// <summary>Runs the session until nothing is pending, then what follows each run.</summary>
    private void Run()
    {
        Session.Run();
        _afterRun();
    }

    /// <summary>
    /// Lets the AI make its current decision (if it has one) to the end: after each of its steps, the session runs until
    /// its commands were relayed and applied by every peer.
    /// </summary>
    /// <returns>Whether it made a decision.</returns>
    private bool Decide(AiController controller)
    {
        var tick = controller.Tick();
        while (tick is AiTick.Continues)
        {
            Run();
            tick = controller.Tick();
        }

        return tick is AiTick.Finished;
    }

    /// <summary>
    /// Plays like <see cref="Play"/> while checking the rule invariants (<see cref="BotChecks"/>) on every peer after
    /// every event it applies, and then the game as a whole (progress, combat, its save replaying to the same state).
    /// Problems are logged into the report and the game goes on; an exception thrown by the game ends it.
    /// </summary>
    /// <param name="content">The content the game is played with (to replay its save).</param>
    /// <returns>Whether the game ended (a player lost).</returns>
    public bool PlayAndCheck(int maximumTurns, Data.Blueprint content, BotReport report, string group,
        string delivery, string weightsLabel)
    {
        var started = DateTime.UtcNow;
        string Where(Peer peer, string afterEvent) => $"turn {peer.Game.Turns.CurrentTurn} " +
            $"({peer.Game.Turns.CurrentPhase.ToString().Replace("TurnPhase.", "").ToLowerInvariant()} phase), " +
            $"on player {peer.Player.StableId}'s game, {afterEvent}";

        foreach (var peer in Session.Peers)
        {
            var checks = new BotChecks(peer.Game);
            peer.EventApplied += (applying, gameEvent, count) =>
            {
                foreach (var finding in checks.After(gameEvent))
                    report.Add(Seed, finding.Kind, finding.Subject, finding.SubjectId, finding.Detail,
                        Where(applying, $"after event {count} ({gameEvent.GetType().Name})"));
            };
        }

        var contracts = new CommandContracts(Session, Controllers);
        contracts.Found += (peer, finding) => report.Add(Seed, finding.Kind, finding.Subject, finding.SubjectId,
            finding.Detail, Where(peer ?? Session.Peers[0], $"after event {(peer ?? Session.Peers[0]).AppliedCount}"));
        var liveness = Liveness.Of(Session);
        liveness.Found += (game, finding) => report.Add(Seed, finding.Kind, finding.Subject, finding.SubjectId,
            finding.Detail, Where(Session.Peers[0], $"after event {Session.Peers[0].AppliedCount}"));
        _afterRun = () =>
        {
            contracts.Verify();
            liveness.Verify();
        };

        // Checkpoints: the first peer's shared state every few turns (when an action phase starts, a sync point), to
        // find where the save's replay parts from the live game
        var checkpoints = new List<(int Turn, int Events, string Snapshot)>();
        Session.Peers[0].EventApplied += (peer, gameEvent, count) =>
        {
            if (gameEvent is ActionPhaseStartedEvent && peer.Game.Turns.CurrentTurn % CheckpointTurns == 0
                                                     && peer.Game.Turns.CurrentTurn > 0)
                checkpoints.Add((peer.Game.Turns.CurrentTurn, count,
                    GameSnapshot.Capture(peer.Game, sharedOnly: true)));
        };

        // Every event survives a serialization round trip
        var roundTrips = 0;
        Session.Relaying += (gameEvent, json) =>
        {
            roundTrips++;
            var again = SaveReplay.Serializer.Serialize(SaveReplay.Serializer.Deserialize(json));
            if (again == json)
                return;

            var at = Enumerable.Range(0, Math.Min(json.Length, again.Length)).FirstOrDefault(i => json[i] != again[i]);
            report.Add(Seed, "Serialization: an event changes in a round trip", gameEvent.GetType().Name,
                $"round trip/{gameEvent.GetType().Name}",
                $"serialized `…{Excerpt(json, at)}…`, read and serialized again `…{Excerpt(again, at)}…`",
                Where(Session.Peers[0], $"after event {Session.Peers[0].AppliedCount}"));
        };

        Session.OnDivergence = divergence =>
        {
            var (first, other) = divergence.FirstDifference;
            report.Add(Seed, "Peers diverged", "the players' games", "divergence",
                $"{divergence.First} has `{first}`, {divergence.Other} has `{other}` (the first differing line of " +
                "their shared snapshots; later divergences of this game are counted)",
                Where(divergence.First, $"at the sync point {divergence.SyncPoint.GetType().Name}"));
        };

        var turn = 0;
        try
        {
            turn = Play(maximumTurns);
        }
        catch (RunawayException)
        {
            turn = Session.Peers[0].Game.Turns.CurrentTurn; // already reported by the liveness checks
        }
        catch (Exception exception)
        {
            var peer = Session.Peers[0];
            var frames = (exception.StackTrace ?? "").Split('\n')
                .Where(line => line.Contains("LowAge"))
                .Take(5)
                .Select(line => line.Trim());
            report.Add(Seed, $"Exception: {exception.GetType().Name}", "the game", "exception",
                $"{exception.Message} (the game stopped here) — {string.Join(" < ", frames)}",
                Where(peer, $"after event {peer.AppliedCount}"));
            turn = peer.Game.Turns.CurrentTurn;
        }

        liveness.Finish(); // the last turn ends here (before the checks of the whole game)
        var first = Session.Peers[0];
        var ended = first.Game.Defeat.IsGameOver;
        if (Session.Log.OfType<EntityAttackedEvent>().Any() is false)
            report.Add(Seed, "Game: no combat", "the game", "combat", $"nobody attacked in {turn} turns",
                Where(first, "at the end"));

        try
        {
            var save = Save.FromJson(Save.Of(first.Game, SaveReplay.Serializer.Serialize, "", DateTimeOffset.UnixEpoch)
                .ToJson());
            checkpoints.Add((turn, first.AppliedCount, GameSnapshot.Capture(first.Game, sharedOnly: true)));
            foreach (var player in first.Game.Players)
            {
                // Replayed once, in steps: the first checkpoint where the replay differs from the live game
                var matched = "the start";
                var differs = false;
                SaveReplay.ReplayInSteps(content, save, player.StableId, checkpoints.Select(c => c.Events),
                    (events, replay) =>
                    {
                        if (differs)
                            return;

                        var checkpoint = checkpoints.First(c => c.Events == events);
                        var replayed = GameSnapshot.Capture(replay, sharedOnly: true);
                        if (replayed == checkpoint.Snapshot)
                        {
                            matched = $"turn {checkpoint.Turn} (event {events})";
                            return;
                        }

                        differs = true;
                        var expectedLines = checkpoint.Snapshot.Split('\n');
                        var replayedLines = replayed.Split('\n');
                        var line = Enumerable.Range(0, Math.Min(expectedLines.Length, replayedLines.Length))
                            .FirstOrDefault(i => expectedLines[i] != replayedLines[i]);
                        report.Add(Seed, "Save replay differs", $"the save replayed as player {player.StableId}",
                            $"replay/{player.StableId}",
                            $"at turn {checkpoint.Turn} (event {events}) the live game has " +
                            $"`{expectedLines.ElementAtOrDefault(line)?.Trim()}`, the replay " +
                            $"`{replayedLines.ElementAtOrDefault(line)?.Trim()}` (snapshot line {line + 1}); they " +
                            $"still matched at {matched}",
                            Where(first, "at the end"));
                    });
            }
        }
        catch (Exception exception)
        {
            report.Add(Seed, $"Save replay failed: {exception.GetType().Name}", "the game's save", "replay",
                exception.Message, Where(first, "at the end"));
        }

        report.AddChecks(contracts.Checked.Append(new KeyValuePair<string, int>(
            "events survive a serialization round trip", roundTrips)).Append(new KeyValuePair<string, int>(
            "save replays match the live game at checkpoints", checkpoints.Count * first.Game.Players.Count))
            .ToDictionary());
        report.AddTurns(Seed, liveness.Turns);
        var defeated = first.Game.Players.Where(player => first.Game.Defeat.IsDefeated(player))
            .Select(player => $"player {player.StableId} ({player.Faction}) lost").ToList();
        report.AddGame(new BotReport.GameRow(Seed, group, delivery, weightsLabel, turn, ended,
            ended ? string.Join(", ", defeated) : "turn limit", DateTime.UtcNow - started,
            string.Join("; ", Controllers.Select((controller, index) => $"player {index}: " + string.Join(", ",
                controller.Bot.Accepted.OrderBy(pair => pair.Key).Select(pair => $"{pair.Key} {pair.Value}"))))));
        return ended;
    }
}
