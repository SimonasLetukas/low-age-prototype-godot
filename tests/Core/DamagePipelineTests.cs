using FluentAssertions;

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

        var blueprint = CoreTestData.Blueprint.Entities.Units.First();
        var unitBlueprint = new Data.Unit(new UnitId("test-unit"), blueprint.DisplayName, blueprint.Description,
            blueprint.Sprite!, blueprint.CenterOffset, stats, blueprint.OriginalFaction, blueprint.ActorAttributes,
            blueprint.Abilities, blueprint.Size);
        return new LowAgeCore.Unit(unitBlueprint, player, Guid.NewGuid());
    }

    [Fact]
    public void Attack_ShouldBeReducedByArmour_AndTakenFromShieldsFirst()
    {
        var attacker = Actor(CoreTestData.Uee, 10, meleeAttack: 6);
        var target = Actor(CoreTestData.Revelators, 10, meleeArmour: 2, shields: 3);

        target.ReceiveAttack(attacker, AttackType.Melee, false);

        target.Stats.Shields!.CurrentAmount.Should().Be(0);
        target.Stats.Health!.CurrentAmount.Should().Be(9, "6 - 2 armour = 4: 3 on shields, 1 on health");
    }

    [Fact]
    public void Attack_ShouldDestroyTheTarget_WhenItsHealthIsGone_AndNotifyTheDamage()
    {
        var attacker = Actor(CoreTestData.Uee, 10, meleeAttack: 5);
        var target = Actor(CoreTestData.Revelators, 4);
        var log = new List<string>();
        target.RawDamageDone += (_, _, amount, type) => log.Add($"raw {amount} {type}");
        target.FinalDamageDone += (_, _, amount, _) => log.Add($"final {amount}");
        target.Destroyed += (_, source, _) => log.Add($"destroyed by {(source == attacker ? "attacker" : "?")}");

        target.ReceiveAttack(attacker, AttackType.Melee, false);

        log.Should().Equal("raw 5 DamageType.Melee", "final 4", "destroyed by attacker");
        target.Lifecycle.IsBeingDestroyed.Should().BeTrue();
    }

    [Fact]
    public void Simulation_ShouldTellLethality_WithoutChangingVitals_IncludingOnHitDamage()
    {
        var attacker = Actor(CoreTestData.Uee, 10, meleeAttack: 3);
        var target = Actor(CoreTestData.Revelators, 5);
        attacker.SimulateOnHitDamage = (_, _) => 2;

        target.ReceiveAttack(attacker, AttackType.Melee, true).Should().Be((5, true));
        target.Stats.Health!.CurrentAmount.Should().Be(5);
        target.Lifecycle.IsBeingDestroyed.Should().BeFalse();
    }

    [Fact]
    public void Interception_ShouldReplaceTheDamage_AndEndTheBehaviourAfterItsLastUse()
    {
        var attacker = Actor(CoreTestData.Uee, 10, meleeAttack: 6);
        var target = Actor(CoreTestData.Revelators, 10);
        var interceptor = new LowAgeCore.InterceptDamage(new Data.InterceptDamage(InterceptorId, "", "", "",
            Data.EndsAt.Death, numberOfInterceptions: 1, interceptedDamageTypes: [DamageType.Melee],
            amountDealtInstead: new Data.Amount(1)));
        var ended = 0;
        interceptor.Ended += _ => ended++;
        target.ApplyBehaviour(interceptor, null, true);

        target.ReceiveAttack(attacker, AttackType.Melee, false);

        target.Stats.Health!.CurrentAmount.Should().Be(9, "the interception dealt 1 instead of 6");
        ended.Should().Be(1);
        target.Behaviours.Should().BeEmpty("the behaviour ended itself after its last interception");

        target.ReceiveAttack(attacker, AttackType.Melee, false);
        target.Stats.Health!.CurrentAmount.Should().Be(3);
    }

    [Fact]
    public void Interception_IsAlsoConsumedByASimulatedAttack_AsBefore()
    {
        var attacker = Actor(CoreTestData.Uee, 10, meleeAttack: 6);
        var target = Actor(CoreTestData.Revelators, 10);
        var interceptor = new LowAgeCore.InterceptDamage(new Data.InterceptDamage(InterceptorId, "", "", "",
            Data.EndsAt.Death, numberOfInterceptions: 2, interceptedDamageTypes: [DamageType.Melee]));
        target.ApplyBehaviour(interceptor, null, true);

        target.ReceiveAttack(attacker, AttackType.Melee, true);

        interceptor.InterceptionsLeft.Should().Be(1, "previews run the same pipeline (pre-existing behaviour)");
    }

    [Fact]
    public void ReceiveDamage_ShouldResolveSpecialTypes_WithTheSourcesAttack()
    {
        var source = Actor(CoreTestData.Uee, 10, meleeAttack: 4);
        var target = Actor(CoreTestData.Revelators, 10);

        target.ReceiveDamage(source, 1, DamageType.CurrentMelee, false, false, false);

        target.Stats.Health!.CurrentAmount.Should().Be(5, "1 + the source's melee attack of 4");
    }
}
