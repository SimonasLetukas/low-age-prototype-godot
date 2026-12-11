using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core.Rules;

using Game = LowAgeCore.Game;

/// <summary>
/// Attacks: validating and requesting them, applying confirmed ones, attack target tiles.
/// </summary>
public class CombatTests : GameTestBed
{
    [Fact]
    public void Attack_ShouldUseTheAttackersActionAndDamageTheTarget()
    {
        var attacker = PlacedUnit(CoreTestData.Uee, meleeAttack: 3);
        var target = PlacedUnit(CoreTestData.Revelators);

        Sut.Apply(new EntityAttackedEvent
        {
            SourceId = attacker.InstanceId, TargetId = target.InstanceId, AttackType = AttackType.Melee
        }, Host).Should().BeTrue();

        target.Stats.Health!.CurrentAmount.Should().Be(7);
        attacker.ActionEconomy.CanMeleeAttack.Should().BeFalse();
    }

    [Fact]
    public void Attack_ShouldBeIgnored_WhenTheTargetIsBeingDestroyed()
    {
        var attacker = PlacedUnit(CoreTestData.Uee, meleeAttack: 3);
        var target = PlacedUnit(CoreTestData.Revelators);
        target.Destroy(null);

        Sut.Apply(new EntityAttackedEvent
        {
            SourceId = attacker.InstanceId, TargetId = target.InstanceId, AttackType = AttackType.Melee
        }, Host);

        attacker.ActionEconomy.CanMeleeAttack.Should().BeTrue();
    }

    [Fact]
    public void RequestAttack_ShouldRequestAValidAttack_AndRejectOtherTurns_SameTeam_OutOfRangeOrMissingActions()
    {
        var attacker = PlacedUnit(CoreTestData.Uee, meleeAttack: 3, at: new Vector2Int(2, 2));
        var enemy = PlacedUnit(CoreTestData.Revelators, at: new Vector2Int(3, 2));
        var farEnemy = PlacedUnit(CoreTestData.Revelators, at: new Vector2Int(6, 6));
        var ally = PlacedUnit(CoreTestData.Uee, at: new Vector2Int(2, 3));
        var requested = new List<IGameEvent>();
        Sut.EventRequested += requested.Add;

        Sut.LocalPlayer!.RequestAttack(attacker, enemy, AttackType.Melee).Message.Should().Be("It is not your turn!");
        StartActionOf(attacker);
        foreach (var target in new[] { enemy, farEnemy }) // the player sees them (these test units have no vision)
            Sut.Map!.Grid.GetTile(target.PrimaryPosition, false)!.AddVisibleTo(CoreTestData.Uee);
        Sut.LocalPlayer.RequestAttack(attacker, ally, AttackType.Melee).Message.Should()
            .Be("Target cannot be on the same team!");
        Sut.LocalPlayer.RequestAttack(attacker, farEnemy, AttackType.Melee).Message.Should()
            .Be("Invalid attack target.");
        Sut.LocalPlayer.RequestAttack(attacker, enemy, AttackType.Ranged).Message.Should()
            .Be("Invalid attack target.", "it has no ranged attack, so nothing is in its range");
        requested.Should().BeEmpty();

        Sut.LocalPlayer.RequestAttack(attacker, enemy, AttackType.Melee).IsValid.Should().BeTrue();
        requested.Should().ContainSingle().Which.Should().BeOfType<EntityAttackedEvent>()
            .Which.Should().Match<EntityAttackedEvent>(e => e.SourceId == attacker.InstanceId 
                && e.TargetId == enemy.InstanceId && e.AttackType.Equals(AttackType.Melee));

        Sut.Apply((EntityAttackedEvent)requested.Single(), Host);
        Sut.LocalPlayer.RequestAttack(attacker, enemy, AttackType.Melee).Message.Should()
            .Be($"This unit has no action for a {AttackType.Melee} attack.");
    }

    [Fact]
    public void AttackTargetTiles_ShouldBeTheTilesWithinTheAttacksDistance()
    {
        var attacker = PlacedUnit(CoreTestData.Uee, meleeAttack: 3);

        var melee = attacker.GetAttackTargetTiles(AttackType.Melee, Sut.Map!);
        var ranged = attacker.GetAttackTargetTiles(AttackType.Ranged, Sut.Map!);

        melee.Select(tile => tile.Position).Should().BeEquivalentTo(
            [new Vector2Int(1, 0), new Vector2Int(0, 1), new Vector2Int(1, 1)], "its own tile is not a target");
        ranged.Should().BeEmpty("it has no ranged attack");
    }
}
