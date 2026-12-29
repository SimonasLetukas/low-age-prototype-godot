using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core;

using Game = LowAgeCore.Game;

/// <summary>
/// An attack whose modifications carry <see cref="AttackModificationFlag.IgnoreArmour"/> ignores its target's armour
/// against it, in its hit and its preview, not in the damage of what it sets off.
/// </summary>
public class IgnoreArmourTests
{
    private static readonly EffectId Splinter = new("test-splinter");
    private static readonly Data.Passive OnHit = new(new AbilityId("test-on-hit"), "", "",
        onHitEffects: [Splinter], onHitAttackTypes: [AttackType.Ranged]);
    private static readonly Data.Unit Attacker = TestBlueprints.Unit("test-attacker", meleeAttack: 4, rangedAttack: 5);
    private static readonly Data.Unit Splintering = TestBlueprints.Unit("test-splintering", rangedAttack: 5,
        abilities: [OnHit.Id]);
    private static readonly Data.Unit Armoured = new(new UnitId("test-armoured"), "", "",
    [
        new Data.CombatStat(20, true, StatType.Health), new Data.CombatStat(1, false, StatType.MeleeArmour),
        new Data.CombatStat(2, false, StatType.RangedArmour), new Data.CombatStat(3, true, StatType.Movement)
    ], FactionId.Revelators, [], [], 1);

    private static readonly Blueprint Content = new TestContent()
        .With(OnHit)
        .With(Attacker, Splintering, Armoured)
        .With(new Data.Damage(Splinter, DamageType.Ranged, new Data.Amount(3), target: Location.Entity))
        .Build();

    private static AttackModification Piercing(AttackType attackType)
        => new(attackType, [AttackModificationFlag.IgnoreArmour]);

    private readonly Game _game = new(Content, [CoreTestData.Uee, CoreTestData.Revelators], CoreTestData.Uee);

    public IgnoreArmourTests()
    {
        _game.CreateMap(new Vector2Int(4, 4), new FakeMapView()).Initialize(IterateVector2Int
            .Positions(new Vector2Int(4, 4)).Select(position => (position, TileId.Grass)).ToList());
    }

    private LowAgeCore.Actor Placed(Data.Unit blueprint, Player player, Vector2Int at)
    {
        var actor = (LowAgeCore.Actor)_game.CreateEntity(blueprint, player, Guid.NewGuid(), []);
        actor.ForceCandidate(at, 1);
        actor.TryPlace();
        return actor;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnAttackIgnoringArmour_ShouldHitWithoutTheTargetsArmour_AsPreviewed(bool toBaseValue)
    {
        var attacker = Placed(Attacker, CoreTestData.Uee, Vector2Int.Zero);
        var target = Placed(Armoured, CoreTestData.Revelators, new Vector2Int(1, 0));
        attacker.Stats.RangedAttack!.Apply(Piercing(AttackType.Ranged), toBaseValue);

        attacker.Stats.RangedAttack.IgnoresArmour.Should().BeTrue();
        target.Vitals.ReceiveAttack(attacker, AttackType.Ranged, true).Damage.Should().Be(5, "previewed without its armour");
        target.Vitals.ReceiveAttack(attacker, AttackType.Ranged, false);
        target.Stats.Health!.CurrentAmount.Should().Be(20 - 5);
    }

    [Fact]
    public void WithoutIt_TheTargetsArmourShouldApply_AndOnlyToTheModifiedAttackType()
    {
        var attacker = Placed(Attacker, CoreTestData.Uee, Vector2Int.Zero);
        var target = Placed(Armoured, CoreTestData.Revelators, new Vector2Int(1, 0));

        target.Vitals.ReceiveAttack(attacker, AttackType.Ranged, true).Damage.Should().Be(5 - 2);
        attacker.Stats.RangedAttack!.Apply(Piercing(AttackType.Ranged), false);

        attacker.Stats.MeleeAttack!.IgnoresArmour.Should().BeFalse();
        target.Vitals.ReceiveAttack(attacker, AttackType.Melee, true).Damage.Should().Be(4 - 1, "the melee attack keeps it");
    }

    [Fact]
    public void ATemporaryModificationRemoved_ShouldLetTheArmourApplyAgain()
    {
        var attacker = Placed(Attacker, CoreTestData.Uee, Vector2Int.Zero);
        var target = Placed(Armoured, CoreTestData.Revelators, new Vector2Int(1, 0));
        var piercing = Piercing(AttackType.Ranged);
        attacker.Stats.RangedAttack!.Apply(piercing, false);

        attacker.Stats.RangedAttack.Remove(piercing);

        attacker.Stats.RangedAttack.IgnoresArmour.Should().BeFalse();
        target.Vitals.ReceiveAttack(attacker, AttackType.Ranged, true).Damage.Should().Be(5 - 2);
    }

    [Fact]
    public void TheDamageOfWhatTheAttackSetsOff_ShouldKeepTheTargetsArmour()
    {
        var attacker = Placed(Splintering, CoreTestData.Uee, Vector2Int.Zero);
        var target = Placed(Armoured, CoreTestData.Revelators, new Vector2Int(1, 0));
        attacker.Stats.RangedAttack!.Apply(Piercing(AttackType.Ranged), false);

        target.Vitals.ReceiveAttack(attacker, AttackType.Ranged, true).Damage.Should().Be(5 + (3 - 2),
            "the attack without armour, its on-hit damage by its own flag");
    }
}
