using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core.Rules;

using Game = LowAgeCore.Game;

/// <summary>
/// Destroyed entities: their game work ending, leaving their tiles, dropping units off their high ground.
/// </summary>
[Collection(SharedRandomCollection.Name)]
public class DestructionTests : GameTestBed
{
    [Fact]
    public void Destroying_ShouldEndItsBehavioursWork_LeaveItsTiles_TheRegistry_AndTheGame()
    {
        var owner = PlacedUnit(CoreTestData.Uee);
        var extraAttack = new LowAgeCore.ExtraAttack(new Data.ExtraAttack(new BehaviourId("test-extra-attack"), "", 
            "", "", [AttackType.Ranged]));
        var rangedActions = owner.ActionEconomy.Config.MaxRangedAttackActions;
        owner.ApplyBehaviour(extraAttack, null, false);
        var origin = Sut.Map!.Grid.GetTile(Vector2Int.Zero, false)!;

        owner.Destroy(null);

        owner.ActionEconomy.Config.MaxRangedAttackActions.Should().Be(rangedActions, "the extra attack is revoked");
        origin.Occupants.Should().NotContain(owner);
        Sut.Entities.GetById(owner.InstanceId).Should().BeNull();
        owner.Movement.Apply(Change.SetCurrent, 0);
        Sut.Apply(new ActionPhaseStartedEvent { Turn = 1 }, Host);
        owner.Movement.CurrentAmount.Should().Be(0, "a destroyed unit no longer listens to the game");
    }

    [Fact]
    public void DestroyingHighGround_ShouldDropTheUnitsOnIt_WithFallDamage_BeforeTheHighGroundGoes()
    {
        var structure = Sut.Entities.Create(Big, CoreTestData.Uee, Guid.NewGuid());
        structure.ForceCandidate(new Vector2Int(1, 1), 1);
        structure.TryPlace();
        structure.ApplyBehaviour(new LowAgeCore.HighGround(new Data.HighGround(new BehaviourId("test-high-ground"), 
            "", "", "", [new HighGroundArea(new Area(Vector2Int.Zero, Vector2Int.One), new Vector2Int(0, 5))])), 
            null, false);
        var highGroundTile = Sut.Map!.Grid.GetTile(new Vector2Int(1, 1), true);
        highGroundTile.Should().NotBeNull();
        var unit = PlacedUnit(CoreTestData.Revelators, health: 10, at: new Vector2Int(1, 1), onHighGround: true);
        highGroundTile!.Occupants.Should().Contain(unit);
        View.Log.Clear();

        structure.Destroy(null);

        unit.IsOnHighGround.Should().BeFalse();
        unit.Stats.Health!.CurrentAmount.Should().Be(5, "the fall deals half its maximum vitals");
        Sut.Map.Grid.GetTile(new Vector2Int(1, 1), false)!.Occupants.Should().Contain(unit);
        View.Log.Should().Contain("dropped");
        Sut.Map.Grid.GetTile(new Vector2Int(1, 1), true).Should().BeNull("the high ground went after the drop");
    }
}
