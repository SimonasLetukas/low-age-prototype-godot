using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core.Rules;

/// <summary>
/// What a player sees: their own entities, other entities on tiles they see, structures once seen; and that the local
/// player can only act on what they see.
/// </summary>
public class VisionTests : GameTestBed
{
    [Fact]
    public void Units_ShouldBeVisible_WhileOnATileThePlayerSees_AndStructures_OnceSeen()
    {
        var own = ReadyActor(Plain, CoreTestData.Uee, Vector2Int.Zero);
        var unit = PlacedUnit(CoreTestData.Revelators, at: new Vector2Int(2, 2));
        var far = PlacedUnit(CoreTestData.Revelators, at: new Vector2Int(7, 7));
        var structure = (LowAgeCore.Structure)Sut.CreateEntity(Small, CoreTestData.Revelators, Guid.NewGuid(), []);
        structure.ForceCandidate(new Vector2Int(3, 1), 1);
        structure.TryPlace();

        Sut.Vision.IsVisibleTo(unit, CoreTestData.Uee).Should().BeTrue();
        Sut.Vision.IsVisibleTo(structure, CoreTestData.Uee).Should().BeTrue();
        Sut.Vision.IsVisibleTo(far, CoreTestData.Uee).Should().BeFalse("it is outside the vision");

        Sut.Map!.UpdateVision([], View);

        Sut.Vision.IsVisibleTo(unit, CoreTestData.Uee).Should().BeFalse("nobody sees its tile anymore");
        Sut.Vision.IsVisibleTo(structure, CoreTestData.Uee).Should().BeTrue("players remember structures");
        Sut.Vision.IsVisibleTo(own, CoreTestData.Uee).Should().BeTrue("own entities are always visible");
    }

    [Fact]
    public void AnotherPlayersCandidate_ShouldNotBeVisible()
    {
        ReadyActor(Plain, CoreTestData.Uee, Vector2Int.Zero);
        var candidate = Sut.CreateEntity(Plain, CoreTestData.Revelators, Guid.NewGuid(), []);
        candidate.ForceCandidate(new Vector2Int(1, 1), 1);

        Sut.Vision.IsVisibleTo(candidate, CoreTestData.Uee).Should().BeFalse();
        Sut.Vision.IsVisibleTo(candidate, CoreTestData.Revelators).Should().BeTrue("its owner knows of it");
    }

    [Fact]
    public void Attacks_ShouldOnlyReachVisibleTargets()
    {
        var own = PlacedUnit(CoreTestData.Uee, meleeAttack: 3);
        var enemy = PlacedUnit(CoreTestData.Revelators, at: new Vector2Int(1, 0));
        StartActionOf(own);

        Sut.LocalPlayer!.RequestAttack(own, enemy, AttackType.Melee).Message.Should().Be("The target is not visible.");

        Sut.Map!.Grid.GetTile(enemy.PrimaryPosition, false)!.AddVisibleTo(CoreTestData.Uee);
        Sut.LocalPlayer.RequestAttack(own, enemy, AttackType.Melee).IsValid.Should().BeTrue();
    }
}
