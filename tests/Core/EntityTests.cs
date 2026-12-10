using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core;

/// <summary>
/// Core entity state (identity, owner, size, flags) and the actor/unit/structure specifics, on real content data.
/// </summary>
public class EntityTests
{
    private static Data.Unit AnyUnit(Func<Data.Unit, bool>? where = null) =>
        CoreTestData.Blueprint.Entities.Units.First(where ?? (_ => true));

    private static Data.Structure AnyStructure(Func<Data.Structure, bool> where) =>
        CoreTestData.Blueprint.Entities.Structures.First(where);

    [Fact]
    public void Unit_ShouldBeSizedByItsBlueprint_AndOwnedByItsPlayer()
    {
        var blueprint = AnyUnit(u => u.Size > 1);
        var id = Guid.NewGuid();

        var sut = new LowAgeCore.Unit(blueprint, CoreTestData.Uee, id);

        sut.InstanceId.Should().Be(id);
        sut.Player.Should().Be(CoreTestData.Uee);
        sut.Size.Should().Be(Vector2Int.One * blueprint.Size);
        sut.Blueprint.Should().BeSameAs(blueprint);
        sut.Lifecycle.State.Should().Be(EntityLifecycleState.InPlacement);
    }

    [Fact]
    public void OccupyingPositions_ShouldCoverTheSizeFromThePrimaryPosition()
    {
        var sut = new LowAgeCore.Unit(AnyUnit(u => u.Size == 2), CoreTestData.Uee, Guid.NewGuid())
        {
            PrimaryPosition = new Vector2Int(3, 4)
        };

        sut.OccupyingPositions.Should().BeEquivalentTo([
            new Vector2Int(3, 4), new Vector2Int(4, 4), new Vector2Int(3, 5), new Vector2Int(4, 5)
        ]);
    }

    [Fact]
    public void ModificationFlags_ShouldBeCounted_AndRemovedOneAtATime()
    {
        var sut = new LowAgeCore.Unit(AnyUnit(), CoreTestData.Uee, Guid.NewGuid());

        sut.AddModificationFlag(EntityModificationFlag.CannotBeHealed);
        sut.AddModificationFlag(EntityModificationFlag.CannotBeHealed);
        sut.RemoveModificationFlag(EntityModificationFlag.CannotBeHealed);

        sut.CannotBeHealed.Should().BeTrue("another behaviour still applies the flag");

        sut.RemoveModificationFlag(EntityModificationFlag.CannotBeHealed);
        sut.CannotBeHealed.Should().BeFalse();
        sut.Invoking(s => s.RemoveModificationFlag(EntityModificationFlag.AbilitiesDisabled)).Should().NotThrow();
    }

    [Fact]
    public void Heal_ShouldBeBlocked_WhenTheActorCannotBeHealed()
    {
        var sut = new LowAgeCore.Unit(AnyUnit(u => u.Statistics.OfType<Data.CombatStat>()
            .Any(s => s.CombatType.Equals(StatType.Health) && s.HasCurrent)), CoreTestData.Uee, Guid.NewGuid());
        sut.Stats.AbsorbDamage(1, ignoreShields: true);

        sut.AddModificationFlag(EntityModificationFlag.CannotBeHealed);
        sut.Heal(5, isShields: false).Should().BeNull();

        sut.RemoveModificationFlag(EntityModificationFlag.CannotBeHealed);
        sut.Heal(5, isShields: false).Should().Be(1);
    }

    [Fact]
    public void ActionEconomy_ShouldFollowTheActorsAttacks_AndAllowMovementOnlyForUnits()
    {
        var unitBlueprint = AnyUnit(u => u.Statistics.OfType<Data.AttackStat>().Any());
        var unit = new LowAgeCore.Unit(unitBlueprint, CoreTestData.Uee, Guid.NewGuid());
        var structure = new LowAgeCore.Structure(AnyStructure(_ => true), CoreTestData.Uee, Guid.NewGuid());

        unit.ActionEconomy.Config.MaxMeleeAttackActions.Should().Be(unit.Stats.HasMeleeAttack ? 1 : 0);
        unit.ActionEconomy.Config.MaxRangedAttackActions.Should().Be(unit.Stats.HasRangedAttack ? 1 : 0);
        unit.ActionEconomy.Config.MovementAllowed.Should().BeTrue();
        structure.ActionEconomy.Config.MovementAllowed.Should().BeFalse();
    }

    [Fact]
    public void Structure_ShouldRotateItsFootprintAndSize_WithItsRotation()
    {
        var blueprint = AnyStructure(s => s.Size.X != s.Size.Y);
        var sut = new LowAgeCore.Structure(blueprint, CoreTestData.Revelators, Guid.NewGuid());
        sut.Size.Should().Be(blueprint.Size);

        sut.RotateClockwise();

        sut.Rotation.Should().Be(IsometricRotation.BottomLeft);
        sut.Size.Should().Be(new Vector2Int(blueprint.Size.Y, blueprint.Size.X));
        sut.Footprint.Size.Should().Be(sut.Size);
    }
}
