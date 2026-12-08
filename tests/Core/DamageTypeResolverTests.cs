using FluentAssertions;
using LowAgeData.Domain.Common;

namespace LowAgeTests.Core;

public class DamageTypeResolverTests
{
    private readonly List<string> _calls = [];

    private (int Amount, DamageType Type) Resolve(int damage, DamageType type) => DamageTypeResolver.Resolve(
        damage, type,
        attackType =>
        {
            _calls.Add($"source {attackType}");
            return attackType.Equals(AttackType.Melee) ? 10 : 20;
        },
        attackType =>
        {
            _calls.Add($"target {attackType}");
            return attackType.Equals(AttackType.Melee) ? 3 : 4;
        });

    public static IEnumerable<object[]> Cases() =>
    [
        [DamageType.Melee, 5, DamageType.Melee],
        [DamageType.Ranged, 5, DamageType.Ranged],
        [DamageType.Pure, 5, DamageType.Pure],
        [DamageType.CurrentMelee, 15, DamageType.Melee],
        [DamageType.CurrentRanged, 25, DamageType.Ranged],
        [DamageType.OverrideMelee, 10, DamageType.Melee],
        [DamageType.OverrideRanged, 20, DamageType.Ranged],
        [DamageType.TargetMelee, 3, DamageType.Melee],
        [DamageType.TargetRanged, 4, DamageType.Ranged],
    ];

    [Theory]
    [MemberData(nameof(Cases))]
    public void Resolve_ShouldMapToMeleeRangedOrPure(DamageType type, int expectedAmount, DamageType expectedType)
    {
        Resolve(5, type).Should().Be((expectedAmount, expectedType));
    }

    [Fact]
    public void Resolve_ShouldOnlyAskForAttackDamage_WhenTheTypeNeedsIt()
    {
        Resolve(5, DamageType.Melee);
        _calls.Should().BeEmpty();

        Resolve(5, DamageType.CurrentRanged);
        Resolve(5, DamageType.TargetMelee);
        _calls.Should().Equal("source AttackType.Ranged", "target AttackType.Melee");
    }
}
