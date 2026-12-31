using LowAgeBalance;
using LowAgeCommon;
using LowAgeRunner;
using LowAgeTests.Core;

namespace LowAgeCoreTests.Balance;

public class WholeGamesTests
{
    [Fact]
    public void A_map_of_the_game_is_read_from_its_image()
    {
        var rows = Commands.MapOf("TwisterSmall").Split('\n');

        Assert.Equal(50, rows.Length);
        Assert.All(rows, row => Assert.Equal(50, row.Length));
        Assert.StartsWith("^^^^ccc^^^", rows[0]);
        Assert.Equal('*', rows[6][6]);
        Assert.Equal(2, rows.Sum(row => row.Count(tile => tile == '*')));
    }

    public static IEnumerable<object[]> PlanNames => Commands.Plans.Keys.Select(name => new object[] { name });

    [Theory]
    [MemberData(nameof(PlanNames))]
    public void A_plan_only_names_what_its_faction_can_have(string name)
    {
        var (plan, content) = (Commands.Plans[name], RealContent.Blueprint);
        var builds = content.Abilities.OfType<LowAgeData.Build>().ToList();
        var known = content.Entities.Units.Where(unit => unit.OriginalFaction.ToString() == plan.Faction).Select(unit => unit.Id.ToString())
            .Concat(content.Entities.Structures.Where(structure => structure.OriginalFaction.ToString() == plan.Faction).Select(structure => structure.Id.ToString()))
            .ToHashSet();
        var made = builds.SelectMany(build => build.Selection).Select(item => item.Name.ToString()).ToHashSet();
        var other = content.Abilities.Select(ability => ability.Id.ToString()).Concat(content.Researches.Select(research => research.Id.ToString())).ToHashSet();

        Assert.All(plan.Steps.Select(step => step.Split(' ')[0]).Where(id => id != "army" && other.Contains(id) is false).Concat(plan.Army), id =>
        {
            Assert.Contains(id, known);
            Assert.Contains(id, made);
        });
        Assert.All(plan.KeepsHome, id => Assert.Contains(id, known));
    }

    [Fact]
    public void A_game_between_plans_grows_both_sides_and_plays_the_same_again()
    {
        var folder = Directory.CreateTempSubdirectory("lowage-games");
        PlayedGame Play() => Commands.GamesOn("TwisterSmall").Play(Commands.Plans["revelators-attack"], Commands.Plans["uee-grow"], 1, 22,
            new LowAgeCore.MetricsFiles(folder.FullName));
        static IEnumerable<object> Told(PlayedGame game) => Enumerable.Range(1, game.Record.LastTurn).SelectMany(turn => new[] { 0, 1 }
            .Select(side => game.Record.At(side, turn)).Select(row => (object)(row.ArmyScraps, row.ResourcesScrapsGained, row.ResourcesScrapsUnspent, row.NumberOfUnits)));

        var played = Play();

        Assert.Equal(22, played.Record.LastTurn);
        foreach (var side in new[] { 0, 1 })
        {
            Assert.True(played.Record.At(side, 22).NumberOfStructures >= 4, "it built");
            Assert.True(played.Record.At(side, 22).ResourcesScrapsGained >= 10, "it gains more than at the start (3)");
        }

        Assert.True(played.Record.At(0, 22).ArmyScraps > played.Record.At(0, 1).ArmyScraps, "somebody was trained");
        var again = Play();
        Assert.Equal(Told(played), Told(again));
        Assert.Equal(played.Commands, again.Commands);
        folder.Delete(true);
    }

    [Fact]
    public void The_Revelators_open_with_huts_built_in_pairs_as_the_designer_does()
    {
        var folder = Directory.CreateTempSubdirectory("lowage-games");
        var record = Commands.GamesOn("TwisterSmall").Play(Commands.Plans["revelators-grow"], Commands.Plans["uee-turtle"], 1, 6,
            new LowAgeCore.MetricsFiles(folder.FullName)).Record;
        folder.Delete(true);

        Assert.Equal(["structure-hut", "structure-hut"], record.Of(0, LowAgeCore.MetricsHappeningKind.Placed).Where(each => each.Turn == 1).Select(each => each.Id));
        // Alone, a Slave needs six turns for one; the designer had 18 Scraps a turn in turn 5
        Assert.InRange(record.GainedAt(0, 6).ResourcesScrapsGained, 13, 40);
    }

    [Fact]
    public void The_same_games_are_compared_between_variants_of_the_content()
    {
        var folder = Directory.CreateTempSubdirectory("lowage-games");
        var experiment = Experiment.Read(Path.Combine(RealContent.RepositoryRoot(), "runner", "LowAgeBalance", "fights", "weapon-storage.json"));
        PlayedGame Play(Variant variant) => Commands.GamesOn("TwisterSmall", variant.Content).Play(Commands.Plans["revelators-attack"], Commands.Plans["uee-grow"], 1, 5,
            new LowAgeCore.MetricsFiles(folder.FullName));

        var today = Play(experiment.Variants[0]);
        var more = Play(experiment.Variants[1]);
        var report = GamesReport.Compare(experiment.Question, [("today", [today, today]), ("more", [more, more])], "how");
        folder.Delete(true);

        // Four of the starting weapons fill the room there is today
        Assert.Equal(0, today.Record.At(0, 2).ResourcesWeaponsSpaceRemaining);
        Assert.Equal(4, more.Record.At(0, 2).ResourcesWeaponsSpaceRemaining);
        Assert.Contains("| | today | more |", report);
        Assert.Matches(@"\| Turn 5: lead \| [+-]?0\.\d\d \| [+-]?0\.\d\d \([+-]?0\.\d\d ±0\.\d\d\) \|", report);
    }

    [Fact]
    public void Content_without_changes_stays_as_it_is_and_a_change_is_only_where_it_leads()
    {
        Assert.Same(RealContent.Json, ArenaContent.Changed(RealContent.Json, []));

        var changed = ArenaContent.Changed(RealContent.Json, [new ContentChange { Path = "$.entities.units[?(@.id=='unit-hawk')].size", Set = 2 }]);

        Assert.Equal(["**Hawk** (unit): size 2, before 1"], ContentChanges.Between(RealContent.Json, changed));
    }

    [Fact]
    public void An_ability_tells_on_whom_it_would_do_something_wherever_they_are()
    {
        var game = new ScenarioBuilder(RealContent.Blueprint).WithPlayers(CoreTestData.Revelators, CoreTestData.Uee).WithMap(StandardMaps.ThirtyByThirty)
            .WithOptions(new LowAgeCore.GameOptions(StartingSetup: LowAgeData.StartingSetupId.Everything)).Start().Peers[0].Game;
        LowAgeCore.Actor The(string id) => game.Entities.All.OfType<LowAgeCore.Actor>().First(actor => actor.Blueprint.Id.ToString() == id);
        var labour = The("unit-slave").Abilities.OfType<LowAgeCore.Target>().Single(ability => ability.Blueprint.Id.ToString() == "ability-slave-manual-labour");

        Assert.True(labour.ValidateEffectsOn(The("structure-hut")).IsValid);
        Assert.False(labour.ValidateEffectsOn(The("structure-smith")).IsValid);
        Assert.False(labour.ValidateEffectsOn(The("structure-battery-core")).IsValid);
    }

    [Fact]
    public void Walking_goes_around_mountains_and_through_marsh_at_its_cost()
    {
        // The upper left corner matters; the starting entities stand at the far end, past the mountains
        var rows = new[] { "...^...^", "...^...^", "...~...^", "...^...^", "^^^^^^^^" }.Select(row => row.PadRight(40, '.'))
            .Concat(Enumerable.Repeat(new string('.', 40), 24)).ToList();
        rows[20] = $"{new string('.', 20)}0{new string('.', 19)}";
        rows[27] = $"{new string('.', 38)}1.";
        var walk = new Walk(new ScenarioBuilder(RealContent.Blueprint).WithPlayers(CoreTestData.Revelators, CoreTestData.Uee)
            .WithMap(string.Join("\n", rows)).Start().Peers[0].Game);

        var goal = new Area(5, 0, 1, 1);
        Assert.Equal(0, walk.Distance(new Vector2Int(4, 1), goal));
        // Through the gap: a step, the marsh's two, and next to the goal
        Assert.Equal(1 + 2 + 1, walk.Distance(new Vector2Int(1, 2), new Area(5, 2, 1, 1)), 3);
        // Down to it and up again, no corners cut
        Assert.Equal(2 + 1 + 2 + 1, walk.Distance(new Vector2Int(2, 0), new Area(4, 0, 1, 1)), 3);
        Assert.Equal(float.PositiveInfinity, walk.Distance(new Vector2Int(1, 1), goal, size: 2));
        Assert.Equal(float.PositiveInfinity, walk.Distance(new Vector2Int(1, 1), new Area(20, 10, 1, 1)));
    }

    [Fact]
    public void A_player_knows_of_the_enemy_only_what_they_saw()
    {
        var session = new ScenarioBuilder(RealContent.Blueprint).WithPlayers(CoreTestData.Revelators,
            CoreTestData.Uee).WithMap(Commands.MapOf("TwisterSmall")).Start();
        var peer = session.Peers[0];
        var knowledge = new Knowledge(peer, new LowAgeCore.ScrapsWorth(RealContent.Blueprint));

        knowledge.Look();

        Assert.Empty(knowledge.Foes);
        Assert.NotEmpty(knowledge.Own);
        Assert.True(Side.Gap(knowledge.EnemyStart, new Area(43, 43, 1, 1)) <= 1, "across from the own start");
    }
}
