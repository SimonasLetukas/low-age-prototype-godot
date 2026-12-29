using FluentAssertions;
using LowAgeRunner;
using LowAgeTests.Core;
using static LowAgeTests.Runner.GameplayTestBlueprint;

namespace LowAgeTests.Runner;

/// <summary>
/// The determinism and save checks of the bot games: event logs compared without their random ids
/// (<see cref="BotGame.FirstDifference"/>), and a save replayed in steps (<see cref="SaveReplay.ReplayInSteps"/>).
/// </summary>
public class DeterminismTests
{
    private static Player A => CoreTestData.Revelators;

    private static Session Start() => Scenario([Leader, Fighter, Builder]).WithMap("""
        000.....
        000.....
        ........
        ........
        .....111
        .....111
        """).Start();

    [Fact]
    public void LogsThatDifferOnlyInTheirIds_ShouldBeTheSame_AndOthersShouldNot()
    {
        var unit = Guid.NewGuid();
        List<IGameEvent> first = [new UnitMovedAlongPathEvent(unit, [1, 2, 3])];
        List<IGameEvent> renamed = [new UnitMovedAlongPathEvent(Guid.NewGuid(), [1, 2, 3])];
        List<IGameEvent> elsewhere = [new UnitMovedAlongPathEvent(unit, [1, 2, 4])];

        BotGame.FirstDifference(first, renamed).Should().BeNull("only the random ids differ");
        BotGame.FirstDifference(first, elsewhere).Should().StartWith("event 1 of 1 and 1");
        BotGame.FirstDifference(first, first.Append(new ActionPhaseStartedEvent { Turn = 1 }).ToList()).Should()
            .StartWith("event 2 of 1 and 2");
    }

    [Fact]
    public void TheEntitiesAPeerPlaces_ShouldHaveTheSameIds_InTwoPlaysOfASeed()
    {
        // The initiative order breaks a tie of creation tokens by instance id: a placed entity's id decides it
        static List<Guid> PlacedIds(Session session) => session.Log.OfType<EntityPlacedRequestEvent>()
            .Select(placed => placed.InstanceId).ToList();

        var first = PlacedIds(Start());
        var second = PlacedIds(Start());

        first.Should().NotBeEmpty().And.Equal(second);
    }

    [Theory]
    [InlineData(3, "marsh")]
    [InlineData(4, "mountains")]
    public void ATargetedTilesPoint_ShouldSurviveASerializationRoundTrip_WithItsTerrain(int x, string terrain)
    {
        var game = Scenario([Leader]).WithMap("""
            00.~^
            00.~^
            ...11
            ...11
            """).Start().Peer(A).Game;
        var point = game.Map!.Grid.GetTile(new LowAgeCommon.Vector2Int(x, 0), false)!.Point;
        point.OriginalTerrainIndex.Should().NotBe(0, $"{terrain} isn't the first terrain");
        var execution = new AbilityExecutionRequestedEvent
        {
            SourceActorId = Guid.NewGuid(),
            AbilityId = Hex,
            Focus = new LowAgeCore.TargetFocus
            {
                Reservation = new AbilityReservationResult
                    { PlayerStableId = 0, ActionWasReserved = false, ReservedConsumableResources = [] },
                TargetEntity = null,
                TargetTile = point
            }
        };

        var json = SaveReplay.Serializer.Serialize(execution);
        var read = SaveReplay.Serializer.Deserialize(json);

        SaveReplay.Serializer.Serialize(read).Should().Be(json);
        var readPoint = ((LowAgeCore.TargetFocus)((AbilityExecutionRequestedEvent)read).Focus).TargetTile!;
        readPoint.OriginalTerrainIndex.Should().Be(point.OriginalTerrainIndex);
        readPoint.CalculatedTerrainIndex.Should().Be(point.CalculatedTerrainIndex);
        readPoint.IsImpassable.Should().Be(point.IsImpassable);
    }

    [Fact]
    public void TheSameSeed_ShouldPlayTheSameGame()
    {
        var first = new BotGame(Start(), 7);
        var second = new BotGame(Start(), 7);

        first.Play(6);
        second.Play(6);

        BotGame.FirstDifference(first.Session.Log, second.Session.Log).Should().BeNull();
    }

    [Fact]
    public void ASaveReplayedInSteps_ShouldMatchTheLiveGameAtEachStop()
    {
        var session = Start();
        var peer = session.Peer(A);
        var live = new Dictionary<int, string>();
        peer.EventApplied += (applying, gameEvent, count) =>
        {
            if (gameEvent is ActionPhaseStartedEvent)
                live[count] = GameSnapshot.Capture(applying.Game, sharedOnly: true);
        };
        for (var turn = 0; turn < 3; turn++)
            Play.Turn(session);
        var save = Save.FromJson(Save.Of(peer.Game, SaveReplay.Serializer.Serialize, "", DateTimeOffset.UnixEpoch)
            .ToJson());

        var replayed = new Dictionary<int, string>();
        SaveReplay.ReplayInSteps(Content([Leader, Fighter, Builder]), save, A.StableId, live.Keys, (events, game) =>
            replayed[events] = GameSnapshot.Capture(game, sharedOnly: true));

        live.Should().HaveCount(3);
        replayed.Should().Equal(live);
    }
}
