using FluentAssertions;
using LowAgeRunner;
using LowAgeTests.Core;
using Newtonsoft.Json;

namespace LowAgeTests.Runner;

/// <summary>Every peer records the whole game for every player, and the same, so any of them can tell about it.</summary>
public class MetricsOnEveryPeerTests
{
    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    public void EveryPeer_ShouldPublishTheSame_AndSoShouldAReplay(int seed, bool isDeliveryShuffled)
    {
        var builder = new ScenarioBuilder(RealContent.BlueprintWithoutResearchNeeds).WithPlayers(CoreTestData.Revelators, CoreTestData.Uee)
            .WithMap(StandardMaps.ThirtyByThirty).WithSeed(seed).WithOptions(new GameOptions(StartingSetup: StartingSetupId.Everything));
        var session = (isDeliveryShuffled ? builder.WithShuffledDelivery(seed) : builder).Build();
        var told = session.Peers.Select(peer => ListenTo(peer.Game)).ToList();
        session.Start();
        new BotGame(session, seed).Play(7);

        told[0].Should().HaveCountGreaterThan(12, "rows and happenings of both players for six turns");
        told[1].Should().Equal(told[0]);

        var save = Save.Of(session.Peers[0].Game, SaveReplay.Serializer.Serialize, "", DateTimeOffset.UnixEpoch);
        foreach (var player in save.Players.Keys)
        {
            IReadOnlyList<string>? replayed = null;
            SaveReplay.ReplayInSteps(RealContent.BlueprintWithoutResearchNeeds, save, player, [0, int.MaxValue],
                (stop, game) => replayed = stop == 0 ? ListenTo(game) : replayed);
            replayed.Should().Equal(told[0]);
        }
    }

    private static List<string> ListenTo(LowAgeCore.Game game)
    {
        var told = new List<string>();
        game.Metrics.Published += row => told.Add(JsonConvert.SerializeObject(row));
        game.Metrics.HappeningsPublished += happenings => told.AddRange(happenings.Select(JsonConvert.SerializeObject));
        return told;
    }
}
