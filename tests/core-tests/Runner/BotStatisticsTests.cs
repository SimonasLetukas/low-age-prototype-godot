using FluentAssertions;
using LowAgeRunner;
using LowAgeTests.Core;
using static LowAgeTests.Runner.GameplayTestBlueprint;

namespace LowAgeTests.Runner;

/// <summary>The statistical signals of bot games (<see cref="BotStatistics"/>), from games the bots played.</summary>
public class BotStatisticsTests
{
    [Fact]
    public void Signals_ShouldCountWhatTheBotsDid_AgainstWhatTheContentOffers()
    {
        var content = Content([Leader, Fighter, Builder]);
        var statistics = new BotStatistics();
        for (var seed = 1; seed <= 2; seed++)
        {
            var game = new BotGame(Scenario([Leader, Fighter, Builder]).WithSeed(seed).WithMap("""
                000.....
                000.....
                ........
                ........
                .....111
                .....111
                """).Start(), seed);
            game.PlayAndCheck(4, content, new BotReport("test", ""), "group 0", "in order", "default",
                statistics: statistics);
        }

        var markdown = statistics.ToMarkdown(content, [CoreTestData.Revelators.Faction, CoreTestData.Uee.Faction]);

        markdown.Should().Contain("**Game length:** 2 games")
            .And.Contain($"| {CoreTestData.Revelators.Faction} | 2 |")
            .And.Contain($"| {CoreTestData.Uee.Faction} | 2 |")
            .And.Contain("**Abilities never accepted**")
            .And.Contain("**Entities never built**")
            .And.Contain("**Refusal reasons that dominate**");
        markdown.Split('\n').Single(line => line.StartsWith("**Entities never in play**")).Should()
            .NotContain(Fighter.ToString(), "the players start with one");
    }
}
