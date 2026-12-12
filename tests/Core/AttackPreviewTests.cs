using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core;

using Game = LowAgeCore.Game;

/// <summary>
/// Attack previews include the damage of the attacker's on-hit passives, computed by the core actor.
/// </summary>
public class AttackPreviewTests
{
    private static readonly EffectId Hit = new("test-preview-hit");
    private static readonly Data.Passive OnHit = new(new AbilityId("test-on-hit"), "", "", null,
        onHitEffects: [Hit], onHitAttackTypes: [AttackType.Melee]);
    private static readonly Data.Unit Attacker = TestBlueprints.Unit("test-attacker", meleeAttack: 3,
        abilities: [OnHit.Id]);
    private static readonly Data.Unit Target = TestBlueprints.Unit("test-target", health: 5);

    private static readonly Blueprint Content = new TestContent()
        .With(OnHit)
        .With(Attacker, Target)
        .With(new Data.Damage(Hit, DamageType.Melee, new Data.Amount(2), target: Location.Entity))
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
        target.ReceiveAttack(attacker, AttackType.Melee, true).Should().Be((5, true), "3 attack + 2 on hit");
        target.Stats.Health!.CurrentAmount.Should().Be(5);
    }
}
