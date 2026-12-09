using FluentAssertions;
using LowAgeData.Domain.Common;
using LowAgeData.Domain.Common.Flags;

namespace LowAgeTests.Core;

using Data = LowAgeData.Domain.Common;
using Amount = LowAgeCore.Common.Amount;

public class AmountTests
{
    private static ActorStats Wounded()
    {
        var stats = new ActorStats([
            new Data.CombatStat(10, true, StatType.Health),
            new Data.CombatStat(6, true, StatType.Shields)
        ]);
        stats.AbsorbDamage(9, ignoreShields: false); // shields 0, health 7
        return stats;
    }

    private static float Resolve(Data.Amount blueprint, float currentAmount = 0, ActorStats? stats = null)
        => new Amount(blueprint).Resolve(currentAmount, _ => stats);

    [Fact]
    public void Resolve_ShouldBeFlat_WithoutMultiplier()
    {
        Resolve(new Data.Amount(5), currentAmount: 100).Should().Be(5);
    }

    [Fact]
    public void Resolve_ShouldMultiplyTheInheritedAmount_ByDefault()
    {
        Resolve(new Data.Amount(1, multiplier: 0.5f), currentAmount: 8).Should().Be(5);
    }

    public static IEnumerable<object[]> Multipliers() =>
    [
        [AmountMultiplyOfFlag.Health, 7f],
        [AmountMultiplyOfFlag.Vitals, 7f],
        [AmountMultiplyOfFlag.MissingHealth, 3f],
        [AmountMultiplyOfFlag.MissingVitals, 9f],
    ];

    [Theory]
    [MemberData(nameof(Multipliers))]
    public void Resolve_ShouldMultiplyTheTargetActorsVitals(AmountMultiplyOfFlag of, float baseValue)
    {
        var blueprint = new Data.Amount(2, multiplier: 2, multiplierOf: of, multiplyTarget: Location.Entity);

        Resolve(blueprint, stats: Wounded()).Should().Be(2 + baseValue * 2);
    }

    [Fact]
    public void Resolve_ShouldIgnoreTheMultiplier_WhenTheTargetIsNoActor()
    {
        var blueprint = new Data.Amount(2, multiplier: 2, multiplierOf: AmountMultiplyOfFlag.Health,
            multiplyTarget: Location.Source);

        Resolve(blueprint, stats: null).Should().Be(2);
    }

    [Fact]
    public void Resolve_ShouldAskForTheMultipliersTargetLocation()
    {
        var asked = new List<Location>();
        var blueprint = new Data.Amount(0, multiplier: 1, multiplierOf: AmountMultiplyOfFlag.Health,
            multiplyTarget: Location.Origin);

        new Amount(blueprint).Resolve(0, location => { asked.Add(location); return null; });

        asked.Should().Equal(Location.Origin);
    }
}
