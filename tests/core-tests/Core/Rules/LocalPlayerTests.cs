using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core.Rules;

/// <summary>
/// What this peer's player may do and when: their own entities, their actor's action, their abilities' phases.
/// </summary>
public class LocalPlayerTests : GameTestBed
{
    [Fact]
    public void Owns_ShouldBeTrue_OnlyForThePlayersEntities()
    {
        var own = PlacedUnit(CoreTestData.Uee);
        var enemy = PlacedUnit(CoreTestData.Revelators, at: new Vector2Int(2, 2));

        Sut.LocalPlayer!.Owns(own).Should().BeTrue();
        Sut.LocalPlayer.Owns(enemy).Should().BeFalse();
        Sut.LocalPlayer.CanActWith(enemy).Message.Should().Be("Cannot execute actions for another player.");
    }

    [Fact]
    public void IsTurnOf_ShouldBeValid_OnlyDuringTheActorsAction()
    {
        var unit = PlacedUnit(CoreTestData.Uee);

        Sut.LocalPlayer!.IsTurnOf(unit).Message.Should().Be("It is not your turn!");
        StartActionOf(unit);
        Sut.LocalPlayer.IsTurnOf(unit).IsValid.Should().BeTrue();
        Sut.Turns.ActorInAction.Should().Be(unit);
    }

    [Fact]
    public void CanUse_ShouldNeedTheAbilitysPhase_AndInTheActionPhaseItsOwnersAction()
    {
        var actor = (LowAgeCore.Actor)Sut.CreateEntity(WithInstant, CoreTestData.Uee, Guid.NewGuid(), []);
        var planningAbility = actor.Abilities.Single();
        var enemy = (LowAgeCore.Actor)Sut.CreateEntity(WithInstant, CoreTestData.Revelators, Guid.NewGuid(), []);

        Sut.LocalPlayer!.CanUse(planningAbility).Should().BeTrue("it is the planning phase");
        Sut.LocalPlayer.CanUse(enemy.Abilities.Single()).Should().BeFalse("it is not the player's");

        StartActionOf(actor);
        Sut.LocalPlayer.CanUse(planningAbility).Should().BeFalse("it is the action phase now");
    }

    [Fact]
    public void EndTurn_ShouldEndAllOrders_UntilTheNextPlanningPhase()
    {
        var actor = (LowAgeCore.Actor)Sut.CreateEntity(WithInstant, CoreTestData.Uee, Guid.NewGuid(), []);
        var instant = (LowAgeCore.Instant)actor.Abilities.Single();
        Sut.LocalPlayer!.IsTooLateToPlan(instant).Should().BeFalse();

        Sut.LocalPlayer.EndTurn();

        const string refused = "Nothing can be ordered or cancelled after ending the turn.";
        Sut.LocalPlayer.CanUse(instant).Should().BeFalse();
        Sut.LocalPlayer.IsTooLateToPlan(instant).Should().BeTrue();
        Sut.LocalPlayer.UseInstant(instant).Message.Should().Be(refused);
        Sut.LocalPlayer.CancelActivations(instant).Message.Should().Be(refused);
        Sut.LocalPlayer.CanActWith(actor).Message.Should().Be(refused);

        StartActionOf(actor);
        Sut.LocalPlayer.IsTooLateToPlan(instant).Should().BeFalse("it is no longer the planning phase that was ended");
    }

    [Fact]
    public void EndTurn_ShouldRequestTheEndOfThePlanningPhase()
    {
        var requested = new List<PlanningPhaseEndedRequestEvent>();
        Sut.Turns.PlanningPhaseEndRequested += requested.Add;

        Sut.LocalPlayer!.EndTurn();

        requested.Should().ContainSingle().Which.PlayerStableId.Should().Be(CoreTestData.Uee.StableId);
    }

    [Fact]
    public void EndTurn_ShouldBeRefused_ForAnotherPlayersAction()
    {
        var enemy = PlacedUnit(CoreTestData.Revelators, at: new Vector2Int(2, 2));
        var requested = new List<ActionEndedRequestEvent>();
        Sut.Turns.ActionEndRequested += requested.Add;
        StartActionOf(enemy);

        Sut.LocalPlayer!.EndTurn().Message.Should().Be("Only the owner of the actor in action can end its action.");

        requested.Should().BeEmpty();
    }

    [Fact]
    public void EndTurn_ShouldEndTheirOwnActorsAction_OnlyOnce()
    {
        var own = PlacedUnit(CoreTestData.Uee);
        var requested = new List<ActionEndedRequestEvent>();
        Sut.Turns.ActionEndRequested += requested.Add;
        StartActionOf(own);

        Sut.LocalPlayer!.EndTurn().IsValid.Should().BeTrue();
        Sut.LocalPlayer.EndTurn();

        requested.Should().ContainSingle("a second request would end the next actor's action on every peer")
            .Which.ActorInAction.Should().Be(own.InstanceId);
    }

    [Fact]
    public void Commands_ShouldBeRefused_OnceTheGameIsOver()
    {
        var own = PlacedUnit(CoreTestData.Uee);
        var actor = (LowAgeCore.Actor)Sut.CreateEntity(WithInstant, CoreTestData.Uee, Guid.NewGuid(), []);
        Sut.Defeat.IsGameOver.Should().BeFalse();

        Sut.Apply(new GameLostEvent { PlayerStableId = CoreTestData.Revelators.StableId }, Host);

        Sut.Defeat.IsGameOver.Should().BeTrue("only one team is left");
        Sut.LocalPlayer!.EndTurn().Message.Should().Be("The game is over.");
        Sut.LocalPlayer.CanActWith(own).Message.Should().Be("The game is over.");
        Sut.LocalPlayer.CanUse(actor.Abilities.Single()).Should().BeFalse();
    }
}
