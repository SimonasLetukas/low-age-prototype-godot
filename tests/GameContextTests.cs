using FluentAssertions;
using LowAgeCommon;
using Moq;

namespace LowAgeTests;

public class GameContextTests
{
    private static GameContext CreateServerStyleContext() => new()
    {
        Session = Mock.Of<IGameSession>(s => s.MapSize == new Vector2Int(10, 12)),
        TurnFlow = NoTurns(),
        Resources = Mock.Of<IResourceService>(),
        Research = Mock.Of<IResearchService>()
    };

    private static TurnFlow<LowAgeCore.Actor> NoTurns() => new(() => [], () => [], () => 0);

    [Fact]
    public void ClientOnlyServices_ShouldThrowWithClearMessage_WhenNotProvided()
    {
        var context = CreateServerStyleContext();

        var accessMap = () => context.Map;
        var accessEntities = () => context.Entities;
        var accessTurns = () => context.Turns;

        accessMap.Should().Throw<InvalidOperationException>().WithMessage("*Map is only available in a client game*");
        accessEntities.Should().Throw<InvalidOperationException>().WithMessage("*Entities*");
        accessTurns.Should().Throw<InvalidOperationException>().WithMessage("*Turns*");
    }

    [Fact]
    public void Services_ShouldBeReplaceableWithFakes_WhenTestingRulesWithoutGodot()
    {
        var turns = Mock.Of<ITurnQueries>(t => t.CurrentPhase == TurnPhase.Action);
        var context = new GameContext
        {
            Session = Mock.Of<IGameSession>(s => s.MapSize == new Vector2Int(10, 12)),
            TurnFlow = NoTurns(),
            Resources = Mock.Of<IResourceService>(r => r.StringifyResources(It.IsAny<IList<Payment>>()) == "1 Scraps"),
            Research = Mock.Of<IResearchService>(),
            Turns = turns
        };

        context.Session.MapSize.Should().Be(new Vector2Int(10, 12));
        context.Turns.CurrentPhase.Should().Be(TurnPhase.Action);
        context.Resources.StringifyResources([new Payment(ResourceId.Scraps, 1)]).Should().Be("1 Scraps");
    }

    [Fact]
    public void TrackedEntitiesByPassiveAbility_ShouldBeTheCoreGames_SoEachGameHasItsOwn()
    {
        var game = new LowAgeCore.Game(Core.CoreTestData.Blueprint, [Core.CoreTestData.Uee], Core.CoreTestData.Uee);
        var context = new GameContext
        {
            Session = game,
            Game = game,
            TurnFlow = game.Turns,
            Resources = game.Resources,
            Research = game.Research
        };

        context.TrackedEntitiesByPassiveAbility.Should().BeSameAs(game.TrackedEntitiesByPassive);
        game.TrackedEntitiesByPassive.Should().NotBeSameAs(
            new LowAgeCore.Game(Core.CoreTestData.Blueprint, [Core.CoreTestData.Uee], Core.CoreTestData.Uee)
                .TrackedEntitiesByPassive);
    }
}
