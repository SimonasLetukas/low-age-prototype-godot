using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core;

using Wait = LowAgeCore.Wait;

/// <summary>
/// The teleport effect with a wait before: the target tile held for the unit, the teleport when the wait completes,
/// and nothing but the release when the move no longer holds.
/// </summary>
public class TeleportTests : GameTestBed
{
    private readonly LowAgeCore.Unit _unit;
    private readonly LowAgeCore.Structure _tower;
    private readonly LowAgeCore.Tile _heights;

    public TeleportTests()
    {
        _tower = HighGroundStructure(new Vector2Int(4, 4), new Vector2Int(2, 2), false);
        _unit = PlacedUnit(CoreTestData.Uee, at: new Vector2Int(3, 4));
        _heights = Sut.Map!.Grid.GetTile(new Vector2Int(4, 4), true)!;
    }

    private EffectChain Teleport(LowAgeCore.Tile to)
    {
        var chain = new EffectChain(Sut.Effects, TeleportToHighGround.Id, [to], _unit.Player, _unit);
        chain.ValidateLast().IsValid.Should().BeTrue();
        chain.ExecuteLast();
        return chain;
    }

    private Wait WaitOn(LowAgeCore.Unit unit) => unit.Behaviours.OfType<Wait>().Single();

    [Fact]
    public void Teleport_ShouldHoldTheTile_ThenMoveTheUnitThere_WhenItsWaitCompletes()
    {
        var movement = _unit.Movement.CurrentAmount;
        Teleport(_heights);

        _heights.Reservation!.For.Should().Be(_unit);
        _heights.Reservation.Passable.Should().BeTrue();
        _heights.Reservation.HoverTarget.Should().Be(_unit, "hovering the held tile hovers the unit coming there");
        _unit.PrimaryPosition.Should().Be(new Vector2Int(3, 4), "it waits first");

        WaitOn(_unit).Duration.OnPhaseEnded(TurnPhase.Action);

        _unit.PrimaryPosition.Should().Be(_heights.Position);
        _unit.IsPointOnHighGround.Should().BeTrue();
        _unit.Movement.CurrentAmount.Should().Be(movement, "a teleport spends no movement");
        _heights.Reservation.Should().BeNull();
        _heights.GetOccupants().Should().Contain(_unit);
        Sut.Map!.Reservations.Should().BeEmpty();
        View.Log.Should().ContainInOrder("reserved", "released", "teleported");
    }

    [Fact]
    public void Teleport_ShouldOnlyReleaseTheTile_WhenTheUnitDiesWhileWaiting()
    {
        Teleport(_heights);

        _unit.Destroy(null);

        _heights.Reservation.Should().BeNull();
        Sut.Map!.Reservations.Should().BeEmpty();
        View.Log.Should().NotContain("teleported");
    }

    [Fact]
    public void Teleport_ShouldNotHappen_WhenTheHighGroundIsGoneWhenTheWaitCompletes()
    {
        Teleport(_heights);
        var wait = WaitOn(_unit);

        _tower.Destroy(null);
        wait.Duration.OnPhaseEnded(TurnPhase.Action);

        _unit.PrimaryPosition.Should().Be(new Vector2Int(3, 4));
        _unit.IsPointOnHighGround.Should().BeFalse();
        Sut.Map!.Reservations.Should().BeEmpty();
        View.Log.Should().NotContain("teleported");
    }

    [Fact]
    public void Teleport_ShouldNotHappen_WhenSomethingStandsThereWhenTheWaitCompletes()
    {
        Teleport(_heights);
        var wait = WaitOn(_unit);
        Sut.Map!.Release(Sut.Map.Reservations.Single(), View);
        PlacedUnit(CoreTestData.Revelators, at: _heights.Position, onHighGround: true);

        wait.Duration.OnPhaseEnded(TurnPhase.Action);

        _unit.PrimaryPosition.Should().Be(new Vector2Int(3, 4));
        View.Log.Should().NotContain("teleported");
    }

    [Fact]
    public void Teleport_ShouldBeRefused_OnLowGround_AndOnAHeldTile()
    {
        var low = Sut.Map!.Grid.GetTile(new Vector2Int(2, 4), false)!;
        new EffectChain(Sut.Effects, TeleportToHighGround.Id, [low], _unit.Player, _unit).ValidateLast().Message
            .Should().Be("Target was not high ground.");

        Teleport(_heights);
        new EffectChain(Sut.Effects, TeleportToHighGround.Id, [_heights], _unit.Player, _unit).ValidateLast()
            .IsValid.Should().BeFalse("the tile is held for the unit");
    }
}
