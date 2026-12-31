using CsvHelper;
using FluentAssertions;
using LowAgeCore;

namespace LowAgeTests;

public class GameMetricsTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"lowage-metrics-{Guid.NewGuid()}");
    private string File => Path.Combine(_folder, "game.csv");

    public void Dispose() => Directory.Delete(_folder, true);

    [Fact]
    public void ManyWritingAtTheSameTime_ShouldKeepEveryRow_BelowOneHeader()
    {
        var rows = Enumerable.Range(0, 2)
            .SelectMany(_ => new[] { 0, 1 }.SelectMany(player => Enumerable.Range(1, 10).Select(turn => Row(player, turn))))
            .ToList();

        Parallel.ForEach(rows, new ParallelOptions { MaxDegreeOfParallelism = 8 }, row =>
        {
            while (true)
            {
                try
                {
                    GameMetrics.Write(row, File);
                    return;
                }
                catch (IOException)
                {
                    Thread.Sleep(1);
                }
            }
        });

        var lines = System.IO.File.ReadAllLines(File);
        lines[0].Should().StartWith($"{nameof(MetricsRow.PlayerStableId)},{nameof(MetricsRow.Turn)},");
        lines.Skip(1).Select(line => string.Join(",", line.Split(',').Take(2))).Should().BeEquivalentTo(
            new[] { 0, 1 }.SelectMany(player => Enumerable.Range(1, 10).Select(turn => $"{player},{turn}")));
    }

    [Fact]
    public void AFileWithoutItsHeader_ShouldBeSetAside_SoTheNextRowIsWritten()
    {
        Directory.CreateDirectory(_folder);
        System.IO.File.WriteAllText(File, "0,1,uee,faction-uee\n");

        var write = () => GameMetrics.Write(Row(0, 2), File);
        write.Should().Throw<CsvHelperException>();
        var setAside = GameMetrics.SetAside(File);
        write.Should().NotThrow();

        System.IO.File.ReadAllText(setAside).Should().Be("0,1,uee,faction-uee\n");
        System.IO.File.ReadAllLines(File).Should().HaveCount(2);
    }

    private static MetricsRow Row(int player, int turn) => new()
    {
        PlayerStableId = player, Turn = turn, PlayerName = "", FactionId = ""
    };
}
