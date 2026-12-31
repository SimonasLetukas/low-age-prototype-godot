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
        PlayedGame Play() => Commands.GamesOn("TwisterSmall").Play(Commands.Plans["revelators-attack"], Commands.Plans["uee-grow"], 1, 14);

        var played = Play();

        Assert.Equal(14, played.Turns.Count);
        var (first, second) = played.Turns[^1];
        foreach (var side in new[] { first, second })
        {
            Assert.True(side.Structures.Values.Sum() >= 4, "it built");
            Assert.True(side.Income["scraps"] >= 10, "it gains more than at the start (3)");
        }

        Assert.True(first.Army > played.Turns[0].First.Army, "somebody was trained");
        var again = Play();
        Assert.Equal(played.Turns.Select(turn => (turn.First.Army, turn.Second.Army, turn.First.Scraps, turn.Second.Scraps)),
            again.Turns.Select(turn => (turn.First.Army, turn.Second.Army, turn.First.Scraps, turn.Second.Scraps)));
        Assert.Equal(played.Commands, again.Commands);
    }

    [Fact]
    public void The_lead_is_who_has_more_and_a_swing_is_when_it_goes_over_clearly()
    {
        static Standings Side(float army, int scraps) => new(army, new Dictionary<string, int> { ["scraps"] = scraps }, new Dictionary<string, int>(),
            new Dictionary<string, int>(), 0);
        var plan = Commands.Plans["uee-grow"];
        var game = new PlayedGame(plan, plan, 1, null, 5,
            [(Side(30, 10), Side(10, 10)), (Side(21, 10), Side(20, 10)), (Side(10, 5), Side(30, 15)), (Side(20, 10), Side(20, 10)), (Side(40, 10), Side(10, 10))], 0, "");

        Assert.Equal(0.25, game.LeadAt(1), 3);
        Assert.Equal(-0.5, game.LeadAt(3), 3);
        Assert.Equal([3, 5], game.Swings);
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
        var knowledge = new Knowledge(peer, new Dictionary<string, int> { ["marksman"] = 10 });

        knowledge.Look();

        Assert.Empty(knowledge.Foes);
        Assert.NotEmpty(knowledge.Own);
        Assert.True(Side.Gap(knowledge.EnemyStart, new Area(43, 43, 1, 1)) <= 1, "across from the own start");
    }
}
