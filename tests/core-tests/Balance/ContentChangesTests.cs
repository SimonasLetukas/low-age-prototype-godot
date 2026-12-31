using LowAgeBalance;

namespace LowAgeCoreTests.Balance;

public class ContentChangesTests
{
    private const string Units = """
        {"entities": {"units": [
          {"id": "unit-red-ox", "displayName": "Red Ox", "size": 2, "description": "An ox.", "attributes": ["Trait.Light", "Trait.Giant"],
           "statistics": [{"$type": "Stat", "type": "Kind.Health", "maxAmount": 40}, {"$type": "Stat", "type": "Kind.Movement", "maxAmount": 9}]},
          {"id": "unit-hen", "displayName": "Hen", "size": 1}
        ]},
        "abilities": [{"id": "ability-farm-breed", "canBeCancelled": true, "selection": [
          {"name": "unit-red-ox", "cost": [{"resource": "resource-corn", "amount": 14}, {"resource": "resource-gold", "amount": 1}]},
          {"name": "unit-hen", "cost": [{"resource": "resource-corn", "amount": 3}]}]}]}
        """;

    [Theory]
    [InlineData("\"amount\": 14", "\"amount\": 16", "**Farm Breed** (ability): Red Ox, Corn 16, before 14")]
    [InlineData("\"maxAmount\": 9", "\"maxAmount\": 8", "**Red Ox** (unit): Movement 8, before 9")]
    [InlineData("\"size\": 2", "\"size\": 3", "**Red Ox** (unit): size 3, before 2")]
    [InlineData("\"canBeCancelled\": true", "\"canBeCancelled\": false", "**Farm Breed** (ability): can be cancelled no, before yes")]
    [InlineData("\"Trait.Light\", ", "\"Trait.Heavy\", ", "**Red Ox** (unit): attributes added Heavy; removed Light")]
    [InlineData("\"Trait.Light\", \"Trait.Giant\"", "\"Trait.Giant\", \"Trait.Light\"", "**Red Ox** (unit): attributes in another order")]
    [InlineData("An ox.", "An ox that says far more about itself than anybody would ever want to read.", "**Red Ox** (unit): description reworded")]
    [InlineData("\"size\": 1", "\"size\": 1, \"speed\": 4", "**Hen** (unit): speed 4 (new)")]
    [InlineData(", {\"resource\": \"resource-gold\", \"amount\": 1}", "", "**Farm Breed** (ability): Red Ox, Gold removed")]
    [InlineData("\"id\": \"unit-hen\"", "\"id\": \"unit-duck\"", "**Hen** (unit): new", "**Hen** (unit): removed")]
    public void A_change_is_told_by_the_names_of_what_changed(string before, string after, params string[] expected)
    {
        Assert.Contains(before, Units);

        Assert.Equal(expected, ContentChanges.Between(Units, Units.Replace(before, after)));
    }

    [Fact]
    public void Several_changes_in_one_list_are_told_apart()
    {
        var after = Units.Replace("\"maxAmount\": 40", "\"maxAmount\": 41").Replace("\"maxAmount\": 9", "\"maxAmount\": 10");

        Assert.Equal(["**Red Ox** (unit): Health 41, before 40", "**Red Ox** (unit): Movement 10, before 9"],
            ContentChanges.Between(Units, after));
    }

    [Fact]
    public void The_same_change_of_many_definitions_is_told_once()
    {
        string With(string field) => $$"""{"tiles": [{{string.Join(", ", Enumerable.Range(1, 9).Select(i => $"{{\"id\": \"tile-n{i}\", \"cost\": {i}{field}}}"))}}]}""";

        Assert.Equal(["**N1** (tile), **N2** (tile), **N3** (tile), **N4** (tile), **N5** (tile) and 4 more: is wet no (new)"],
            ContentChanges.Between(With(""), With(", \"isWet\": false")));
    }

    [Fact]
    public void The_same_content_has_no_changes()
    {
        Assert.Empty(ContentChanges.Between(Units, Units));
        Assert.Empty(ContentChanges.Between(Units, Units.Replace("\n", "")));
    }
}
