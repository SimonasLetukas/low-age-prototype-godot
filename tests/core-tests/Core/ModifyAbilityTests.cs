using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core;

/// <summary>The effect turning an ability into another, where the scenarios (H27) don't reach.</summary>
public class ModifyAbilityTests : GameTestBed
{
    private static readonly Data.Instant Other = new(new AbilityId("test-other-instant"), TurnPhase.Action, "", "",
        []);

    private static readonly Data.ModifyAbility ModifyInstant = new(new EffectId("test-modify-instant"), Instant.Id,
        Other.Id);

    private static readonly Data.ModifyAbility ModifyMissing = new(new EffectId("test-modify-missing"), Passive.Id,
        Other.Id);

    private static readonly Data.ModifyAbility ModifyIntoNothing = new(new EffectId("test-modify-into-nothing"),
        Instant.Id, new AbilityId("test-no-such-ability"));

    private static (LowAgeCore.Game Game, LowAgeCore.Actor Actor) GameWithAnActor()
    {
        var game = new LowAgeCore.Game(new TestContent().With(WithInstant).With(Instant, Other)
                .With(ModifyInstant, ModifyMissing, ModifyIntoNothing).Build(),
            [CoreTestData.Uee, CoreTestData.Revelators], CoreTestData.Uee);
        game.CreateMap(new Vector2Int(3, 3), new FakeMapView()).Initialize(GrassTiles(3));
        var actor = (LowAgeCore.Actor)game.CreateEntity(WithInstant, CoreTestData.Uee, Guid.NewGuid(), []);
        return (game, actor);
    }

    private static LowAgeCore.EffectChain Chain(LowAgeCore.Game game, LowAgeCore.Actor actor, EffectId effect)
        => new(game.Effects, effect, [actor], actor.Player, actor);

    [Fact]
    public void AnActorWithoutTheAbility_ShouldStayAsItIs()
    {
        var (game, actor) = GameWithAnActor();

        Chain(game, actor, ModifyMissing.Id).ValidateLast().Message.Should().Be("There is no ability to modify.");
        Chain(game, actor, ModifyIntoNothing.Id).ValidateLast().Message.Should()
            .Be("There is no such ability to turn it into.");
        actor.Abilities.Select(ability => ability.Blueprint.Id).Should().Equal(Instant.Id);
    }

    [Fact]
    public void AnAbilityWithNothingQueued_ShouldBeReplacedAtOnce_InItsPlace_AndOnlyOnce()
    {
        var (game, actor) = GameWithAnActor();
        var replaced = new List<(AbilityId, AbilityId)>();
        actor.AbilityReplaced += (old, by) => replaced.Add((old.Blueprint.Id, by.Blueprint.Id));

        var chain = Chain(game, actor, ModifyInstant.Id);
        chain.ValidateLast().IsValid.Should().BeTrue();
        chain.ExecuteLast();
        Chain(game, actor, ModifyInstant.Id).ValidateLast().IsValid.Should().BeFalse("it has nothing left to modify");

        actor.Abilities.Select(ability => ability.Blueprint.Id).Should().Equal(Other.Id);
        actor.ActionEconomy.Config.MaxAbilitiesInPlanningPhase.Should().Be(0, "its only planning ability was replaced");
        actor.ActionEconomy.Config.MaxAbilitiesInActionPhase.Should().Be(1);
        replaced.Should().Equal((Instant.Id, Other.Id));
    }
}
