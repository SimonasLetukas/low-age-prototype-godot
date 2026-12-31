using LowAgeBalance;
using LowAgeCore;
using LowAgeTests.Core;
using Newtonsoft.Json;

namespace LowAgeCoreTests.Balance;

/// <summary>One game between two plans, with its metrics and its save, for every test to read.</summary>
public sealed class PlayedGameFixture : IDisposable
{
    public string Folder { get; } = Directory.CreateTempSubdirectory("lowage-games").FullName;
    public PlayedGame Played { get; }
    public Save Save { get; private set; } = null!;

    public PlayedGameFixture() => Played = Commands.GamesOn("TwisterSmall").Play(Commands.Plans["revelators-attack"], Commands.Plans["uee-attack"], 1, 26,
        new MetricsFiles(Folder), saved: save => Save = save);

    public void Dispose() => Directory.Delete(Folder, true);
}

public class GameRecordTests(PlayedGameFixture game) : IClassFixture<PlayedGameFixture>
{
    private GameRecord Record => game.Played.Record;

    [Fact]
    public void A_replayed_save_leaves_the_metrics_the_game_did_seen_by_either_player()
    {
        foreach (var player in game.Save.Players.Keys)
        {
            var (rows, happenings) = (new List<MetricsRow>(), new List<MetricsHappening>());
            LowAgeRunner.SaveReplay.ReplayInSteps(RealContent.Blueprint, Save.FromJson(game.Save.ToJson()), player, [0, int.MaxValue], (stop, replayed) =>
            {
                if (stop > 0)
                    return;
                replayed.Metrics.Published += rows.Add;
                replayed.Metrics.HappeningsPublished += happenings.AddRange;
            });

            foreach (var row in rows)
                (row.Map, row.DataHash, row.PlayedAtUtc, row.IsAi) = ("TwisterSmall", game.Save.DataHash!, game.Save.SavedAtUtc, true);
            var files = new MetricsFiles(game.Folder);
            Assert.Equal(files.RowsOf(Record.Id).Select(JsonConvert.SerializeObject), rows.Select(JsonConvert.SerializeObject));
            Assert.Equal(files.HappeningsOf(Record.Id).Select(JsonConvert.SerializeObject), happenings.Select(JsonConvert.SerializeObject));
        }
    }

    [Fact]
    public void The_metrics_tell_the_whole_game()
    {
        Assert.Equal(26, Record.LastTurn);
        Assert.Equal(["faction-revelators", "faction-uee"], new[] { 0, 1 }.Select(side => Record.About(side).FactionId));
        foreach (var side in new[] { 0, 1 })
            Assert.Equal(RealContent.Blueprint.Factions.Single(faction => faction.Id.ToString() == Record.About(side).FactionId).GetStartingSetup(null).Entities
                    .Select(id => id.ToString()).Order(StringComparer.Ordinal),
                Record.Of(side, MetricsHappeningKind.Placed).Where(each => each.Turn == 0).Select(each => each.Id).Order(StringComparer.Ordinal));
        // The Leader, whom nobody sells, counts as much as others like him
        Assert.InRange(Record.At(0, 1).ArmyScraps, 15, 30);
        Assert.Equal(14 + 10, Record.At(1, 1).ArmyScraps);
        // An upgraded core isn't a lost one
        Assert.Contains(Record.Of(1, MetricsHappeningKind.Upgraded), each => each.Id == "ability-battery-core-fusion-core-upgrade");
        Assert.DoesNotContain(Record.Of(1, MetricsHappeningKind.Lost), each => each.Id == "structure-battery-core");
        foreach (var side in new[] { 0, 1 })
            Assert.Equal(Enumerable.Range(1, Record.LastTurn).Select(turn => Record.At(side, turn))
                    .Sum(row => row.FinalMeleeDamageDone + row.FinalRangedDamageDone + row.FinalPureDamageDone),
                Record.Of(side, MetricsHappeningKind.Hit).Sum(each => each.Amount));
    }

    [Theory]
    [InlineData(MetricsHappeningKind.Defeated, false)]
    [InlineData(MetricsHappeningKind.Resigned, true)]
    public void Who_lost_or_gave_up_lost_the_game(MetricsHappeningKind kind, bool isResigned)
    {
        Assert.Null(Record.Winner);
        var files = new MetricsFiles(game.Folder);
        var rows = files.RowsOf(Record.Id);

        var ended = GameRecord.Of(Record.Id, rows, [..files.HappeningsOf(Record.Id),
            new MetricsHappening { PlayerStableId = Record.About(0).PlayerStableId, Turn = Record.LastTurn, Kind = kind }])!;

        Assert.Equal((1, isResigned), (ended.Winner, ended.IsResigned));
    }

    [Fact]
    public void Fights_are_blows_near_each_other_without_a_long_break_and_cost_what_was_lost_in_them()
    {
        Assert.NotEmpty(Record.Fights);
        Assert.All(Record.Fights, fight =>
        {
            Assert.True(fight.From <= fight.To);
            Assert.NotEmpty(fight.First);
            Assert.NotEmpty(fight.Second);
        });
        Assert.True(Record.Fights.Sum(fight => fight.LostFirst) <= Record.Of(0, MetricsHappeningKind.Lost).Sum(each => each.Amount));
    }

    [Fact]
    public void A_swing_is_when_the_lead_goes_over_clearly()
    {
        Assert.Equal([3, 5], GameRecord.SwingsOf([0.25, 0.05, -0.5, 0, 0.3]));
        Assert.Empty(GameRecord.SwingsOf([0.05, -0.05, 0.05]));
    }

    [Fact]
    public void Metrics_that_dont_tell_a_whole_game_are_no_record()
    {
        var files = new MetricsFiles(game.Folder);
        var (rows, happenings) = (files.RowsOf(Record.Id), files.HappeningsOf(Record.Id));

        Assert.NotNull(GameRecord.Of(Record.Id, rows, happenings));
        Assert.Null(GameRecord.Of(Record.Id, rows, []));
        Assert.Null(GameRecord.Of(Record.Id, rows.Where(row => row.PlayerStableId == 0).ToList(), happenings));
        Assert.Null(GameRecord.Of(Record.Id, rows.Where(row => row.Turn != 7).ToList(), happenings));
    }

    [Fact]
    public void A_plan_read_from_a_game_buys_what_was_bought_and_can_be_played()
    {
        foreach (var (side, name) in new[] { (0, "revelators-attack"), (1, "uee-attack") })
        {
            var plan = Commands.Plans[name];
            var read = PlanReader.Of(Record, side, "read", RealContent.Blueprint);
            var structures = Record.Of(side, MetricsHappeningKind.Placed).Where(each => GameRecord.IsStructure(each.Id)).ToList();

            Assert.Equal(plan.Faction, read.Faction);
            // As many in the end as were placed, with the one of the start
            foreach (var bought in structures.Where(each => each.Turn > 0).Select(each => each.Id).Distinct())
                Assert.Contains($"{bought} {structures.Count(each => each.Id == bought)}", read.Steps);
            Assert.Equal(plan.Steps[0].Split(' ')[0], read.Steps[0].Split(' ')[0]);
            Assert.All(read.Army, id => Assert.Contains(id, plan.Army));
            Assert.Equal(read.Steps, Plan.Read(PlanReader.ToJson(read)).Steps);
        }
    }

    [Fact]
    public void The_dashboard_holds_the_games_and_says_how_many_it_left_out()
    {
        var template = File.ReadAllText(Path.Combine(RealContent.RepositoryRoot(), "runner", "LowAgeBalance", "dashboard.html"));

        var page = Dashboard.Of(template, [Record], RealContent.Blueprint, leftOut: 3);

        Assert.DoesNotContain("/*DATA*/", page);
        Assert.Contains("\"map\":\"TwisterSmall\"", page);
        Assert.Contains("\"faction\":\"Revelators\"", page);
        Assert.Contains("\"Military Base\":", page);
        Assert.Contains("\"leftOut\":3", page);
    }

    [Fact]
    public void An_old_save_of_a_person_leaves_metrics_too_with_doubts()
    {
        var save = Save.FromJson(File.ReadAllText(Path.Combine(RealContent.RepositoryRoot(), "tests", "save-replay", "saves", "human-vs-ai-uee-game-end.save")));
        var files = new MetricsFiles(game.Folder);

        var doubts = SaveMetrics.Write(save, new ContentHistory(RealContent.RepositoryRoot()), files);

        Assert.NotEmpty(doubts);
        var record = GameRecord.Read(files, save.GameId);
        Assert.NotNull(record);
        Assert.True(record.LastTurn > 30);
        Assert.Contains(record.Of(0, MetricsHappeningKind.Placed), each => each.Id == "structure-hut");
    }
}
