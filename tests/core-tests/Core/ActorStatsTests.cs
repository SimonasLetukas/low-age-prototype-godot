using FluentAssertions;
using Stat = LowAgeCore.Stat;

namespace LowAgeTests.Core;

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
    public void Copy_ShouldTakeTheStatsAsTheyAre_AndNotFollowThem()
    {
        var sut = Soldier();
        sut.Vision!.Apply(Change.AddMax, 2);
        sut.AbsorbDamage(3, ignoreShields: true);

        var copy = sut.Copy();
        sut.Vision.Apply(Change.AddMax, 1);
        sut.AbsorbDamage(4, ignoreShields: true);

        copy.Vision!.MaxAmount.Should().Be(8);
        copy.Health!.CurrentAmount.Should().Be(7);
        copy.MeleeAttack!.DisplayName.Should().Be("Sword");
        copy.Attacks.Should().NotIntersectWith(sut.Attacks);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ACopy_ShouldGoBelowTheMinimum_OfTheStatItWasCopiedFrom(bool lastingly)
    {
        var sut = Create(new Data.CombatStat(5, false, StatType.Vision, minAmount: 1));
        var copy = sut.Copy();

        foreach (var stats in new[] { sut, copy })
            stats.Vision!.Apply(new Data.StatModification(Change.SetMax, 0, StatType.Vision), lastingly);

        sut.Vision!.MaxAmount.Should().Be(1);
        copy.Vision!.MaxAmount.Should().Be(0);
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

    [Theory]
    [InlineData(5, 2)]
    [InlineData(2, 1)]
    public void AStat_ShouldNotGoBelowItsMinimum_AndComeBackWhenTheModificationEnds(int vision, int lowered)
    {
        var sut = Create(new Data.CombatStat(vision, false, StatType.Vision, minAmount: 1)).Vision!;
        var subtract = new StatModification(Change.SubtractMax, 3, StatType.Vision);

        sut.Apply(subtract, applyToBaseValue: false);
        sut.MaxAmount.Should().Be(lowered);
        sut.CurrentAmount.Should().Be(lowered);

        sut.Remove(subtract);
        sut.MaxAmount.Should().Be(vision);
    }

    [Fact]
    public void ALastingChange_ShouldStopAtTheMinimum()
    {
        var sut = Create(Combat(StatType.Movement, 2)).Combat.Single();

        sut.Apply(Change.SubtractCurrent, 5);
        sut.CurrentAmount.Should().Be(0, "the minimum is 0 when the stat has none of its own");

        sut.Apply(Change.AddCurrent, 1);
        sut.CurrentAmount.Should().Be(1);
    }

    [Fact]
    public void AbsorbDamage_ShouldPassWhatShieldsDoNotHold_ToHealth_AlsoWithFractions()
    {
        var sut = Soldier();
        sut.Shields!.Apply(Change.SetCurrent, 1.5f);

        sut.AbsorbDamage(4, ignoreShields: false);

        sut.Shields!.CurrentAmount.Should().Be(0);
        sut.Health!.CurrentAmount.Should().Be(8, "2.5 is passed on and rounded down");
    }

    [Theory]
    [InlineData(2, 4, 2)] // a grenade still reaches the ring around it
    [InlineData(1, 1, 1)]
    [InlineData(1, 6, 3)]
    public void AttackDistance_ShouldNotGoBelowItsMinimumDistance(int minimum, int maximum, int lowered)
    {
        var sut = Create(new Data.AttackStat("Throw", 1, AttackType.Ranged, minimum, maximum)).RangedAttack!;
        var subtract = new AttackModification(Change.SubtractMax, 3, AttackType.Ranged, AttackAttribute.MaxDistance);

        sut.Apply(subtract, applyToBaseValue: false);
        (sut.MinimumDistance, sut.MaximumDistance).Should().Be((minimum, lowered));

        sut.Remove(subtract);
        sut.MaximumDistance.Should().Be(maximum);

        sut.Apply(subtract, applyToBaseValue: true);
        sut.MaximumDistance.Should().Be(lowered);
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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MovementGivenForATime_ShouldBeSpentAsTheRest_AlsoWhenItWasThereAsMovementWasRestored(bool isThereBefore)
    {
        var sut = Create(Combat(StatType.Movement, 3, allowsOverflow: true)).Combat.Single();
        var most = new StatModification(Change.AddMax, 2, StatType.Movement);
        var left = new StatModification(Change.AddCurrent, 2, StatType.Movement);
        void Give()
        {
            sut.Apply(most, false);
            sut.Apply(left, false);
        }

        if (isThereBefore)
            Give();
        sut.Apply(Change.SetCurrent, sut.MaxAmount + MovementRules.SearchIncrement);
        if (isThereBefore is false)
            Give();

        sut.CurrentAmount.Should().Be(5.5f);
        sut.Apply(Change.SubtractCurrent, 1);
        sut.CurrentAmount.Should().Be(4.5f);
        sut.Apply(Change.SubtractCurrent, 4);
        sut.CurrentAmount.Should().Be(0.5f, "more than its lasting movement is spent");
        sut.Apply(Change.SubtractCurrent, 1);
        sut.CurrentAmount.Should().Be(0);

        sut.Remove(most);
        sut.Remove(left);
        sut.CurrentAmount.Should().Be(0, "nothing comes back as it goes");
        sut.Apply(Change.SetCurrent, sut.MaxAmount + MovementRules.SearchIncrement);
        sut.CurrentAmount.Should().Be(3.5f);
    }
}
