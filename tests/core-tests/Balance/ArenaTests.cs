using FluentAssertions;
using LowAgeBalance;
using LowAgeCommon;
using LowAgeRunner;
using LowAgeTests.Core;
using LowAgeTests.Runner;
using static LowAgeTests.Runner.GameplayTestBlueprint;

namespace LowAgeTests.Balance;

/// <summary>
/// The arena measures what it says: the armies stand where told, the content is changed where told, a fight can be fought
/// again, its player finds an order that is plainly the best, and the worths explain the values they are fitted to.
/// </summary>
public class ArenaTests
{
    private static Experiment Simple(params ContentChange[] content) => new()
        { Content = [new ContentChange { Path = "$.entities.units[*].abilities", Without = ["ability-shared-revelators-population-cost"] }, ..content] };

    private static readonly Variant Today = new() { Name = "today" };

    private static Fight Quickdraws(int first, int second) => new()
    {
        First = new Dictionary<string, int> { ["quickdraw"] = first },
        Second = new Dictionary<string, int> { ["quickdraw"] = second },
        Distance = 8
    };

    private static Outcome FightSimply(Experiment experiment, Fight fight, int seed) => new Arena(experiment, RealContent.Json)
        .Fight(fight, Today, seed, side => new SimpleFighter(new Random(seed + side), Manner.Charging));

    [Fact]
    public void StartingEntities_ShouldStandWhereTheirPlayerIsToldTo_TheNextOnesAsNearAsTheyFit()
    {
        var player = CoreTestData.Revelators;
        var session = Scenario([Fighter, Fighter, Fighter]).WithMap("""
            000.....
            000.....
            ........
            ........
            .....111
            .....111
            """).WithStartingPositions(player, [new Vector2Int(4, 2), new Vector2Int(1, 4)]).Start();

        foreach (var peer in session.Peers)
        {
            var positions = peer.Game.Entities.All.OfType<LowAgeCore.Unit>().Where(unit => unit.Player.Equals(player))
                .Select(unit => unit.PrimaryPosition).ToList();
            positions.Should().HaveCount(3).And.Contain(new Vector2Int(4, 2)).And.Contain(new Vector2Int(1, 4));
            positions.Should().OnlyContain(at => Math.Abs(at.X - 4) <= 1 && Math.Abs(at.Y - 2) <= 1 || at.Equals(new Vector2Int(1, 4)));
        }
    }

    [Fact]
    public void AContentChange_ShouldChangeEveryPlaceItLeadsTo_AndSayWhenThereIsNone()
    {
        const string health = "$.entities.units[*].statistics[?(@.combatType=='StatType.Health')].maxAmount";
        var before = RealContent.Blueprint.Entities.Units.ToDictionary(unit => unit.Id.ToString(), HealthOf);

        var after = ArenaContent.Of(RealContent.Json, [new ContentChange { Path = health, Add = 2 }],
            new Dictionary<FactionId, IReadOnlyList<string>>()).Entities.Units.ToDictionary(unit => unit.Id.ToString(), HealthOf);

        after.Should().HaveSameCount(before);
        after.Should().OnlyContain(unit => unit.Value == before[unit.Key] + 2);

        var nowhere = () => ArenaContent.Of(RealContent.Json, [new ContentChange { Path = "$.entities.nothing", Set = 1 }],
            new Dictionary<FactionId, IReadOnlyList<string>>());
        nowhere.Should().Throw<ArgumentException>().WithMessage("*$.entities.nothing*");
        return;

        static int HealthOf(LowAgeData.Unit unit) => unit.Statistics
            .OfType<LowAgeData.CombatStat>().Single(stat => stat.CombatType.Equals(StatType.Health)).MaxAmount;
    }

    public static IEnumerable<object[]> Files()
        => Directory.GetFiles(Path.Combine(RealContent.RepositoryRoot(), "runner", "LowAgeBalance", "fights"), "*.json")
            .Select(path => new object[] { Path.GetFileName(path) });

    [Theory]
    [MemberData(nameof(Files))]
    public void EveryExperiment_ShouldFitTheContent(string file)
    {
        var experiment = Experiment.Read(Path.Combine(RealContent.RepositoryRoot(), "runner", "LowAgeBalance", "fights", file));

        foreach (var variant in experiment.Variants)
            ArenaContent.Of(RealContent.Json, [..experiment.Content, ..variant.Content],
                new Dictionary<FactionId, IReadOnlyList<string>>()).Should().NotBeNull();
        var units = RealContent.Blueprint.Entities.Units.Select(unit => unit.Id.ToString()).ToHashSet();
        experiment.Fights.SelectMany(fight => fight.First.Keys.Concat(fight.Second.Keys))
            .Concat((experiment.Pairs?.First ?? []).Concat(experiment.Pairs?.Second ?? []).SelectMany(army => army.Keys))
            .Select(unit => $"unit-{unit}").Should().BeSubsetOf(units);
        var abilities = RealContent.Blueprint.Abilities.Select(ability => ability.Id.ToString()).ToHashSet();
        experiment.Fights.Select(fight => fight.Solved?.Uses).OfType<string>().Should().BeSubsetOf(abilities);
    }

    [Fact]
    public void AnExperiment_ShouldHaveWhatItsFileSays_AndWhatTheOneItExtendsDoes()
    {
        var folder = Directory.CreateTempSubdirectory("arena-");
        File.WriteAllText(Path.Combine(folder.FullName, "base.json"),
            """{ "content": [ { "path": "$.a", "without": [ "x" ] } ], "turns": 5, "times": 3 }""");
        File.WriteAllText(Path.Combine(folder.FullName, "one.json"), """
            {
              "extends": "base.json", "times": 7, "thoroughness": { "turns": 2 },
              "variants": [ { "name": "today" }, { "name": "other", "content": [ { "path": "$.b", "set": 1 } ] } ],
              "fights": [ { "first": { "a": 2 }, "second": { "b": 1 }, "secondPlays": "careful" } ]
            }
            """);

        var experiment = Experiment.Read(Path.Combine(folder.FullName, "one.json"));

        folder.Delete(true);
        experiment.Variants.Select(variant => variant.Name).Should().Equal("today", "other");
        experiment.Variants[1].Content.Should().ContainSingle().Which.Path.Should().Be("$.b");
        experiment.Content.Should().ContainSingle().Which.Without.Should().Equal("x");
        (experiment.Turns, experiment.Times).Should().Be((5, 7));
        experiment.Fights.Should().ContainSingle().Which.SecondPlays.Should().Be("careful");
        experiment.Thoroughness.Should().Be(new Thoroughness { Turns = 2 }, "what a file leaves out stays as it is by default");
    }

    [Fact]
    public void AFight_ShouldBeTheSameAgain_AndTheLargerArmyShouldWinIt()
    {
        var one = FightSimply(Simple(), Quickdraws(1, 3), 5);
        var again = FightSimply(Simple(), Quickdraws(1, 3), 5);

        again.Should().BeEquivalentTo(one, how => how.Including(outcome => outcome.Value)
            .Including(outcome => outcome.Turns).Including(outcome => outcome.Lost));
        one.IsDecided.Should().BeTrue();
        one.Value.Should().BeInRange(-1, -0.3);
        one.Lost.First.Should().Be(ArenaContent.Scraps(RealContent.Json)["quickdraw"]);
        one.Lost.Second.Should().BeLessThan(one.Lost.First * 3);
    }

    [Fact]
    public void AVariant_ShouldChangeTheFight()
    {
        var rooted = new Variant
        {
            Name = "rooted",
            Content = [new ContentChange { Path = "$.entities.units[*].statistics[?(@.combatType=='StatType.Movement')].maxAmount", Set = 0 }]
        };

        Value(Today).Should().NotBe(0);
        Value(rooted).Should().Be(0, "they start out of each other's range");
        return;

        double Value(Variant variant) => new Arena(Simple(), RealContent.Json)
            .Fight(Quickdraws(1, 1) with { Distance = 12 }, variant, 5, side => new SimpleFighter(new Random(side), Manner.Charging)).Value;
    }

    [Fact]
    public void ATryingFighter_ShouldTakeTheKill_AndSayWhatItGained()
    {
        // Beside each other: whoever strikes first kills, and doing nothing is death
        var fragile = new ContentChange
        {
            Path = "$.entities.units[*].statistics[?(@.combatType=='StatType.Health')].maxAmount", Set = 1
        };
        var fight = new Fight
        {
            First = new Dictionary<string, int> { ["camou"] = 1 }, Second = new Dictionary<string, int> { ["slave"] = 1 },
            Distance = 2
        };
        var outcome = new Arena(Simple(fragile), RealContent.Json).Fight(fight, Today, 2, side => side == 0
            ? new TryingFighter(new Random(1), new Thoroughness { Turns = 2 })
            : new SimpleFighter(new Random(2), Manner.Charging));

        outcome.Value.Should().Be(1);
        outcome.Choices.Should().Contain(choice => choice.Gain > 0.5f);
    }

    [Fact]
    public void Worths_ShouldExplainTheValuesTheyAreFittedTo()
    {
        var worths = new Dictionary<string, double> { ["a"] = 1, ["b"] = 2, ["c"] = 4 };
        var random = new Random(3);
        var results = Enumerable.Range(0, 60).Select(_ =>
        {
            var (first, second) = (Army(), Army());
            var lead = Math.Log(first.Sum(unit => unit.Value * worths[unit.Key]) / second.Sum(unit => unit.Value * worths[unit.Key]));
            return (new Fight { First = first, Second = second }, Math.Tanh(1.5 * lead));
        }).ToList();

        var fitted = Worth.Fit(results);

        (fitted.Of("b") / fitted.Of("a")).Should().BeApproximately(2, 0.2);
        (fitted.Of("c") / fitted.Of("a")).Should().BeApproximately(4, 0.4);
        return;

        Dictionary<string, int> Army() => worths.Keys.Where(_ => random.Next(3) > 0).DefaultIfEmpty("a")
            .ToDictionary(unit => unit, _ => random.Next(1, 4));
    }
}
