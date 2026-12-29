using System.Text;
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
        : this(session, seed, peer => new RandomBot(peer.Game, new Random(seed * 31 + peer.Player.StableId), weights))
    {
    }

    /// <summary>A game whose players decide as given (e.g. replaying recorded commands instead of at random).</summary>
    public BotGame(Session session, int seed, Func<Peer, IAiDecisions> decisions)
    {
        Session = session;
        Seed = seed;
        Controllers = session.Peers.Select(peer => new AiController(peer.Game, decisions(peer))).ToList();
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
    /// <param name="dataHash">The content's hash (<see cref="Data.Blueprint.ComputeHash"/>), so a game's save written
    /// next to the report loads in the game.</param>
    /// <param name="saveAlways">Write the game's save next to the report even without new problems.</param>
    /// <param name="statistics">Where to add what the game's bots did and how it ended (none: not counted).</param>
    public bool PlayAndCheck(int maximumTurns, Data.Blueprint content, BotReport report, string group,
        string delivery, string weightsLabel, string dataHash = "", bool saveAlways = false,
        BotStatistics? statistics = null)
    {
        var started = DateTime.UtcNow;
        var counts = statistics is null ? null : BotStatistics.Follow(this);
        var history = new History(this);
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
                        Where(applying, $"after event {count} ({gameEvent.GetType().Name})"),
                        () => history.Describe(applying, finding.SubjectId));
            };
        }

        var contracts = new CommandContracts(Session, Controllers);
        contracts.Found += (peer, finding) => report.Add(Seed, finding.Kind, finding.Subject, finding.SubjectId,
            finding.Detail, Where(peer ?? Session.Peers[0], $"after event {(peer ?? Session.Peers[0]).AppliedCount}"),
            () => history.Describe(peer ?? Session.Peers[0], finding.SubjectId));
        var liveness = Liveness.Of(Session);
        liveness.Found += (game, finding) => report.Add(Seed, finding.Kind, finding.Subject, finding.SubjectId,
            finding.Detail, Where(Session.Peers[0], $"after event {Session.Peers[0].AppliedCount}"),
            () => history.Describe(Session.Peers[0], finding.SubjectId));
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
                Where(Session.Peers[0], $"after event {Session.Peers[0].AppliedCount}"),
                () => history.Describe(Session.Peers[0], ""));
        };

        Session.OnDivergence = divergence =>
        {
            var differences = SnapshotDiff.Differences(divergence.FirstSnapshot, divergence.OtherSnapshot, 200);
            if (report.Add(Seed, "Peers diverged", "the players' games", "divergence",
                    $"{divergence.First} and {divergence.Other} differ: {string.Join("; ", differences.Take(3))}" +
                    $"{(differences.Count > 3 ? $" (and {differences.Count - 3} more)" : "")} (later divergences of " +
                    "this game are counted)",
                    Where(divergence.First, $"at the sync point {divergence.SyncPoint.GetType().Name}"),
                    () => history.Describe(divergence.First, "")))
                AddSnapshots(report, "divergence", divergence.FirstSnapshot, divergence.OtherSnapshot, differences);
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
                Where(peer, $"after event {peer.AppliedCount}"), () => history.Describe(peer, ""));
            turn = peer.Game.Turns.CurrentTurn;
        }

        liveness.Finish(); // the last turn ends here (before the checks of the whole game)
        var first = Session.Peers[0];
        var ended = first.Game.Defeat.IsGameOver;
        // A game may end in a loss nobody fought for (a key unit walking over a flame, a player without entities)
        if (ended is false && Session.Log.OfType<EntityAttackedEvent>().Any() is false)
            report.Add(Seed, "Game: no combat", "the game", "combat", $"nobody attacked in {turn} turns",
                Where(first, "at the end"));

        try
        {
            var save = Save.FromJson(Save.Of(first.Game, SaveReplay.Serializer.Serialize, "", DateTimeOffset.UnixEpoch)
                .ToJson());
            foreach (var peer in Session.Peers.Skip(1))
            {
                var events = Save.Of(peer.Game, SaveReplay.Serializer.Serialize, "", DateTimeOffset.UnixEpoch).Events;
                var index = save.Events.Zip(events).ToList().FindIndex(pair => pair.First != pair.Second);
                if (index >= 0)
                    report.Add(Seed, "Save: the players' saves differ", $"the save of player {peer.Player.StableId}",
                        $"save/{peer.Player.StableId}", $"event {index} is `{events[index]}`, in player " +
                                                        $"{first.Player.StableId}'s save `{save.Events[index]}`",
                        Where(first, "at the end"));
            }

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
                        var differences = SnapshotDiff.Differences(checkpoint.Snapshot, replayed, 200);
                        if (report.Add(Seed, "Save replay differs", $"the save replayed as player {player.StableId}",
                                $"replay/{player.StableId}",
                                $"at turn {checkpoint.Turn} (event {events}) the live game and the replay differ: " +
                                $"{string.Join("; ", differences.Take(3))}" +
                                (differences.Count > 3 ? $" (and {differences.Count - 3} more)" : "") +
                                "; they still " +
                                $"matched at {matched}",
                                Where(first, "at the end")))
                            AddSnapshots(report, $"replay-{player.StableId}", checkpoint.Snapshot, replayed,
                                differences);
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
            "the players' saves hold the same events", Session.Peers.Count - 1)).Append(new KeyValuePair<string, int>(
            "save replays match the live game at checkpoints", checkpoints.Count * first.Game.Players.Count))
            .ToDictionary());
        report.AddTurns(Seed, liveness.Turns);
        if (counts is not null)
            statistics!.Add(counts, first.Game, ended, turn, Session.Log.Count);
        if (saveAlways || report.HasNewProblems(Seed))
            report.AddFile(Seed, $"game-{Seed}.save", Save.Of(first.Game, SaveReplay.Serializer.Serialize, dataHash,
                DateTimeOffset.UtcNow).ToJson());
        var defeated = first.Game.Players.Where(player => first.Game.Defeat.IsDefeated(player))
            .Select(player => $"player {player.StableId} ({player.Faction}) lost").ToList();
        report.AddGame(new BotReport.GameRow(Seed, group, delivery, weightsLabel, turn, ended,
            ended ? string.Join(", ", defeated) : "turn limit", DateTime.UtcNow - started,
            string.Join("; ", Controllers.Select((controller, index) => $"player {index}: " + string.Join(", ",
                controller.Bot.Accepted.OrderBy(pair => pair.Key).Select(pair => $"{pair.Key} {pair.Value}"))))
            + (contracts.Checked.GetValueOrDefault(CommandContracts.MovesThroughEnemyUnits) is var through and > 0
                ? $"; moves through enemy units {through}"
                : "")
            + (contracts.Checked.GetValueOrDefault(CommandContracts.CreatedEntities) is var created and > 0
                ? $"; entities created by abilities {created}"
                : "")
            + (contracts.Checked.GetValueOrDefault(CommandContracts.AbilitiesModified) is var modified and > 0
                ? $"; abilities modified {modified}"
                : "")));
        return ended;
    }

    /// <summary>
    /// The snapshots that differ (live and other, e.g. the other peer's or the replay's) and their diff.
    /// </summary>
    private void AddSnapshots(BotReport report, string name, string first, string second, IList<string> differences)
    {
        report.AddFile(Seed, $"game-{Seed}-{name}-first.json", first);
        report.AddFile(Seed, $"game-{Seed}-{name}-second.json", second);
        report.AddFile(Seed, $"game-{Seed}-{name}-diff.txt", string.Join("\n", differences) + "\n");
    }

    /// <summary>
    /// What led to a problem: each peer's last events, each bot's last commands and the events about an entity, in
    /// readable form (entity ids as their blueprint and short id).
    /// </summary>
    private sealed class History
    {
        private const int Kept = 8;
        private readonly BotGame _game;
        private readonly Dictionary<Peer, Queue<(int Number, IGameEvent Event)>> _events = [];
        private readonly List<Queue<string>> _commands = [];

        public History(BotGame game)
        {
            _game = game;
            foreach (var peer in game.Session.Peers)
            {
                var events = _events[peer] = new Queue<(int, IGameEvent)>();
                peer.EventApplied += (_, gameEvent, count) =>
                {
                    events.Enqueue((count, gameEvent));
                    if (events.Count > Kept)
                        events.Dequeue();
                };
            }

            foreach (var controller in game.Controllers)
            {
                var commands = new Queue<string>();
                _commands.Add(commands);
                controller.Bot.Issued += (command, result) =>
                {
                    commands.Enqueue($"{command.Kind} {Text(command)}: " +
                                     (result.IsValid ? "accepted" : $"refused ({result.Message})"));
                    if (commands.Count > Kept)
                        commands.Dequeue();
                };
            }
        }

        /// <summary>What led there, as seen on the peer; the events about the subject's entity, if it is one.</summary>
        public string Describe(Peer peer, string subjectId)
        {
            var game = peer.Game;
            var text = new StringBuilder();
            text.AppendLine($"last events on player {peer.Player.StableId}'s game:");
            foreach (var (number, gameEvent) in _events[peer])
                text.AppendLine($"  {number}: {Readable(gameEvent, game)}");

            for (var index = 0; index < _commands.Count; index++)
            {
                text.AppendLine($"last commands of player {_game.Session.Peers[index].Player.StableId}'s bot:");
                foreach (var command in _commands[index])
                    text.AppendLine($"  {command}");
            }

            if (subjectId.Length >= 36 && Guid.TryParse(subjectId[..36], out var entityId))
            {
                var about = _game.Session.Log.Select((gameEvent, index) => (Number: index + 1, Event: gameEvent))
                    .Where(item => SaveReplay.Serializer.Serialize(item.Event).Contains(entityId.ToString()))
                    .TakeLast(Kept).ToList();
                text.AppendLine($"events about {Short(entityId, game)} (of the session's {_game.Session.Log.Count}):");
                foreach (var (number, gameEvent) in about)
                    text.AppendLine($"  {number}: {Readable(gameEvent, game)}");
            }

            return text.ToString().TrimEnd();
        }

        private static string Text(LowAgeAI.AiCommand command)
        {
            var parts = new List<string>();
            if (command.Actor is { } actor)
                parts.Add($"{actor.Blueprint.Id} {actor.InstanceId.ToString()[..8]}");
            if (command.Ability is { } ability)
                parts.Add($"with {ability.Blueprint.Id}");
            if (command.Target is { } target)
                parts.Add($"on {target.Blueprint.Id} {target.InstanceId.ToString()[..8]}");
            if (command.Tile is { } tile)
                parts.Add($"on tile {tile.Position}");
            if (command.Destination is { } destination)
                parts.Add($"to {destination.Position}");
            if (command.AttackType is { } type)
                parts.Add($"({type})");
            return string.Join(" ", parts);
        }

        /// <summary>
        /// An event as short JSON: no type name or event id, entity ids as their blueprint and short id.
        /// </summary>
        private static string Readable(IGameEvent gameEvent, Game game)
        {
            var json = SaveReplay.Serializer.Serialize(gameEvent);
            json = TypeAndId.Replace(json, "");
            json = Guids.Replace(json, match => Guid.TryParse(match.Value, out var id) ? Short(id, game) : match.Value);
            json = json.Length > 160 ? json[..160] + "…" : json;
            return $"{gameEvent.GetType().Name} {json}";
        }

        private static string Short(Guid id, Game game) => game.Entities.GetById(id) is { } entity
            ? $"{entity.Blueprint.Id} {id.ToString()[..8]}"
            : id.ToString()[..8];

        private static readonly System.Text.RegularExpressions.Regex TypeAndId =
            new("\"\\$type\":\"[^\"]*\",?|\"Id\":\"[0-9a-fA-F-]{36}\",?");
    }
}
