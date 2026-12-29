using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core;

/// <summary>
/// The core actor damage pipeline: attacks, damage types, interception, armour, shields, health and destruction.
/// </summary>
public class DamagePipelineTests
{
    private static readonly BehaviourId InterceptorId = new("test-interceptor");

    private static LowAgeCore.Unit Actor(Player player, int health, int meleeAttack = 0, int meleeArmour = 0,
        int shields = 0)
    {
        List<Data.Stat> stats =
        [
            new Data.CombatStat(health, true, StatType.Health),
            new Data.CombatStat(shields, true, StatType.Shields),
            new Data.CombatStat(meleeArmour, false, StatType.MeleeArmour),
        ];
        if (meleeAttack > 0)
            stats.Add(new Data.AttackStat("Claw", meleeAttack, AttackType.Melee, 1, 1));

        var unitBlueprint = new Data.Unit(new UnitId("test-unit"), "test-unit", "", stats,
            FactionId.Uee, [], [], 1);
        return new LowAgeCore.Unit(unitBlueprint, player, Guid.NewGuid());
    }

    [Fact]
    public void Attack_ShouldBeReducedByArmour_AndTakenFromShieldsFirst()
    {
        var attacker = Actor(CoreTestData.Uee, 10, meleeAttack: 6);
        var target = Actor(CoreTestData.Revelators, 10, meleeArmour: 2, shields: 3);

        target.Vitals.ReceiveAttack(attacker, AttackType.Melee, false);

        target.Stats.Shields!.CurrentAmount.Should().Be(0);
        target.Stats.Health!.CurrentAmount.Should().Be(9, "6 - 2 armour = 4: 3 on shields, 1 on health");
    }

    [Fact]
    public void Attack_ShouldDestroyTheTarget_WhenItsHealthIsGone_AndNotifyTheDamage()
    {
        var attacker = Actor(CoreTestData.Uee, 10, meleeAttack: 5);
        var target = Actor(CoreTestData.Revelators, 4);
        var log = new List<string>();
        target.Vitals.RawDamageDone += (_, _, amount, type) => log.Add($"raw {amount} {type}");
        target.Vitals.FinalDamageDone += (_, _, amount, _) => log.Add($"final {amount}");
        target.Destroyed += (_, source, _) => log.Add($"destroyed by {(source == attacker ? "attacker" : "?")}");

        target.Vitals.ReceiveAttack(attacker, AttackType.Melee, false);

        log.Should().Equal("raw 5 DamageType.Melee", "final 4", "destroyed by attacker");
        target.Lifecycle.IsBeingDestroyed.Should().BeTrue();
    }

    [Fact]
    public void Simulation_ShouldTellLethality_WithoutChangingVitals()
    {
        var attacker = Actor(CoreTestData.Uee, 10, meleeAttack: 5);
        var target = Actor(CoreTestData.Revelators, 5);

        target.Vitals.ReceiveAttack(attacker, AttackType.Melee, true).Should().Be((5, true));
        target.Stats.Health!.CurrentAmount.Should().Be(5);
        target.Lifecycle.IsBeingDestroyed.Should().BeFalse();
    }

    [Fact]
    public void Interception_ShouldReplaceTheDamage_AndEndTheBehaviourAfterItsLastUse()
    {
        var attacker = Actor(CoreTestData.Uee, 10, meleeAttack: 6);
        var target = Actor(CoreTestData.Revelators, 10);
        var interceptor = new LowAgeCore.InterceptDamage(new Data.InterceptDamage(InterceptorId, "", "",
            Data.EndsAt.Death, numberOfInterceptions: 1, interceptedDamageTypes: [DamageType.Melee],
            amountDealtInstead: new Data.Amount(1)));
        var ended = 0;
        interceptor.Ended += _ => ended++;
        target.ApplyBehaviour(interceptor, null, true);

        target.Vitals.ReceiveAttack(attacker, AttackType.Melee, false);

        target.Stats.Health!.CurrentAmount.Should().Be(9, "the interception dealt 1 instead of 6");
        ended.Should().Be(1);
        target.Behaviours.Should().BeEmpty("the behaviour ended itself after its last interception");

        target.Vitals.ReceiveAttack(attacker, AttackType.Melee, false);
        target.Stats.Health!.CurrentAmount.Should().Be(3);
    }

    [Fact]
    public void Preview_ShouldShowTheInterceptedDamage_AndLeaveTheInterceptionsAsTheyWere()
    {
        var attacker = Actor(CoreTestData.Uee, 10, meleeAttack: 6);
        var target = Actor(CoreTestData.Revelators, 10);
        var interceptor = new LowAgeCore.InterceptDamage(new Data.InterceptDamage(InterceptorId, "", "",
            Data.EndsAt.Death, numberOfInterceptions: 1, interceptedDamageTypes: [DamageType.Melee],
            amountDealtInstead: new Data.Amount(1)));
        var ended = 0;
        interceptor.Ended += _ => ended++;
        target.ApplyBehaviour(interceptor, null, true);

        target.Vitals.ReceiveAttack(attacker, AttackType.Melee, true).Should().Be((1, false));

        interceptor.InterceptionsLeft.Should().Be(1, "a preview gives back what it used (it ran only on this peer)");
        ended.Should().Be(0);
        target.Behaviours.Should().ContainSingle();
    }

    [Fact]
    public void ReceiveDamage_ShouldResolveSpecialTypes_WithTheSourcesAttack()
    {
        var source = Actor(CoreTestData.Uee, 10, meleeAttack: 4);
        var target = Actor(CoreTestData.Revelators, 10);

        target.Vitals.ReceiveDamage(source, 1, DamageType.CurrentMelee, false, false, false);

        target.Stats.Health!.CurrentAmount.Should().Be(5, "1 + the source's melee attack of 4");
    }

    [Fact]
    public void ReceiveDamage_ShouldNotifyTheInterceptedDamage_AfterArmour()
    {
        var source = Actor(CoreTestData.Uee, 10);
        var target = Actor(CoreTestData.Revelators, 20, meleeArmour: 1);
        target.ApplyBehaviour(DoubleDamage(), null, true);
        var log = NotificationsOf(target);

        target.Vitals.ReceiveDamage(source, 3, DamageType.Melee, false, false, false);

        target.Stats.Health!.CurrentAmount.Should().Be(15, "3 doubled is 6, less 1 armour");
        log.Should().Equal("raw 6 DamageType.Melee", "final 5");
    }

    [Fact]
    public void Attack_ShouldNotifyTheInterceptedDamage_AfterArmour()
    {
        var attacker = Actor(CoreTestData.Uee, 10, meleeAttack: 3);
        var target = Actor(CoreTestData.Revelators, 20, meleeArmour: 1);
        target.ApplyBehaviour(DoubleDamage(), null, true);
        var log = NotificationsOf(target);

        target.Vitals.ReceiveAttack(attacker, AttackType.Melee, false);

        target.Stats.Health!.CurrentAmount.Should().Be(15);
        log.Should().Equal("raw 6 DamageType.Melee", "final 5");
    }

    [Fact]
    public void ReceiveDamage_ShouldNotifyOnlyTheDamageDealt_NotTheAttackThatSizesASpecialType()
    {
        var source = Actor(CoreTestData.Uee, 10, meleeAttack: 4);
        var target = Actor(CoreTestData.Revelators, 10);
        var log = NotificationsOf(target);

        target.Vitals.ReceiveDamage(source, 1, DamageType.CurrentMelee, false, false, false);

        log.Should().Equal("raw 5 DamageType.Melee", "final 5");
    }

    [Fact]
    public void ReceiveDamage_OfASpecialType_ShouldUseOneInterception()
    {
        var source = Actor(CoreTestData.Uee, 10, meleeAttack: 4);
        var target = Actor(CoreTestData.Revelators, 10);
        var ward = new LowAgeCore.InterceptDamage(new Data.InterceptDamage(InterceptorId, "", "",
            Data.EndsAt.Death, numberOfInterceptions: 2, interceptedDamageTypes: [DamageType.Melee],
            amountDealtInstead: new Data.Amount(1)));
        target.ApplyBehaviour(ward, null, true);

        target.Vitals.ReceiveDamage(source, 1, DamageType.CurrentMelee, false, false, false);

        target.Stats.Health!.CurrentAmount.Should().Be(9, "the ward dealt 1 instead of 1 + 4");
        ward.InterceptionsLeft.Should().Be(1, "sizing the special type with the source's attack intercepts nothing");
    }

    [Fact]
    public void ReceiveDamage_OfASpecialType_ShouldBeInterceptedAndArmouredOnce()
    {
        var source = Actor(CoreTestData.Uee, 10, meleeAttack: 4);
        var target = Actor(CoreTestData.Revelators, 20, meleeArmour: 1);
        target.ApplyBehaviour(DoubleDamage(), null, true);
        var log = NotificationsOf(target);

        target.Vitals.ReceiveDamage(source, 1, DamageType.CurrentMelee, false, false, false);

        target.Stats.Health!.CurrentAmount.Should().Be(11, "1 + 4 doubled is 10, less 1 armour");
        log.Should().Equal("raw 10 DamageType.Melee", "final 9");
    }

    [Fact]
    public void ReceiveDamage_ShouldNotifyAtMostTheVitalsLeft()
    {
        var source = Actor(CoreTestData.Uee, 10);
        var target = Actor(CoreTestData.Revelators, 4);
        target.ApplyBehaviour(DoubleDamage(), null, true);
        var log = NotificationsOf(target);

        target.Vitals.ReceiveDamage(source, 3, DamageType.Pure, false, false, false);

        log.Should().Equal("raw 6 DamageType.Pure", "final 4");
    }

    private static LowAgeCore.InterceptDamage DoubleDamage() => new(new Data.InterceptDamage(InterceptorId, "", "",
        Data.EndsAt.Death, amountDealtInstead: new Data.Amount(0, 2)));

    private static List<string> NotificationsOf(LowAgeCore.Actor target)
    {
        var log = new List<string>();
        target.Vitals.RawDamageDone += (_, _, amount, type) => log.Add($"raw {amount} {type}");
        target.Vitals.FinalDamageDone += (_, _, amount, _) => log.Add($"final {amount}");
        return log;
    }
}
