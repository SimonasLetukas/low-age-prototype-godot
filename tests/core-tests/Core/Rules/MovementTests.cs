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
    public void Reach_ShouldBeWhereTheUnitCouldStand_WithTheMovementItHasLeft()
    {
        var unit = PlacedUnit(CoreTestData.Uee);
        var enemy = PlacedUnit(CoreTestData.Revelators, at: new Vector2Int(1, 0));
        var reach = Sut.Movement.GetReach(unit).Select(point => point.Position).ToList();

        unit.Movement.Apply(Change.SetCurrent, 1 + MovementRules.SearchIncrement);

        reach.Should().Contain(new Vector2Int(0, 3), "3 movement");
        reach.Should().NotContain(enemy.PrimaryPosition, "an enemy stands there");
        Sut.Movement.GetReach(unit).Select(point => point.Position).Should()
            .Contain(new Vector2Int(0, 1)).And.NotContain(new Vector2Int(0, 2), "1 movement is left");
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
    public void ALargerUnit_PartlyOnAnOutpost_ShouldOccupyItsTop_BeOnHighGround_AndFall_WhenTheOutpostIsDestroyed()
    {
        var outpost = Outpost(at: new Vector2Int(1, 0));
        var unit = LargeUnit(at: new Vector2Int(0, 0));
        var top = Sut.Map!.Grid.GetTile(outpost.PrimaryPosition, true)!;

        Sut.Map.Grid.GetOccupiedTiles(unit).Should().Contain(top);
        top.GetOccupants().Should().Contain(unit);
        unit.IsPointOnHighGround.Should().BeFalse("its point is on the low ground");
        unit.IsOnHighGround.Should().BeTrue("one of its tiles is high ground");

        outpost.Destroy(null);

        Sut.Map.Grid.GetTile(outpost.PrimaryPosition, true).Should().BeNull();
        Sut.Map.Grid.GetTile(outpost.PrimaryPosition, false)!.GetOccupants().Should().Equal(unit);
        unit.IsOnHighGround.Should().BeFalse();
        unit.Stats.Health!.CurrentAmount.Should().Be(5, "its last high-ground tile went: it fell");
    }

    private MultipurposePathfinding.Point LowGroundPoint(Vector2Int at) => Sut.Map!.Grid.GetTile(at, false)!.Point;

    private LowAgeCore.Structure Outpost(Vector2Int at) => HighGroundStructure(at, Vector2Int.One, ascendable: true);

    private LowAgeCore.Unit LargeUnit(Vector2Int at, bool onHighGround = false)
        => LargeUnit(CoreTestData.Uee, at, onHighGround);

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

    [Theory]
    [InlineData(1, 1, 1, 1)] // Its own move target, although it covers it already
    [InlineData(3, 3, 2, 2)] // Next to the enemy: only its other tiles can get there
    [InlineData(4, 0, 3, 0)] // As far as it gets
    [InlineData(4, 4, null, null)] // The enemy's tile
    [InlineData(0, 0, null, null)] // Its own tile
    public void TargetCovering_ShouldTakeALargeUnit_WhereItCoversTheTileChosen(int x, int y, int? toX, int? toY)
    {
        var unit = LargeUnit(at: new Vector2Int(0, 0));
        PlacedUnit(CoreTestData.Revelators, at: new Vector2Int(4, 4));

        var target = Sut.Movement.TargetCovering(unit, LowGroundPoint(new Vector2Int(x, y)),
            Sut.Movement.GetMoveTargets(unit));

        (target?.Position.X, target?.Position.Y).Should().Be((toX, toY));
    }
}
