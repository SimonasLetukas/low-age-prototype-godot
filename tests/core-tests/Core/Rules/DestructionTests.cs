using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core.Rules;

using Game = LowAgeCore.Game;

/// <summary>
/// Destroyed entities: their game work ending, leaving their tiles, dropping units off their high ground.
/// </summary>
public class DestructionTests : GameTestBed
{
    [Fact]
    public void Destroying_ShouldEndItsBehavioursWork_LeaveItsTiles_TheRegistry_AndTheGame()
    {
        var owner = PlacedUnit(CoreTestData.Uee);
        var extraAttack = new LowAgeCore.ExtraAttack(new Data.ExtraAttack(new BehaviourId("test-extra-attack"), "", 
            "", [AttackType.Ranged]));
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
            "", "", [new Area(Vector2Int.Zero, Vector2Int.One)])), 
            null, false);
        var highGroundTile = Sut.Map!.Grid.GetTile(new Vector2Int(1, 1), true);
        highGroundTile.Should().NotBeNull();
        var unit = PlacedUnit(CoreTestData.Revelators, health: 10, at: new Vector2Int(1, 1), onHighGround: true);
        highGroundTile!.Occupants.Should().Contain(unit);
        View.Log.Clear();

        structure.Destroy(null);

        unit.IsPointOnHighGround.Should().BeFalse();
        unit.Stats.Health!.CurrentAmount.Should().Be(5, "the fall deals half its maximum vitals");
        Sut.Map.Grid.GetTile(new Vector2Int(1, 1), false)!.Occupants.Should().Contain(unit);
        View.Log.Should().Contain("dropped");
        Sut.Map.Grid.GetTile(new Vector2Int(1, 1), true).Should().BeNull("the high ground went after the drop");
    }

    /// <summary>
    /// A 4×2 structure (S) whose right half is walkable (W), with an unfinished building inside it (I), a finished one
    /// inside it (F) and an unfinished one beside it (O).
    /// <code>
    /// S S I F
    /// S S W W
    /// . . O .
    /// </code>
    /// </summary>
    private (LowAgeCore.Structure Around, LowAgeCore.Entity Inside, LowAgeCore.Entity Finished,
        LowAgeCore.Entity Beside) StructureWithABuildingInside()
    {
        var around = (LowAgeCore.Structure)ReadyActor(TestBlueprints.Structure("test-around", size: new Vector2Int(4, 2),
            abilities: [BuildSmall.Id], walkableAreas: [new Area(new Vector2Int(2, 0), new Vector2Int(2, 2))]),
            CoreTestData.Uee, new Vector2Int(1, 1));
        return (around, Placed([new Payment(ResourceId.Celestium, 4)], new Vector2Int(3, 1)),
            Placed([], new Vector2Int(4, 1)), Placed([new Payment(ResourceId.Celestium, 4)], new Vector2Int(3, 3)));

        LowAgeCore.Entity Placed(IList<Payment> cost, Vector2Int at)
        {
            var entity = Sut.CreateEntity(Small, CoreTestData.Uee, Guid.NewGuid(), cost);
            entity.ForceCandidate(at, 1);
            entity.TryPlace();
            entity.Lifecycle.IsCompleted.Should().Be(cost.Count == 0);
            return entity;
        }
    }

    [Fact]
    public void WhatIsntFinishedInsideAStructure_ShouldGoWithIt_AndNothingElse()
    {
        var (around, inside, finished, beside) = StructureWithABuildingInside();

        around.Destroy(null);

        Sut.Entities.GetById(inside.InstanceId).Should().BeNull("it was inside");
        Sut.Entities.GetById(finished.InstanceId).Should().Be(finished);
        Sut.Entities.GetById(beside.InstanceId).Should().Be(beside);
    }

    [Fact]
    public void WhatIsntFinishedInsideAStructure_ShouldStay_ForTheOneReplacingItWithTheSameBuild()
    {
        var (around, inside, _, _) = StructureWithABuildingInside();

        around.KeepWorkFor(around.Blueprint);
        around.Destroy(null, triggersOnDeathBehaviours: false);

        Sut.Entities.GetById(inside.InstanceId).Should().Be(inside);
    }
}
