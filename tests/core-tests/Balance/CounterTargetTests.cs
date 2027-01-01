using LowAgeBalance;
using LowAgeTests.Core;

namespace LowAgeCoreTests.Balance;

public class CounterTargetTests
{
    private const string Head = """
        | Unit | Counters, Red | Countered by, Red | Counters, Blue | Countered by, Blue | Attributes | Attack bonus | Notes |
        |---|---|---|---|---|---|---|---|

        """;

    private static readonly IReadOnlyDictionary<string, string> Factions = new Dictionary<string, string>
    {
        ["King"] = "Red", ["Ox"] = "Red", ["Hen"] = "Red", ["Dog"] = "Blue", ["Cat"] = "Blue", ["Mouse"] = "Blue", ["Ghost"] = "Blue"
    };

    private static CounterTarget Target(params string[] rows) => new(Head + string.Join("\n", rows), Factions);

    private static TargetPair Of(CounterTarget target, string first, string second)
        => target.Pairs.Single(pair => pair.First == first && pair.Second == second);

    [Fact]
    public void All_means_everyone_of_the_faction_but_those_a_row_names()
    {
        var target = Target(
            "| King | | Ox | *all* | Cat | Celestial | Light | Single |",
            "| Ox | King | | | | Giant, Light | | |",
            "| Dog | | King | | | Light | | |",
            "| Cat | King | | | | Light | Celestial | |");

        Assert.Equal(new TargetPair("King", "Dog", 1), Of(target, "King", "Dog"));
        Assert.Equal(new TargetPair("King", "Cat", -1), Of(target, "King", "Cat"));
        Assert.Equal(new TargetPair("King", "Ox", -1), Of(target, "King", "Ox"));
        Assert.Equal(new TargetPair("Ox", "Dog", 0), Of(target, "Ox", "Dog"));
        Assert.Equal(["Giant", "Light"], target.Units.Single(unit => unit.Name == "Ox").Attributes);
        Assert.Equal(["King"], target.Units.Where(unit => unit.IsSingle).Select(unit => unit.Name));
        Assert.Equal(4 * 3 / 2, target.Pairs.Count);
    }

    [Fact]
    public void Nobody_says_who_wins_between_two_that_are_both_countered_by_all()
    {
        var target = Target(
            "| Hen | | | | *all* | Light | | |",
            "| Mouse | | *all* | | | Light | | |",
            "| Dog | Hen | | | | Light | | |");

        Assert.Null(Of(target, "Hen", "Mouse").Result);
        Assert.Equal(-1, Of(target, "Hen", "Dog").Result);
    }

    [Fact]
    public void A_counter_keeps_the_condition_behind_it()
    {
        var target = Target(
            "| Ox | | | Dog (alone), Cat | | Giant | | |",
            "| Dog | | Ox | | | Light | | |",
            "| Cat | | Ox (in numbers, with Claws) | | | Light | | |");

        Assert.Equal(new TargetPair("Ox", "Dog", 1, "alone"), Of(target, "Ox", "Dog"));
        Assert.Equal(new TargetPair("Ox", "Cat", 1, "in numbers, with Claws"), Of(target, "Ox", "Cat"));
    }

    [Theory]
    [InlineData("| Ox | | | Dog | | Giant | | |", "| Dog | Ox | | | | Light | | |")] // each says that it wins
    [InlineData("| Ox | | | Dog | | Giant | | |", "| Dog | | | | | Light | | |")] // one is silent about it
    [InlineData("| Ox | | | Dog | | Giant | | |", "| Dog | *all* | | | | Light | | |")] // the other's "all" says the opposite
    [InlineData("| Ox | | | Cat | | Giant | | |", "| Dog | | | | | Light | | |")] // no row of that name
    [InlineData("| Cow | | | | | Giant | | |", "| Dog | | | | | Light | | |")] // no unit of that name
    public void Rows_that_contradict_each_other_or_name_nobody_are_refused(string one, string other)
        => Assert.Throws<InvalidOperationException>(() => Target(one, other));

    [Fact]
    public void A_column_for_a_faction_nobody_is_of_is_refused()
        => Assert.Throws<InvalidOperationException>(() => new CounterTarget(Head.Replace("Blue", "Green")
            + "| Ox | | | | | Giant | | |\n| Dog | | | | | Light | | |", Factions));

    [Fact]
    public void A_proposed_change_is_read_as_pairs_whoever_it_names_first()
    {
        var target = new CounterTarget(Head + """
            | King | | | | | Celestial | | |
            | Ox | | | | | Giant | | |
            | Dog | | | | | Light | | |

            | # | Unit | Against | Should be | Why |
            |---|---|---|---|---|
            | 1 | Dog | *all* Red | countered | It is small |
            | 1 | Ox | King | even | |
            | 2 | Dog | Ox | counters (in numbers) | They bite |
            """, Factions);

        Assert.Equal(["1", "1", "2"], target.Changes.Select(change => change.Number));
        Assert.Equal([new TargetPair("King", "Dog", 1), new TargetPair("Ox", "Dog", 1)], target.Changes[0].Pairs);
        Assert.Equal("It is small", target.Changes[0].Why);
        Assert.Equal([new TargetPair("King", "Ox", 0)], target.Changes[1].Pairs);
        Assert.Equal([new TargetPair("Ox", "Dog", -1, "in numbers")], target.Changes[2].Pairs);
    }

    private const string Ways = """

        | Unit | Beats | By | In the game |
        |---|---|---|---|

        """;

    private static readonly string[] OxBeatsBoth =
    [
        "| Ox | | | Dog, Cat | | Giant | | |", "| Dog | | Ox | | | Light | | |", "| Cat | | Ox | | | Light | | |"
    ];

    [Fact]
    public void How_a_counter_works_is_said_for_the_two_or_for_whoever_beats_the_one()
    {
        var target = new CounterTarget(Head + string.Join("\n", OxBeatsBoth) + "\n" + Ways + """
            | Ox | Dog | Bonus, Long Horns | Keeps it away |
            | *all* | Cat | Health | It is soft |
            """, Factions);

        Assert.Equal(2, target.Reasons.Count);
        var dog = target.Reasons.Single(reason => reason is { Winner: "Ox", Loser: "Dog" });
        Assert.Equal(["Bonus", "Long Horns"], dog.By);
        Assert.Equal("Keeps it away", dog.InTheGame);
        Assert.Equal("It is soft", target.Reasons.Single(reason => reason is { Winner: "Ox", Loser: "Cat" }).InTheGame);
    }

    [Fact]
    public void How_somebody_wins_who_doesnt_is_refused()
        => Assert.Throws<InvalidOperationException>(() => new CounterTarget(Head + string.Join("\n", OxBeatsBoth) + "\n" + Ways
            + "| Dog | Cat | Bonus | It barks |", Factions));

    [Fact]
    public void An_army_without_an_answer_that_is_fine_says_why()
    {
        var gap = Assert.Single(new CounterTarget(Head + string.Join("\n", OxBeatsBoth) + """


            | Army | No answer from | Why it is fine |
            |---|---|---|
            | Dog, Cat | Red | Nobody has both |
            """, Factions).AcceptedGaps);

        Assert.Equal(["Dog", "Cat"], gap.Army);
        Assert.Equal(("Red", "Nobody has both"), (gap.From, gap.Why));
    }

    private static string Markdown => File.ReadAllText(Path.ChangeExtension(Commands.TargetPage, "md")).ReplaceLineEndings("\n");

    [Fact]
    public void The_designers_target_knows_every_fighter_and_trait_there_is()
    {
        var content = RealContent.Blueprint;
        var target = new CounterTarget(Markdown, content.Entities.Units.ToDictionary(unit => unit.DisplayName,
            unit => content.Factions.Single(faction => faction.Id.Equals(unit.OriginalFaction)).DisplayName));

        var fighters = content.Entities.Units.Where(unit => unit.Statistics.OfType<Data.AttackStat>().Any()).Select(unit => unit.DisplayName);
        Assert.All(fighters, name => Assert.Contains(target.Units, unit => unit.Name == name || unit.Notes.Contains(name)));
        var traits = content.Entities.Units.Cast<Data.Actor>().Concat(content.Entities.Structures)
            .SelectMany(actor => actor.ActorAttributes).Select(trait => trait.ToString()!.Split('.')[^1]).ToHashSet();
        Assert.All(target.Units.SelectMany(unit => unit.Attributes.Append(unit.AttackBonus)).Where(trait => trait != ""), trait => Assert.Contains(trait, traits));

        Assert.All(target.Pairs.Where(pair => pair.Result is 1 or -1), pair => Assert.Contains(target.Reasons, reason => pair.Result == 1
            ? reason.Winner == pair.First && reason.Loser == pair.Second : reason.Winner == pair.Second && reason.Loser == pair.First));
        string[] levers = ["Bonus", "Armour", "Health", "Range", "Movement", "Initiative", "Price", "Open", ..content.Abilities.Select(ability => ability.DisplayName)];
        Assert.All(target.Reasons.SelectMany(reason => reason.By), by => Assert.Contains(by, levers));
    }

    [Fact]
    public void The_page_over_the_target_is_up_to_date()
        => Assert.True(File.ReadAllText(Commands.TargetPage).ReplaceLineEndings("\n") == Commands.TargetPageOf(Markdown).ReplaceLineEndings("\n"),
            "Make it anew: dotnet run -c Release --project runner/LowAgeBalance -- target");
}
