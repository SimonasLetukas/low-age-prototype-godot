using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core;

using Game = LowAgeCore.Game;

/// <summary>
/// Attack previews include the damage of the attacker's on-hit passives and of the target's reactions to being attacked,
/// computed by the core actor.
/// </summary>
public class AttackPreviewTests
{
    private static readonly EffectId Hit = new("test-preview-hit");
    private static readonly Data.Passive OnHit = new(new AbilityId("test-on-hit"), "", "",
        onHitEffects: [Hit], onHitAttackTypes: [AttackType.Melee]);
    private static readonly Data.Unit Attacker = TestBlueprints.Unit("test-attacker", meleeAttack: 3,
        abilities: [OnHit.Id]);
    private static readonly Data.Unit Target = TestBlueprints.Unit("test-target", health: 5);
    private static readonly Data.Unit Plain = TestBlueprints.Unit("test-plain", meleeAttack: 3);
    private static readonly Data.Unit Sturdy = TestBlueprints.Unit("test-sturdy", health: 10);

    private static readonly EffectId Burst = new("test-burst");
    private static readonly EffectId BurstDamage = new("test-burst-damage");
    private static readonly EffectId Brand = new("test-brand");

    /// <summary>When its owner is attacked, a burst on its tiles hurts every unit there (its owner).</summary>
    private static readonly Data.Buff Branded = new(new BehaviourId("test-branded"), "", "", endsAt: Data.EndsAt.Death,
        triggers: [new Trigger(Event.EntityIsAttacked)], conditionalEffects: [Burst]);

    private static readonly Blueprint Content = new TestContent()
        .With(OnHit)
        .With(Attacker, Target)
        .With(new Data.Damage(Hit, DamageType.Melee, new Data.Amount(2), target: Location.Entity))
        .With(Plain, Sturdy)
        .With(Branded)
        .With(new Data.ApplyBehaviour(Brand, [Branded.Id], target: Location.Entity),
            new Data.Search(Burst, new Circle(0, -1), SearchHeight.All, [new SpecificFlag(FilterFlag.Unit)],
                effects: [BurstDamage], target: Location.Self),
            new Data.Damage(BurstDamage, DamageType.Pure, new Data.Amount(2), areaOfEffect: true))
        .Build();

    private readonly Game _game = new(Content, [CoreTestData.Uee, CoreTestData.Revelators], CoreTestData.Uee);

    public AttackPreviewTests()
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

    [Fact]
    public void Preview_ShouldInclude_TheOnHitDamageOfTheAttackersPassives_ForItsAttackTypes()
    {
        var attacker = Placed(Attacker, CoreTestData.Uee, Vector2Int.Zero);
        var target = Placed(Target, CoreTestData.Revelators, new Vector2Int(1, 0));

        attacker.SimulateOnHitDamage(AttackType.Melee, target).Should().Be(2);
        attacker.SimulateOnHitDamage(AttackType.Ranged, target).Should().Be(0);
        target.Vitals.ReceiveAttack(attacker, AttackType.Melee, true).Should().Be((5, true), "3 attack + 2 on hit");
        target.Stats.Health!.CurrentAmount.Should().Be(5);
    }

    [Fact]
    public void Preview_ShouldInclude_TheDamageOfTheTargetsReactionToTheAttack_ThroughAnyChain()
    {
        var attacker = Placed(Plain, CoreTestData.Uee, Vector2Int.Zero);
        var target = Placed(Sturdy, CoreTestData.Revelators, new Vector2Int(1, 0));
        var brand = new LowAgeCore.EffectChain(_game.Effects, Brand, [target], CoreTestData.Uee, attacker);
        brand.ValidateLast().IsValid.Should().BeTrue();
        brand.ExecuteLast();

        target.SimulateAttackedDamage(attacker, target, new DryRun()).Should().Be(2, "its reaction's burst hurts it");
        target.Vitals.ReceiveAttack(attacker, AttackType.Melee, true).Should().Be((5, false), "3 attack + 2 from the burst");
        target.Stats.Health!.CurrentAmount.Should().Be(10);
    }
}
