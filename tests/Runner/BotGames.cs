using FluentAssertions;
using LowAgeRunner;
using LowAgeTests.Core;

namespace LowAgeTests.Runner;

/// <summary>
/// Bots play the current real content (data/data.json) on the standard 20×20 map, for a fixed set of seeds (half of
/// them with shuffled delivery; the first half with the default <see cref="BotWeights"/>, the second half each with
/// its own randomly varied weights), so a data-only change that breaks the game is found. Invariants: no exceptions, peers
/// consistent at every sync point (the session checks), every game progresses and fights, its save replays to the same
/// state from every player's perspective, and some games end.
/// </summary>
public class BotGames
{
    private const int Games = 8;
    private const int MaximumTurns = 30;

    [Fact]
    public void Bots_ShouldPlayTheRealContent_ConsistentlyAndReplayably_FightingAndEndingGames()
    {
        var ended = 0;
        for (var seed = 1; seed <= Games; seed++)
        {
            var builder = new ScenarioBuilder(RealContent.Blueprint)
                .WithPlayers(CoreTestData.Revelators, CoreTestData.Uee)
                .WithSeed(seed);
            if (seed % 2 == 0)
                builder = builder.WithShuffledDelivery(seed);
            var weights = seed <= Games / 2 ? BotWeights.Default : BotWeights.Default.Vary(new Random(seed));
            var session = builder.Start();
            var game = new BotGame(session, seed, weights);
            var because = $"game {seed} (weights: {weights})";

            var turn = game.Play(MaximumTurns);

            var peer = session.Peers[0];
            var over = peer.Game.Defeat.IsGameOver;
            if (over)
                ended++;
            (over || turn >= MaximumTurns).Should().BeTrue($"{because} progresses until it ends or the turn limit");
            session.ConsistencyChecks.Should().BePositive($"{because}: its peers were compared");
            session.Log.OfType<EntityAttackedEvent>().Should().NotBeEmpty($"{because} reaches combat");

            var save = Save.FromJson(Save.Of(peer.Game, SaveReplay.Serializer.Serialize, "", DateTimeOffset.UnixEpoch)
                .ToJson());
            var expected = GameSnapshot.Capture(peer.Game, sharedOnly: true);
            foreach (var player in peer.Game.Players)
                GameSnapshot.Capture(SaveReplay.Replay(RealContent.Blueprint, save, player.StableId), sharedOnly: true)
                    .Should().Be(expected, $"{because}: its save replays to the same state for player {player.StableId}");
        }

        ended.Should().BePositive("some games end within the turn limit");
    }
}
