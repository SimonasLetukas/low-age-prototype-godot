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

    // The pathfinding decides where a unit can move (structures and enemies block it, see its tests); a unit can
    // pass through allies but not stop on them, which is what Movement.CanStandOn adds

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
    public void ALargerUnit_SteppingOffHighGround_ShouldNotCoverWhatStandsOnTheLowGroundBelowIt()
    {
        var outpost = Outpost(at: new Vector2Int(1, 0));
        var unit = LargeUnit(at: outpost.PrimaryPosition, onHighGround: true); // on the outpost's high ground
        var down = Sut.Map!.Grid.GetTile(new Vector2Int(0, 0), false)!.Point;

        Sut.Movement.CanStandOn(unit, down).Should()
            .BeFalse("its tile at (1, 0) would be the outpost's, which it only stood above");
        Sut.Movement.CanStandOn(unit, Sut.Map!.Grid.GetTile(new Vector2Int(5, 5), false)!.Point).Should()
            .BeTrue("free ground elsewhere");
    }

    /// <summary>A 1×1 structure with high ground on it (like an outpost).</summary>
    private LowAgeCore.Structure Outpost(Vector2Int at)
    {
        var outpost = (LowAgeCore.Structure)ReadyActor(TestBlueprints.Structure("test-outpost"), CoreTestData.Uee, at);
        var highGround = new LowAgeCore.HighGround(new Data.HighGround(new BehaviourId("test-outpost-high-ground"),
            "", "", "", [new HighGroundArea(new Area(Vector2Int.Zero, Vector2Int.One), new Vector2Int(0, 5))]));
        outpost.ApplyBehaviour(highGround, null, false);
        Sut.Map!.AddHighGround(highGround);
        return outpost;
    }

    /// <summary>A placed 2×2 unit.</summary>
    private LowAgeCore.Unit LargeUnit(Vector2Int at, bool onHighGround = false)
    {
        var unit = (LowAgeCore.Unit)Sut.Entities.Create(new Data.Unit(new UnitId("test-large"), "test-large", "", "",
            Vector2Int.Zero, [new Data.CombatStat(10, true, StatType.Health),
                new Data.CombatStat(3, true, StatType.Movement)], FactionId.Uee, [], [], 2), CoreTestData.Uee,
            Guid.NewGuid());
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
