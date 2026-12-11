using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core.Rules;

/// <summary>
/// What this peer's player may do and when: their own entities, their actor's action, their abilities' phases.
/// </summary>
[Collection(SharedRandomCollection.Name)]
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
    public void EndTurn_ShouldRequestTheEndOfThePlanningPhase()
    {
        var requested = new List<PlanningPhaseEndedRequestEvent>();
        Sut.Turns.PlanningPhaseEndRequested += requested.Add;

        Sut.LocalPlayer!.EndTurn();

        requested.Should().ContainSingle().Which.PlayerStableId.Should().Be(CoreTestData.Uee.StableId);
    }
}
