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
    public void ALargerUnit_ShouldNotStandOnHighGround_WhereItsOtherTilesCoverAnAllyOnTheLowGround()
    {
        var outpost = Outpost(at: new Vector2Int(1, 0));
        PlacedUnit(CoreTestData.Uee, at: new Vector2Int(2, 1));
        var unit = LargeUnit(at: new Vector2Int(5, 5));
        var onOutpost = Sut.Map!.Grid.GetTile(outpost.PrimaryPosition, true)!.Point;

        Sut.Movement.CanStandOn(unit, onOutpost).Should()
            .BeFalse("its tile at (2, 1), on the low ground next to the outpost, is the ally's");
    }

    [Fact]
    public void ALargerUnit_SteppingOffAnOutpost_MayStandPartlyOnIt_ButNotOnAnAllyBelow()
    {
        var outpost = Outpost(at: new Vector2Int(1, 0));
        var unit = LargeUnit(at: outpost.PrimaryPosition, onHighGround: true);
        PlacedUnit(CoreTestData.Uee, at: new Vector2Int(0, 2));

        Sut.Movement.CanStandOn(unit, LowGroundPoint(new Vector2Int(0, 0))).Should()
            .BeTrue("its tile at (1, 0) stays on the outpost's ascendable top");
        Sut.Movement.CanStandOn(unit, LowGroundPoint(new Vector2Int(0, 1))).Should()
            .BeFalse("its tile at (0, 2) is the ally's");
    }

    [Fact]
    public void ALargerUnit_PartlyOnAnOutpost_ShouldOccupyItsTop_AndStayOnTheLowGround_WhenTheOutpostIsDestroyed()
    {
        var outpost = Outpost(at: new Vector2Int(1, 0));
        var unit = LargeUnit(at: new Vector2Int(0, 0));
        var top = Sut.Map!.Grid.GetTile(outpost.PrimaryPosition, true)!;

        Sut.Map.Grid.GetOccupiedTiles(unit).Should().Contain(top);
        top.GetOccupants().Should().Contain(unit);

        outpost.Destroy(null);

        Sut.Map.Grid.GetTile(outpost.PrimaryPosition, true).Should().BeNull();
        Sut.Map.Grid.GetTile(outpost.PrimaryPosition, false)!.GetOccupants().Should().Equal(unit);
        unit.IsOnHighGround.Should().BeFalse();
        unit.Stats.Health!.CurrentAmount.Should().Be(10, "it stood on the low ground, it didn't fall");
    }

    private MultipurposePathfinding.Point LowGroundPoint(Vector2Int at) => Sut.Map!.Grid.GetTile(at, false)!.Point;

    /// <summary>A 1×1 structure whose tile is an ascendable high ground (like an outpost).</summary>
    private LowAgeCore.Structure Outpost(Vector2Int at)
    {
        var outpost = (LowAgeCore.Structure)ReadyActor(TestBlueprints.Structure("test-outpost",
            size: Vector2Int.One), CoreTestData.Uee, at);
        var area = new HighGroundArea(new Area(Vector2Int.Zero, Vector2Int.One), new Vector2Int(0, 5));
        outpost.ApplyBehaviour(new LowAgeCore.HighGround(new Data.HighGround(
            new BehaviourId("test-outpost-high-ground"), "", "", "", [area])), null, false);
        outpost.ApplyBehaviour(new LowAgeCore.Ascendable(new Data.Ascendable(
            new BehaviourId("test-outpost-ascendable"), "", "", "", [area], closingEnabled: true)), null, false);
        return outpost;
    }

    /// <summary>A placed 2×2 unit.</summary>
    private LowAgeCore.Unit LargeUnit(Vector2Int at, bool onHighGround = false)
    {
        var unit = (LowAgeCore.Unit)Sut.Entities.Create(Large, CoreTestData.Uee, Guid.NewGuid());
        unit.IsOnHighGround = onHighGround;
        unit.ForceCandidate(at, 1);
        unit.TryPlace();
        return unit;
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
