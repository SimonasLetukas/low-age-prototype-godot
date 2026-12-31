using FluentAssertions;

namespace LowAgeTests.Core;

public sealed class MetricsFilesTests : IDisposable
{
    private static readonly Guid Game = new("00000000-0000-0000-0000-000000000007");

    private readonly string _folder = Directory.CreateTempSubdirectory("lowage-metrics").FullName;

    private MetricsFiles Sut => new(_folder);

    public void Dispose() => Directory.Delete(_folder, true);

    [Fact]
    public void WhatIsWritten_ShouldBeReadTheSame()
    {
        Sut.Add(Game, Row(1, 7, name: "A, \"B\"\nC"));
        Sut.Add(Game, [new MetricsHappening { PlayerStableId = 1, Turn = 7, Kind = MetricsHappeningKind.Hit, Id = "unit-a", InstanceId = Game, X = 3,
            Amount = 5, OtherId = "unit-b", IsAgainstEnemy = true }]);

        Sut.Games.Should().Equal(Game);
        Sut.RowsOf(Game).Should().BeEquivalentTo([Row(1, 7, name: "A, \"B\"\nC")]);
        var happening = Sut.HappeningsOf(Game).Should().ContainSingle().Subject;
        (happening.Kind, happening.Id, happening.InstanceId, happening.X, happening.Amount, happening.OtherId, happening.IsAgainstEnemy, happening.SawOther)
            .Should().Be((MetricsHappeningKind.Hit, "unit-a", Game, 3, 5, "unit-b", true, false));
    }

    [Fact]
    public void ATurn_ShouldBeWrittenOnce_WhoeverWritesItAgain()
    {
        Sut.Add(Game, Row(0, 1, spent: 5));
        Sut.Add(Game, Row(1, 1, spent: 6));
        Sut.Add(Game, Row(0, 1, spent: 7)); // the other client on this machine, or the game loaded again
        Sut.Add(Game, Row(0, 2, spent: 8));

        Sut.RowsOf(Game).Select(row => (row.PlayerStableId, row.Turn, row.ResourcesScrapsSpent)).Should().Equal((0, 1, 5), (1, 1, 6), (0, 2, 8));
    }

    [Fact]
    public void AFileFromBeforeThereWereAsManyColumns_ShouldBeReadAndGoneOnWith_ItsTurnsReplacedByFullerOnes()
    {
        File.WriteAllText(Path.Combine(_folder, $"{Game}.csv"),
            "PlayerStableId,Turn,PlayerName,FactionId,NoLongerThere,MovedAmount\r\n0,1,A,faction-uee,9,2.5\r\n0,2,A,faction-uee,9,3.5\r\n");

        Sut.RowsOf(Game).Select(row => (row.Turn, row.MovedAmount, row.GameVersion)).Should().Equal((1, 2.5f, ""), (2, 3.5f, ""));
        Sut.Add(Game, Row(0, 2, spent: 4));
        Sut.Add(Game, Row(0, 3, spent: 5));

        Sut.RowsOf(Game).Select(row => (row.Turn, row.MovedAmount, row.ResourcesScrapsSpent)).Should().Equal((1, 2.5f, 0), (2, 0f, 4), (3, 0f, 5));
    }

    [Fact]
    public void ManyWritingAtTheSameTime_ShouldKeepEveryTurn_BelowOneHeader()
    {
        var turns = new[] { 0, 1 }.SelectMany(player => Enumerable.Range(1, 10).Select(turn => (player, turn))).ToList();

        Parallel.ForEach(turns.Concat(turns), new ParallelOptions { MaxDegreeOfParallelism = 8 }, each =>
        {
            while (true)
            {
                try
                {
                    Sut.Add(Game, Row(each.player, each.turn));
                    return;
                }
                catch (IOException)
                {
                    Thread.Sleep(1);
                }
            }
        });

        Sut.RowsOf(Game).Select(row => (row.PlayerStableId, row.Turn)).Should().BeEquivalentTo(turns);
        File.ReadAllLines(Path.Combine(_folder, $"{Game}.csv")).Should().HaveCount(1 + turns.Count);
    }

    [Theory]
    [InlineData("0,1,uee,faction-uee\n")]
    [InlineData("PlayerStableId,Turn\n0,one\n")]
    public void AFileThatCantBeRead_ShouldBeSetAside_SoTheTurnIsWritten(string text)
    {
        File.WriteAllText(Path.Combine(_folder, $"{Game}.csv"), text);

        var aside = Sut.Add(Game, Row(0, 2));

        File.ReadAllText(aside!).Should().Be(text);
        Sut.RowsOf(Game).Should().ContainSingle().Which.Turn.Should().Be(2);
    }

    private static MetricsRow Row(int player, int turn, string name = "A", int spent = 0) => new()
    {
        PlayerStableId = player, Turn = turn, PlayerName = name, FactionId = "faction-uee", ResourcesScrapsSpent = spent, MovedAmount = 0f,
        GameVersion = "v1", PlayedAtUtc = new DateTimeOffset(2027, 1, 15, 8, 30, 0, TimeSpan.Zero)
    };
}
