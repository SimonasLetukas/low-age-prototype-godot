using FluentAssertions;
using LowAgeAI;
using LowAgeRunner;
using LowAgeTests.Core;

namespace LowAgeTests.AI;

/// <summary>
/// AI seats played asynchronously, as a host would in the game: every frame the server relays at most one request
/// (the network is slow), each seat applies what it received and its AI takes at most one step, never waiting for
/// anything itself. The bot games play the same AI with the session run after each step instead.
/// </summary>
public class AiPlayerTests
{
    [Fact]
    public void AiPlayers_ShouldPlayAGameAgainstEachOther_WhenTickedWithSlowDelivery()
    {
        var relay = new SlowRelay(RealContent.Blueprint, [CoreTestData.Revelators, CoreTestData.Uee], seed: 7);
        var first = relay.Seats[0].Game;

        relay.Play(frames: 50_000, stop: () => first.Turns.CurrentTurn >= 4);

        (first.Turns.CurrentTurn >= 4 || first.Defeat.IsGameOver).Should().BeTrue(
            $"the AIs should keep the game going, but it is turn {first.Turns.CurrentTurn} " +
            $"({first.Turns.CurrentPhase})");
        relay.Seats.Should().AllSatisfy(seat => seat.Controller.Bot.Accepted.Values.Sum().Should().BePositive());
        relay.SyncPoints.Should().BeGreaterThan(3);
        relay.Divergences.Should().BeEmpty("every seat applied the same events");
    }

    [Fact]
    public void AiController_ShouldWait_UntilItsGameAppliedWhatItRequested()
    {
        var relay = new SlowRelay(RealContent.Blueprint, [CoreTestData.Revelators, CoreTestData.Uee], seed: 3);
        var seat = relay.Seats[0];
        int Commands() => seat.Controller.Bot.Accepted.Values.Sum()
                          + seat.Controller.Bot.Refused.Values.Sum(messages => messages.Values.Sum());

        // Its first planning phase, right after a command it issued (its request isn't relayed yet)
        relay.Play(frames: 5_000, stop: () => seat.Game.Turns.CurrentTurn >= 1 && seat.Controller.IsWaiting
                                              && Commands() > 0);
        seat.Controller.IsWaiting.Should().BeTrue();
        var issued = Commands();

        for (var tick = 0; tick < 10; tick++)
            seat.Tick().Should().Be(AiTick.Idle, "it waits for its requests to come back applied");
        Commands().Should().Be(issued, "it issues nothing while waiting");

        relay.Play(frames: 5_000, stop: () => Commands() > issued);
        Commands().Should().BeGreaterThan(issued, "it goes on once its game applied what it requested");
    }

    /// <summary>
    /// The server's part for AI seats only: relays one request per frame (each seat gets its own copy of the event,
    /// like over the network) and lets the session coordinator react; then every seat ticks once.
    /// </summary>
    private sealed class SlowRelay
    {
        public IReadOnlyList<AiPlayer> Seats { get; }

        /// <summary>Sync points every seat applied, where their shared snapshots were compared.</summary>
        public int SyncPoints { get; private set; }

        /// <summary>The sync points where the seats' shared snapshots differed.</summary>
        public List<string> Divergences { get; } = [];

        private readonly Dictionary<Guid, List<string>> _snapshots = [];

        private readonly SessionCoordinator _coordinator;
        private readonly Queue<IGameEvent> _requests = [];
        private readonly HashSet<Guid> _relayed = [];

        public SlowRelay(Data.Blueprint content, IReadOnlyList<Player> players, int seed)
        {
            _coordinator = new SessionCoordinator(() => players.Select(player => player.StableId).ToList(),
                () => false, new SharedRandom(seed));
            _coordinator.EventRaised += Relay;
            Seats = players.Select(player => new AiPlayer(content, players, player, new Random(seed + player.StableId)))
                .ToList();
            foreach (var seat in Seats)
            {
                seat.EventRequested += _requests.Enqueue;
                seat.Game.Events.Executed += gameEvent => CompareAtSyncPoint(seat, gameEvent);
            }
            _coordinator.CreateMap(MapDefinition.FromTextGrid(StandardMaps.TwentyByTwenty, "standard-20x20"));
        }

        /// <summary>Plays frames until <paramref name="stop"/> (checked before each frame) or the game is over.</summary>
        public void Play(int frames, Func<bool> stop)
        {
            for (var frame = 0; frame < frames; frame++)
            {
                if (Seats[0].Game.Defeat.IsGameOver || stop())
                    return;

                if (_requests.TryDequeue(out var request) && _relayed.Contains(request.Id) is false)
                    Relay(request);
                foreach (var seat in Seats)
                    seat.Tick();
            }
        }

        /// <summary>
        /// Right after an action phase started or an action ended, every seat's shared state is the same (like the
        /// runner session checks).
        /// </summary>
        private void CompareAtSyncPoint(AiPlayer seat, IGameEvent gameEvent)
        {
            if (gameEvent is not (ActionPhaseStartedEvent or ActionEndedResponseEvent))
                return;

            var snapshots = _snapshots.TryGetValue(gameEvent.Id, out var existing)
                ? existing
                : _snapshots[gameEvent.Id] = [];
            snapshots.Add(GameSnapshot.Capture(seat.Game, sharedOnly: true));
            if (snapshots.Count < Seats.Count)
                return;

            SyncPoints++;
            if (snapshots.Distinct().Count() > 1)
                Divergences.Add($"after {gameEvent.GetType().Name} in turn {seat.Game.Turns.CurrentTurn}");
            _snapshots.Remove(gameEvent.Id);
        }

        private void Relay(IGameEvent gameEvent)
        {
            _relayed.Add(gameEvent.Id);
            var json = SaveReplay.Serializer.Serialize(gameEvent);
            foreach (var seat in Seats)
                seat.Receive(SaveReplay.Serializer.Deserialize(json));
            _coordinator.HandleEvent(SaveReplay.Serializer.Deserialize(json));
        }
    }
}
