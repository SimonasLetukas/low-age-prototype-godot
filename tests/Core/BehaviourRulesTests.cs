using FluentAssertions;
using LowAgeData.Domain.Behaviours;
using LowAgeData.Domain.Common;
using LowAgeData.Domain.Common.Modifications;
using LowAgeData.Domain.Resources;
using EndsAt = LowAgeData.Domain.Common.Durations.EndsAt;

namespace LowAgeTests.Core;

using Data = LowAgeData.Domain.Behaviours;
using Buff = LowAgeCore.Behaviours.Buff;
using ExtraAttack = LowAgeCore.Behaviours.ExtraAttack;
using Income = LowAgeCore.Behaviours.Income;
using InterceptDamage = LowAgeCore.Behaviours.InterceptDamage;
using Amount = LowAgeData.Domain.Common.Amount;

/// <summary>
/// Rules of the core behaviour subclasses (intercepting damage, buffs, extra attacks, income).
/// </summary>
public class BehaviourRulesTests
{
    private static readonly BehaviourId Id = new("test-behaviour");

    private static ActorStats Soldier() => new([
        new LowAgeData.Domain.Common.CombatStat(10, true, StatType.Health),
        new LowAgeData.Domain.Common.CombatStat(4, false, StatType.Vision),
        new LowAgeData.Domain.Common.AttackStat("Bow", 2, AttackType.Ranged, 2, 5)
    ]);

    private static InterceptDamage Interceptor(int interceptions, Amount? dealtInstead = null,
        DamageType? typeInstead = null) => new(new Data.InterceptDamage(Id, "", "", "", EndsAt.Death,
        numberOfInterceptions: interceptions, interceptedDamageTypes: [DamageType.Melee],
        amountDealtInstead: dealtInstead, damageTypeDealtInstead: typeInstead));

    [Fact]
    public void InterceptDamage_ShouldInterceptOnlyItsTypes_UntilUsedUp()
    {
        var sut = Interceptor(2);

        sut.CanIntercept(DamageType.Ranged).Should().BeFalse();
        sut.CanIntercept(DamageType.Melee).Should().BeTrue();

        sut.ConsumeInterception().Should().BeFalse();
        sut.ConsumeInterception().Should().BeTrue("the last interception ends the behaviour");
        sut.CanIntercept(DamageType.Melee).Should().BeFalse();
    }

    [Fact]
    public void InterceptDamage_ShouldReplaceTheDamage_WithTheAmountAndTypeDealtInstead()
    {
        Interceptor(1).GetDamageDealtInstead(7, DamageType.Melee, _ => null)
            .Should().Be((7, DamageType.Melee), "nothing is replaced without an amount dealt instead");

        Interceptor(1, new Amount(1, multiplier: 0.5f), DamageType.Pure)
            .GetDamageDealtInstead(7, DamageType.Melee, _ => null)
            .Should().Be((4, DamageType.Pure), "1 + 7 * 0.5 = 4.5, rounded half to even");
    }

    [Fact]
    public void InterceptDamage_HasMultiplication_WhenAnAmountIsMultiplied()
    {
        Interceptor(1).HasMultiplication().Should().BeFalse();
        Interceptor(1, new Amount(1, multiplier: 2)).HasMultiplication().Should().BeTrue();
    }

    [Fact]
    public void Buff_ShouldApplyAndRestoreTemporaryModifications_AndApplyFinalOnesPermanently()
    {
        var stats = Soldier();
        var sut = new Buff(new Data.Buff(Id, "", "", "",
            initialModifications: [new StatModification(Change.AddMax, 2, StatType.Vision)],
            finalModifications: [new AttackModification(Change.AddMax, 1, AttackType.Ranged,
                AttackAttribute.MaxDistance)],
            restoreChangesOnEnd: true));

        sut.ApplyInitialModifications(stats);
        stats.Vision!.MaxAmount.Should().Be(6);

        sut.RestoreInitialModifications(stats);
        stats.Vision!.MaxAmount.Should().Be(4);

        sut.ApplyFinalModifications(stats);
        stats.RangedAttack!.MaximumDistance.Should().Be(6);
        sut.RestoreInitialModifications(stats);
        stats.RangedAttack!.MaximumDistance.Should().Be(6, "final modifications are permanent");
    }

    [Fact]
    public void Buff_ShouldDoNothing_WithoutStats()
    {
        var sut = new Buff(new Data.Buff(Id, "", "", "",
            initialModifications: [new StatModification(Change.AddMax, 2, StatType.Vision)]));

        sut.Invoking(b => b.ApplyInitialModifications(null)).Should().NotThrow();
    }

    [Fact]
    public void ExtraAttack_ShouldGrantAndRevokeAttackActions()
    {
        var economy = new ActionEconomy();
        var before = (economy.Config.MaxMeleeAttackActions, economy.Config.MaxRangedAttackActions);
        var sut = new ExtraAttack(new Data.ExtraAttack(Id, "", "", "", [AttackType.Ranged]));

        sut.GrantTo(economy);
        economy.Config.MaxRangedAttackActions.Should().Be(before.MaxRangedAttackActions + 1);
        economy.Config.MaxMeleeAttackActions.Should().Be(before.MaxMeleeAttackActions);

        sut.RevokeFrom(economy);
        economy.Config.MaxRangedAttackActions.Should().Be(before.MaxRangedAttackActions);
    }

    [Fact]
    public void Income_ShouldCreateAProviderFromItsBlueprint()
    {
        var sut = new Income(new Data.Income(Id, "", "", "", [new ResourceModification(3, ResourceId.Scraps)],
            diminishingReturn: 2, cost: [new Payment(ResourceId.Celestium, 1)]));
        var providerId = Guid.NewGuid();
        var entityId = Guid.NewGuid();

        var provider = sut.CreateProvider(providerId, entityId, CoreTestData.Uee);

        provider.Id.Should().Be(providerId);
        provider.EntityId.Should().Be(entityId);
        provider.Player.Should().Be(CoreTestData.Uee);
        provider.ProviderType.Should().Be(Id);
        provider.ResourcesGained.Should().ContainSingle().Which.Should()
            .BeEquivalentTo(new Payment(ResourceId.Scraps, 3));
        provider.DiminishingReturn.Should().Be(2);
        provider.Cost.Should().ContainSingle().Which.Resource.Should().Be(ResourceId.Celestium);
    }
}
