using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core.Rules;

using Game = LowAgeCore.Game;

/// <summary>
/// Units moving: movement restored when phases start, move requests.
/// </summary>
public class MovementTests : GameTestBed
{
    [Fact]
    public void PhaseStarted_ShouldRestoreTheMovementOfTheGamesUnits_UntilTheyAreDetached()
    {
        var unit = (LowAgeCore.Unit)Sut.CreateEntity(Plain,
            CoreTestData.Uee, Guid.NewGuid(), []);
        unit.Movement.Apply(Change.SetCurrent, 0);

        Sut.Apply(new ActionPhaseStartedEvent { Turn = 1 }, Host);

        unit.Movement.CurrentAmount.Should().BeGreaterThan(0);

        unit.Detach();
        unit.Movement.Apply(Change.SetCurrent, 0);
        Sut.Apply(new ActionPhaseStartedEvent { Turn = 2 }, Host);

        unit.Movement.CurrentAmount.Should().Be(0);
    }

    [Fact]
    public void RequestMove_ShouldRequestThePathToTheTarget_WhenTheUnitCanMove()
    {
        var unit = PlacedUnit(CoreTestData.Uee);
        StartActionOf(unit);
        var requested = new List<IGameEvent>();
        Sut.EventRequested += requested.Add;
        var target = Sut.LocalPlayer!.GetAvailableMoves(unit).First(point => point.Position.Equals(new Vector2Int(2, 0)));

        Sut.LocalPlayer!.RequestMove(unit, target).IsValid.Should().BeTrue();

        var move = requested.Should().ContainSingle().Which.Should().BeOfType<UnitMovedAlongPathEvent>().Subject;
        move.EntityInstanceId.Should().Be(unit.InstanceId);
        move.Path.Should().HaveCount(3, "from its tile through (1, 0) to (2, 0)");

        unit.ActionEconomy.Moved(3, false);
        Sut.LocalPlayer!.RequestMove(unit, target).Message.Should().Be("Can't move!");
    }

    [Fact]
    public void Reach_ShouldBeWhereTheUnitCouldStand_WithItsFullMovement_WhateverIsLeft()
    {
        var unit = PlacedUnit(CoreTestData.Uee);
        var enemy = PlacedUnit(CoreTestData.Revelators, at: new Vector2Int(1, 0));
        var reach = Sut.Movement.GetReach(unit).Select(point => point.Position).ToList();

        unit.ActionEconomy.Moved(3, false);
        unit.Movement.Apply(Change.SetCurrent, 0);

        reach.Should().Contain(new Vector2Int(0, 3), "3 movement");
        reach.Should().NotContain(enemy.PrimaryPosition, "an enemy stands there");
        Sut.Movement.GetReach(unit).Select(point => point.Position).Should().BeEquivalentTo(reach);
    }

    [Fact]
    public void MoveTargets_ShouldBeReachablePoints_WhereTheUnitCanStand()
    {
        var unit = PlacedUnit(CoreTestData.Uee);
        var enemy = PlacedUnit(CoreTestData.Revelators, at: new Vector2Int(1, 0));
        StartActionOf(unit);

        var targets = Sut.LocalPlayer!.GetMoveTargets(unit);

        targets.Should().Contain(point => point.Position.Equals(new Vector2Int(0, 1)));
        targets.Should().NotContain(point => point.Position.Equals(enemy.PrimaryPosition), "an enemy stands there");
        var occupied = Sut.Map!.Grid.GetTile(enemy.PrimaryPosition, false)!.Point!;
        Sut.LocalPlayer.RequestMove(unit, occupied).Message.Should()
            .Be("The target tile is outside of the available movement range.");
    }
}
