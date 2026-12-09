using FluentAssertions;
using LowAgeData.Domain.Common;
using LowAgeData.Domain.Common.Modifications;
using Stat = LowAgeCore.Entities.Stat;

namespace LowAgeTests.Core;

using Data = LowAgeData.Domain.Common;

public class ActorStatsTests
{
    private static Data.CombatStat Combat(StatType type, int max, bool hasCurrent = true, bool? allowsOverflow = null)
        => new(max, hasCurrent, type, allowsOverflow);

    private static ActorStats Create(params Data.Stat[] stats) => new(stats.ToList());

    private static ActorStats Soldier() => Create(
        Combat(StatType.Health, 10),
        Combat(StatType.Shields, 5),
        Combat(StatType.MeleeArmour, 2, hasCurrent: false),
        Combat(StatType.RangedArmour, 4, hasCurrent: false),
        Combat(StatType.Vision, 6, hasCurrent: false),
        new Data.AttackStat("Sword", 3, AttackType.Melee, 1, 1, ActorAttribute.Armoured, 2),
        new Data.AttackStat("Bow", 0, AttackType.Ranged, 2, 5));

    [Fact]
    public void Create_ShouldSplitCombatStatsAndAttacks()
    {
        var sut = Soldier();

        sut.Combat.Should().HaveCount(5);
        sut.Attacks.Should().HaveCount(2);
        sut.Health!.CurrentAmount.Should().Be(10);
        sut.MeleeAttack!.DisplayName.Should().Be("Sword");
        sut.RangedAttack!.Damage.Should().Be(1, "attack damage is at least 1");
        sut.HasInitiative.Should().BeFalse();
        sut.Initiative.Should().BeNull();
    }

    [Fact]
    public void Stats_ShouldExposeTheBlueprintsTheyWereCreatedFrom()
    {
        var sut = Soldier();

        sut.Health!.Blueprint.CombatType.Should().Be(StatType.Health);
        ((IClassFromBlueprint<Data.Stat>)sut.Health!).Blueprint.Should().BeSameAs(sut.Health!.Blueprint);
        sut.MeleeAttack!.Blueprint.DisplayName.Should().Be("Sword");
    }

    [Fact]
    public void HasShields_ShouldBeFalse_WhenShieldsHaveNoMaximum()
    {
        Create(Combat(StatType.Shields, 0)).HasShields.Should().BeFalse();
    }

    [Fact]
    public void AbsorbDamage_ShouldDepleteShieldsBeforeHealth()
    {
        var sut = Soldier();

        var isDepleted = sut.AbsorbDamage(7, ignoreShields: false);

        isDepleted.Should().BeFalse();
        sut.Shields!.CurrentAmount.Should().Be(0);
        sut.Health!.CurrentAmount.Should().Be(8);
    }

    [Fact]
    public void AbsorbDamage_ShouldGoToHealth_WhenShieldsAreIgnored()
    {
        var sut = Soldier();

        sut.AbsorbDamage(4, ignoreShields: true);

        sut.Shields!.CurrentAmount.Should().Be(5);
        sut.Health!.CurrentAmount.Should().Be(6);
    }

    [Fact]
    public void AbsorbDamage_ShouldReportDepleted_WhenHealthDropsToZero()
    {
        var sut = Soldier();

        sut.AbsorbDamage(15, ignoreShields: false).Should().BeTrue();
        sut.Health!.CurrentAmount.Should().Be(0);
    }

    [Fact]
    public void AbsorbDamage_ShouldNeverReportDepleted_WithoutHealth()
    {
        var sut = Create(Combat(StatType.Shields, 5));

        sut.AbsorbDamage(50, ignoreShields: false).Should().BeFalse();
    }

    [Fact]
    public void SimulateDamage_ShouldReportLethality_WithoutChangingVitals()
    {
        var sut = Soldier();

        sut.SimulateDamage(15, ignoreShields: false).Should().Be((15, true));
        sut.SimulateDamage(14, ignoreShields: false).Should().Be((14, false));
        sut.SimulateDamage(10, ignoreShields: true).Should().Be((10, true));
        sut.GetCurrentVitals(ignoreShields: false).Should().Be(15);
    }

    [Fact]
    public void Heal_ShouldReturnOnlyTheMissingAmount_AndNotOverflow()
    {
        var sut = Soldier();
        sut.AbsorbDamage(3, ignoreShields: true);

        var healed = sut.Heal(5, isShields: false);

        healed.Should().Be(3);
        sut.Health!.CurrentAmount.Should().Be(10);
    }

    [Fact]
    public void Heal_ShouldReturnNull_WhenTheStatIsMissing()
    {
        Create(Combat(StatType.Health, 10)).Heal(5, isShields: true).Should().BeNull();
    }

    [Fact]
    public void Heal_ShouldOverflow_WhenTheStatAllowsIt()
    {
        var sut = Create(Combat(StatType.Health, 10, allowsOverflow: true));

        sut.Heal(5, isShields: false).Should().Be(0);
        sut.Health!.CurrentAmount.Should().Be(15);
    }

    [Fact]
    public void ResolveArmour_ShouldReduceMeleeAndRangedDamage_DownToOne()
    {
        var sut = Soldier();

        sut.ResolveArmour(5, DamageType.Melee, ignoreArmour: false).Should().Be(3);
        sut.ResolveArmour(5, DamageType.Ranged, ignoreArmour: false).Should().Be(1);
        sut.ResolveArmour(1, DamageType.Ranged, ignoreArmour: false).Should().Be(1);
        sut.ResolveArmour(5, DamageType.Pure, ignoreArmour: false).Should().Be(5);
        sut.ResolveArmour(5, DamageType.Melee, ignoreArmour: true).Should().Be(5);
        sut.ResolveArmour(0, DamageType.Melee, ignoreArmour: false).Should().Be(0);
    }

    [Fact]
    public void GetAttackDamage_ShouldAddBonus_OnlyAgainstTheBonusAttribute()
    {
        var sword = Soldier().MeleeAttack!;

        ActorStats.GetAttackDamage(sword, [ActorAttribute.Armoured]).Should().Be(5);
        ActorStats.GetAttackDamage(sword, [ActorAttribute.Light]).Should().Be(3);
    }

    [Fact]
    public void SetStartingVitals_ShouldStartAtOne_WhileBeingBuilt_ThenGrowWithProgress()
    {
        var sut = Soldier();

        sut.SetStartingVitals(isBeingBuilt: true);
        sut.Health!.CurrentAmount.Should().Be(1);
        sut.Shields!.CurrentAmount.Should().Be(1);
        sut.Vision!.MaxAmount.Should().Be(1);

        sut.GainCreationProgress(4, 2);
        sut.Health!.CurrentAmount.Should().Be(5);
        sut.Shields!.CurrentAmount.Should().Be(3);

        sut.RestoreBaseVision();
        sut.Vision!.MaxAmount.Should().Be(6);
    }

    [Fact]
    public void TemporaryModifications_ShouldApplyInOrder_AndBeRemovable()
    {
        var sut = Soldier();
        var multiply = new StatModification(Change.MultiplyMax, 2, StatType.Health);
        var add = new StatModification(Change.AddMax, 5, StatType.Health);

        sut.Health!.Apply(multiply, applyToBaseValue: false);
        sut.Health!.Apply(add, applyToBaseValue: false);
        sut.Health!.MaxAmount.Should().Be(30, "add is applied before multiply");

        sut.Health!.Remove(add);
        sut.Health!.Remove(multiply);
        sut.Health!.MaxAmount.Should().Be(10);
    }

    [Fact]
    public void Modifications_ShouldOnlyAffectTheMatchingStatOrAttack()
    {
        var sut = Soldier();
        var updates = new List<Stat>();
        sut.Updated += updates.Add;

        sut.MeleeAttack!.Apply(new AttackModification(Change.AddMax, 2, AttackType.Melee,
            AttackAttribute.MaxDistance), applyToBaseValue: false);
        sut.RangedAttack!.Apply(new AttackModification(Change.AddMax, 2, AttackType.Melee,
            AttackAttribute.MaxDistance), applyToBaseValue: false);
        sut.Shields!.Apply(new StatModification(Change.AddMax, 1, StatType.Health), applyToBaseValue: true);

        sut.MeleeAttack!.MaximumDistance.Should().Be(3);
        sut.RangedAttack!.MaximumDistance.Should().Be(5);
        sut.Shields!.MaxAmount.Should().Be(5);
        updates.Should().Equal(sut.MeleeAttack);
    }
}
