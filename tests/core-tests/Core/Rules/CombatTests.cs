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
    public void Attack_ShouldUseTheAttackersAction_ButNotHitATargetBeingDestroyed()
    {
        var attacker = PlacedUnit(CoreTestData.Uee, meleeAttack: 3);
        var target = PlacedUnit(CoreTestData.Revelators);
        target.Destroy(null);

        Sut.Apply(new EntityAttackedEvent
        {
            SourceId = attacker.InstanceId, TargetId = target.InstanceId, AttackType = AttackType.Melee
        }, Host);

        attacker.ActionEconomy.CanMeleeAttack.Should().BeFalse("its on-hit effects may have destroyed the target");
        target.Stats.Health!.CurrentAmount.Should().Be(target.Stats.Health.MaxAmount);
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
            .Be("This unit has no action for a melee attack.");
    }

    // On the low ground at (3, 2), one tile on the step at (3, 3)   On the step at (3, 3), the other tiles low
    //   0123456                                                      0123456
    // 2 ___uue_                                                      _______
    // 3 _oX/u__                                                      _oX/u__
    // 4 _______                                                      ___uue_
    // o: the rampart's high ground (X: the enemy on it at (2, 3)), /: the one-step ascendable, u: the 2x2 unit,
    // e: the enemy on the low ground

    [Fact]
    public void ALargerUnit_OnTheLowGround_PartlyOnAnAscendableStep_ShouldMeleeBothLevels()
    {
        var (enemyOnHighGround, _) = RampartWithAStep();
        var unit = LargeUnit(CoreTestData.Uee, at: new Vector2Int(3, 2));
        var enemyOnLowGround = PlacedUnit(CoreTestData.Revelators, at: new Vector2Int(5, 2));

        unit.IsPointOnHighGround.Should().BeFalse();
        Sut.Combat.IsInRange(unit, enemyOnLowGround, AttackType.Melee).Should().BeTrue("it stands on the low ground");
        Sut.Combat.IsInRange(unit, enemyOnHighGround, AttackType.Melee).Should()
            .BeTrue("its tile on the step is connected to the rampart's high ground next to it");
    }

    [Fact]
    public void ALargerUnit_OnAnAscendableStep_PartlyOnTheLowGround_ShouldMeleeBothLevels()
    {
        var (enemyOnHighGround, step) = RampartWithAStep();
        var unit = LargeUnit(CoreTestData.Uee, at: step.PrimaryPosition, onHighGround: true);
        var enemyOnLowGround = PlacedUnit(CoreTestData.Revelators, at: new Vector2Int(5, 4));

        unit.IsPointOnHighGround.Should().BeTrue();
        Sut.Combat.IsInRange(unit, enemyOnHighGround, AttackType.Melee).Should().BeTrue("it stands on the high ground");
        Sut.Combat.IsInRange(unit, enemyOnLowGround, AttackType.Melee).Should()
            .BeTrue("its tiles on the low ground are next to it, and the step is connected to the low ground");
    }

    [Fact]
    public void AUnitOnHighGroundWithoutAPathDown_ShouldNotMeleeTheLowGroundNextToIt_NorBeMeleedFromThere()
    {
        HighGroundStructure(new Vector2Int(2, 2), new Vector2Int(2, 2), ascendable: false);
        var unit = PlacedUnit(CoreTestData.Uee, meleeAttack: 2, at: new Vector2Int(2, 2), onHighGround: true);
        var enemy = PlacedUnit(CoreTestData.Revelators, meleeAttack: 2, at: new Vector2Int(1, 2));

        Sut.Combat.IsInRange(unit, enemy, AttackType.Melee).Should()
            .BeFalse("the high ground has no path down to the enemy next to it");
        Sut.Combat.IsInRange(enemy, unit, AttackType.Melee).Should().BeFalse("nor a path up for the enemy");
    }

    [Fact]
    public void ALargerUnitOnHighGroundWithoutAPathDown_ShouldNotMeleeTheLowGroundNextToIt_NorBeMeleedFromThere()
    {
        HighGroundStructure(new Vector2Int(2, 2), new Vector2Int(2, 2), ascendable: false);
        var unit = LargeUnit(CoreTestData.Uee, at: new Vector2Int(2, 2), onHighGround: true);
        var enemy = PlacedUnit(CoreTestData.Revelators, meleeAttack: 2, at: new Vector2Int(4, 3));

        Sut.Combat.IsInRange(unit, enemy, AttackType.Melee).Should()
            .BeFalse("all its tiles are on the high ground, which has no path down");
        Sut.Combat.IsInRange(enemy, unit, AttackType.Melee).Should().BeFalse("nor a path up for the enemy");
    }

    // A melee attack of distance 2 from (0, 2) to the enemy at (2, 2), past a column at (1, 1) to (1, 3):
    //   0123
    // 1 _c__
    // 2 acE_
    // 3 _c__

    [Theory]
    [InlineData("nothing", true)]
    [InlineData("allies", true)]
    [InlineData("enemies", false)]
    [InlineData("a structure", false)]
    public void ALongerMeleeAttack_ShouldReachOnlyThroughWhatItsTeamCanPass(string column, bool reaches)
    {
        var attacker = PlacedUnit(CoreTestData.Uee, meleeAttack: 2, at: new Vector2Int(0, 2), meleeDistance: 2);
        var target = PlacedUnit(CoreTestData.Revelators, at: new Vector2Int(2, 2));
        var columnPositions = new[] { new Vector2Int(1, 1), new Vector2Int(1, 2), new Vector2Int(1, 3) };
        switch (column)
        {
            case "allies":
                foreach (var position in columnPositions)
                    PlacedUnit(CoreTestData.Uee, at: position);
                break;
            case "enemies":
                foreach (var position in columnPositions)
                    PlacedUnit(CoreTestData.Revelators, at: position);
                break;
            case "a structure":
                ReadyActor(TestBlueprints.Structure("test-wall", size: new Vector2Int(1, 3)), CoreTestData.Uee,
                    columnPositions[0]);
                break;
        }

        Sut.Combat.IsInRange(attacker, target, AttackType.Melee).Should().Be(reaches, $"past {column}");
    }

    /// <summary>
    /// A 2×1 rampart of high ground at (1, 3) with an enemy on its tile at (2, 3), and a one-step ascendable at
    /// (3, 3) next to it.
    /// </summary>
    private (LowAgeCore.Unit EnemyOnHighGround, LowAgeCore.Structure Step) RampartWithAStep()
    {
        HighGroundStructure(new Vector2Int(1, 3), new Vector2Int(2, 1), ascendable: false);
        var step = HighGroundStructure(new Vector2Int(3, 3), Vector2Int.One, ascendable: true);
        var enemy = PlacedUnit(CoreTestData.Revelators, at: new Vector2Int(2, 3), onHighGround: true);
        return (enemy, step);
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
