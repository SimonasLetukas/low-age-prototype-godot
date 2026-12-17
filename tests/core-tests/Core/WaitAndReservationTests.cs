using FluentAssertions;
using LowAgeCommon;
using MultipurposePathfinding;

namespace LowAgeTests.Core;

using Wait = LowAgeCore.Wait;

/// <summary>
/// The wait behaviour (completing when its duration runs out, then its next behaviour) and tiles reserved for an
/// entity coming there.
/// </summary>
public class WaitAndReservationTests : GameTestBed
{
    private static readonly Data.Buff Next = new(new BehaviourId("test-next"), "", "", "");

    private static Wait NewWait(BehaviourId? next = null) => new(new Data.Wait(new BehaviourId("test-wait"), "", "",
        "", Data.EndsAt.EndOf.This.ActionPhase, next));

    [Fact]
    public void Wait_ShouldComplete_AtTheEndOfTheActionPhase_ThenEnd()
    {
        var owner = PlacedUnit(CoreTestData.Uee);
        var sut = NewWait();
        var log = new List<string>();
        sut.Completed += _ => log.Add("completed");
        sut.Ended += _ => log.Add("ended");
        StartActionOf(owner);
        owner.ApplyBehaviour(sut, null, true);

        sut.Duration.OnPhaseEnded(TurnPhase.Action);

        log.Should().Equal("completed", "ended");
        owner.Behaviours.Should().NotContain(sut);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Wait_ShouldNotComplete_WhenItEndsBeforeItsDurationRunsOut(bool ownerDies)
    {
        var owner = PlacedUnit(CoreTestData.Uee);
        var sut = NewWait();
        var completed = 0;
        sut.Completed += _ => completed++;
        owner.ApplyBehaviour(sut, null, true);

        if (ownerDies)
            owner.Destroy(null);
        else
            sut.Remove();

        completed.Should().Be(0);
        owner.Behaviours.Should().NotContain(sut);
    }

    [Fact]
    public void Wait_ShouldApplyItsNextBehaviour_WhenItCompletes()
    {
        var unit = TestBlueprints.Unit();
        var game = new LowAgeCore.Game(new TestContent().With(Next).With(unit).Build(), [CoreTestData.Uee,
            CoreTestData.Revelators], CoreTestData.Uee);
        game.CreateMap(new Vector2Int(MapSize, MapSize), View).Initialize(GrassTiles(MapSize));
        var owner = (LowAgeCore.Unit)game.Entities.Create(unit, CoreTestData.Uee, Guid.NewGuid());
        owner.ForceCandidate(Vector2Int.Zero, 1);
        owner.TryPlace();
        var sut = NewWait(Next.Id);
        owner.ApplyBehaviour(sut, null, true);

        sut.Duration.OnPhaseEnded(TurnPhase.Action);

        owner.Behaviours.Should().ContainSingle(behaviour => behaviour.Blueprint.Id.Equals(Next.Id));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Reservation_ShouldKeepEveryUnitFromStoppingThere_AndLetThemPassOnlyWhenPassable(bool passable)
    {
        var map = Sut.Map!;
        var reservedFor = PlacedUnit(CoreTestData.Uee, at: new Vector2Int(0, 0));
        var tile = map.Grid.GetTile(new Vector2Int(3, 3), false)!;
        map.Reserve(new LowAgeCore.Reservation
        {
            Tile = tile, For = reservedFor, Passable = passable, HoverTarget = reservedFor
        }, View);

        tile.Reservation.Should().NotBeNull();
        foreach (var team in new[] { CoreTestData.Uee.Team, CoreTestData.Revelators.Team })
        {
            map.Pathfinding.ClearCache();
            Reachable(team).Should().Be(passable, "passable for every team, or for none");
            map.Pathfinding.CanStandOn(tile.Point, LowHighGroundConnector.Default, team, 1).Should()
                .BeFalse("no unit can stop on a reserved tile");
        }

        map.Release(map.Reservations.Single(), View);

        tile.Reservation.Should().BeNull();
        map.Pathfinding.ClearCache();
        Reachable(CoreTestData.Revelators.Team).Should().BeTrue();
        map.Pathfinding.CanStandOn(tile.Point, LowHighGroundConnector.Default, CoreTestData.Revelators.Team, 1)
            .Should().BeTrue();
        return;

        bool Reachable(Team team) => map.Pathfinding
            .GetAvailablePoints(new Vector2Int(7, 7), 20, false, LowHighGroundConnector.Default, team, 1)
            .Any(point => point.Id == tile.Point.Id);
    }

    [Fact]
    public void Reservation_OnHighGround_ShouldHoldTheHighGroundTile()
    {
        var map = Sut.Map!;
        HighGroundStructure(new Vector2Int(4, 4), new Vector2Int(2, 2), true);
        var reservedFor = PlacedUnit(CoreTestData.Uee, at: new Vector2Int(0, 0));
        var high = map.Grid.GetTile(new Vector2Int(4, 4), true)!;

        map.Reserve(new LowAgeCore.Reservation { Tile = high, For = reservedFor, HoverTarget = reservedFor }, View);

        high.Reservation.Should().NotBeNull();
        map.Grid.GetTile(new Vector2Int(4, 4), false)!.Reservation.Should().BeNull("only the level held");
        map.Pathfinding.CanStandOn(high.Point, LowHighGroundConnector.Default, CoreTestData.Uee.Team, 1)
            .Should().BeFalse();
    }
}
