using FluentAssertions;
using LowAgeCommon;
using MultipurposePathfinding;

namespace LowAgeTests.Core;

/// <summary>
/// A unit passing units (<see cref="LowAgeCore.Unit.Passage"/>, while it has
/// <see cref="EntityModificationFlag.MovesThroughEnemyUnits"/>) and what lets it through. The mover stands in the
/// map's corner at (0, 0), its three neighbours taken by what a test puts there; it moves 3.
/// </summary>
public class PassageRulesTests : GameTestBed
{
    private static readonly Vector2Int[] Neighbours = [new(1, 0), new(0, 1), new(1, 1)];
    private static readonly Data.Doodad Crate = new(new DoodadId("test-crate"), "", "", occupiesSpace: true);

    private readonly LowAgeCore.Unit _mover;

    public PassageRulesTests()
    {
        _mover = PlacedUnit(CoreTestData.Uee, at: Vector2Int.Zero);
    }

    [Fact]
    public void Passage_ShouldBeThroughUnits_WhileTheUnitHasTheFlag()
    {
        _mover.Passage.Should().Be(Passage.None);

        _mover.AddModificationFlag(EntityModificationFlag.MovesThroughEnemyUnits);
        _mover.Passage.Should().Be(Passage.Units);

        _mover.RemoveModificationFlag(EntityModificationFlag.MovesThroughEnemyUnits);
        _mover.Passage.Should().Be(Passage.None);
    }

    [Fact]
    public void AUnitPassingUnits_ShouldMoveThroughUnitsOfEveryTeam_ButNeverStopOnThem()
    {
        PlacedUnit(CoreTestData.Revelators, at: new Vector2Int(1, 0));
        PlacedUnit(CoreTestData.Revelators, at: new Vector2Int(0, 1));
        PlacedUnit(CoreTestData.Uee, at: new Vector2Int(1, 1));

        Targets().Should().BeEmpty("enemies around it, and no cutting the corner between them to its ally");

        _mover.AddModificationFlag(EntityModificationFlag.MovesThroughEnemyUnits);
        Targets().Should().Contain(new Vector2Int(2, 2)).And.NotContain(Neighbours);
    }

    [Fact]
    public void AUnitPassingUnits_ShouldNotPassStructures()
    {
        foreach (var at in Neighbours)
            ReadyActor(TestBlueprints.Structure($"test-wall-{at}", size: Vector2Int.One), CoreTestData.Revelators, at);
        _mover.AddModificationFlag(EntityModificationFlag.MovesThroughEnemyUnits);

        Targets().Should().BeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AUnitPassingUnits_ShouldPassABlockingReservation_OnlyWhenItIsHeldForAUnit(bool heldForAUnit)
    {
        LowAgeCore.Entity heldFor = heldForAUnit
            ? PlacedUnit(CoreTestData.Revelators, at: new Vector2Int(5, 5))
            : ReadyActor(Big, CoreTestData.Revelators, new Vector2Int(5, 5));
        foreach (var at in Neighbours)
            Sut.Map!.Reserve(new LowAgeCore.Reservation
            {
                Tile = Sut.Map.Grid.GetTile(at, false)!, For = heldFor, Passable = false, HoverTarget = heldFor
            }, View);
        Targets().Should().BeEmpty();

        _mover.AddModificationFlag(EntityModificationFlag.MovesThroughEnemyUnits);

        Targets().Contains(new Vector2Int(2, 2)).Should().Be(heldForAUnit);
        Targets().Should().NotContain(Neighbours, "nobody stops on a reservation");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AUnitPassingUnits_ShouldPassAnOccupyingDoodad_UnlessItStandsForAStructure(bool standsForAStructure)
    {
        var structure = ReadyActor(Big, CoreTestData.Revelators, new Vector2Int(5, 5));
        foreach (var at in Neighbours)
        {
            var crate = (LowAgeCore.Doodad)Sut.Entities.Create(Crate, CoreTestData.Revelators, Guid.NewGuid());
            crate.CreateAround(at, false, new Vector2Int(MapSize, MapSize), null);
            if (standsForAStructure)
                crate.ApplyBehaviour(new LowAgeCore.Tether(new Data.Tether(new BehaviourId("test-tied"), "", "",
                        source: Location.Origin, extendsSelection: true)),
                    new LowAgeCore.EffectChain(Sut.Effects, TeleportToHighGround.Id, [crate], structure.Player,
                        structure), false);
            crate.Lifecycle.RemoveCost();
            crate.ForceCandidate(at, 0);
            crate.TryPlace();
        }

        _mover.AddModificationFlag(EntityModificationFlag.MovesThroughEnemyUnits);

        Targets().Contains(new Vector2Int(2, 2)).Should().Be(standsForAStructure is false);
        Targets().Should().NotContain(Neighbours);
    }

    [Fact]
    public void MeleeReach_ShouldGoPastUnits_ForAUnitPassingThem()
    {
        var reacher = PlacedUnit(CoreTestData.Uee, meleeAttack: 1, at: new Vector2Int(4, 0), meleeDistance: 2);
        PlacedUnit(CoreTestData.Revelators, at: new Vector2Int(5, 0));
        foreach (var at in new Vector2Int[] { new(3, 0), new(3, 1), new(4, 1), new(5, 1) })
            ReadyActor(TestBlueprints.Structure($"test-wall-{at}", size: Vector2Int.One), CoreTestData.Revelators, at);
        var past = new Vector2Int(6, 0);

        MeleeTiles(reacher).Should().Contain(new Vector2Int(5, 0)).And.NotContain(past, "not past the enemy");

        reacher.AddModificationFlag(EntityModificationFlag.MovesThroughEnemyUnits);
        MeleeTiles(reacher).Should().Contain(past);
    }

    private List<Vector2Int> Targets() => Sut.Movement.GetMoveTargets(_mover)
        .Select(point => point.Position)
        .Where(position => position.Equals(_mover.PrimaryPosition) is false)
        .ToList();

    private List<Vector2Int> MeleeTiles(LowAgeCore.Unit unit) => unit.GetAttackTargetTiles(AttackType.Melee, Sut.Map!)
        .Select(tile => tile.Position)
        .ToList();
}
