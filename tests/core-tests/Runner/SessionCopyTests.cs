using System.Text.RegularExpressions;
using FluentAssertions;
using LowAgeAI;
using LowAgeRunner;
using LowAgeTests.Core;

namespace LowAgeTests.Runner;

/// <summary>
/// Copying a running session (<see cref="Session.Copy"/>) on the real content, everything a faction has on the map: the
/// copy stands where the original does, goes on as it would with the same commands, and neither touches the other.
/// </summary>
public partial class SessionCopyTests
{
    private static Session InTheMiddleOfAGame(int seed)
    {
        var session = new ScenarioBuilder(RealContent.BlueprintWithoutResearchNeeds)
            .WithPlayers(CoreTestData.Revelators, CoreTestData.Uee).WithSeed(seed).WithMap(StandardMaps.ThirtyByThirty)
            .WithOptions(new GameOptions(StartingSetup: StartingSetupId.Everything)).Start();
        PlayOn(session, seed, actions: 25);
        return session;
    }

    /// <summary>
    /// Random bots play the session on for some actions, from wherever it is (a bot's controller can't join midway).
    /// </summary>
    private static void PlayOn(Session session, int seed, int actions)
    {
        var bots = session.Peers.ToDictionary(peer => peer,
            peer => new RandomBot(peer.Game, new Random(seed + peer.Player.StableId)));
        var game = session.Peers[0].Game;
        while (actions > 0 && game.Defeat.IsGameOver is false)
        {
            if (game.Turns.CurrentPhase.Equals(TurnPhase.Planning))
            {
                foreach (var (peer, bot) in bots)
                {
                    foreach (var _ in bot.PlanPlanningPhase())
                        session.Run();
                    if (peer.Game.Turns.IsEndRequested is false)
                        peer.LocalPlayer.EndTurn();
                }

                session.Run();
                continue;
            }

            actions--;
            var acting = game.Turns.ActorInAction!;
            var owner = session.Peer(acting.Player);
            foreach (var _ in bots[owner].Act((LowAgeCore.Actor)owner.Game.Entities.GetById(acting.InstanceId)!))
                session.Run();
            if (acting.Equals(game.Turns.ActorInAction) && owner.Game.Turns.IsEndRequested is false)
                owner.LocalPlayer.EndTurn();
            session.Run();
        }
    }

    private static List<string> StatesOf(Session session)
        => session.Peers.Select(peer => GameSnapshot.Capture(peer.Game)).ToList();

    /// <summary>The events, but for their own new ids.</summary>
    private static List<string> EventsOf(Session session, int from) => session.Log.Skip(from)
        .Select(gameEvent => OwnIds().Replace(SaveReplay.Serializer.Serialize(gameEvent), "")).ToList();

    [GeneratedRegex("\"(Id|AbilityExecutionRequestedEventId)\":\"[^\"]*\"")]
    private static partial Regex OwnIds();

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void ACopy_ShouldStandWhereTheOriginalDoes_GoOnAsItWould_AndLeaveItAlone(int seed)
    {
        var original = InTheMiddleOfAGame(seed);
        var before = StatesOf(original);
        var from = original.Log.Count;

        var copy = original.Copy();
        StatesOf(copy).Should().Equal(before);

        PlayOn(copy, seed: 77, actions: 25);
        StatesOf(original).Should().Equal(before, "the copy went on by itself");
        StatesOf(copy).Should().NotEqual(before);

        var copiesEnd = StatesOf(copy);
        PlayOn(original, seed: 77, actions: 25);
        EventsOf(original, from).Should().Equal(EventsOf(copy, from));
        StatesOf(original).Should().Equal(copiesEnd);
        StatesOf(copy).Should().Equal(copiesEnd, "the original went on by itself");
    }

    [Fact]
    public void CopiesOfOneSession_ShouldPlayOnAtTheSameTime()
    {
        var original = InTheMiddleOfAGame(4);
        var before = StatesOf(original);
        var alone = original.Copy();
        PlayOn(alone, seed: 0, actions: 10);

        var ends = new List<string>[8];
        Parallel.For(0, ends.Length, index =>
        {
            var copy = original.Copy();
            copy.ComparesPeers = false;
            PlayOn(copy, seed: index % 2 * 5, actions: 10);
            ends[index] = StatesOf(copy);
        });

        foreach (var index in new[] { 0, 2, 4, 6 })
            ends[index].Should().Equal(StatesOf(alone));
        ends[1].Should().NotEqual(ends[0]).And.Equal(ends[3]).And.Equal(ends[7]);
        StatesOf(original).Should().Equal(before);
    }

    [Fact]
    public void WhoListensToTheOriginal_ShouldNotHearTheCopy()
    {
        var original = GameplayTestBlueprint.Scenario().Start();
        var heard = 0;
        original.Peers[0].EventApplied += (_, _, _) => heard++;
        original.Relaying += (_, _) => heard++;

        Play.Turn(original.Copy());

        heard.Should().Be(0);
    }

    [Fact]
    public void WithoutComparingThePeers_AGame_ShouldGoTheSameWay()
    {
        var original = InTheMiddleOfAGame(5);
        var copy = original.Copy();
        copy.ComparesPeers = false;
        var checks = copy.ConsistencyChecks;

        PlayOn(copy, seed: 3, actions: 5);
        PlayOn(original, seed: 3, actions: 5);

        copy.ConsistencyChecks.Should().Be(checks);
        StatesOf(copy).Should().Equal(StatesOf(original));
    }
}
