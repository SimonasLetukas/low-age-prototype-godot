using FluentAssertions;
using LowAgeCommon;
using MultipurposePathfinding;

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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnEntityGivingVision_ShouldShowItToAllies_OnlyWhenItsFlagSaysSo(bool toAllies)
    {
        var (origin, ally, enemy) = (Player(1, team: 1), Player(2, team: 1), Player(3, team: 2));
        var flag = toAllies
            ? EntityModificationFlag.ProvidesVisionToOriginAllies
            : EntityModificationFlag.ProvidesVisionToOriginPlayer;
        var watched = new LowAgeCore.Buff(new Data.Buff(new BehaviourId("test-watched"), "", "",
            modificationFlags: [flag], endsAt: Data.EndsAt.Death));
        var seeing = PlacedUnit(CoreTestData.Revelators, at: Vector2Int.Zero);

        seeing.ApplyBehaviour(watched, new EffectChain(Sut.Effects, TeleportToHighGround.Id, [seeing], origin, seeing), false);

        seeing.GivesVisionTo(origin).Should().BeTrue();
        seeing.GivesVisionTo(ally).Should().Be(toAllies);
        seeing.GivesVisionTo(enemy).Should().BeFalse();

        static Player Player(int id, int team) => new()
        {
            Id = 100 + id, StableId = 100 + id, Name = "", Faction = FactionId.Uee, Team = new Team(10 + team),
            Ready = true
        };
    }

    [Fact]
    public void AnEntityGivingVision_ShouldShowWhatItSees_ToThePlayerWhoseEffectsGaveIt_WhileItDoes()
    {
        var own = PlacedUnit(CoreTestData.Uee, at: new Vector2Int(7, 7));
        var seeing = ReadyActor(Plain, CoreTestData.Revelators, Vector2Int.Zero);
        var tile = Sut.Map!.Grid.GetTile(new Vector2Int(2, 0), false)!;
        tile.IsVisibleTo(CoreTestData.Uee).Should().BeFalse();
        var watched = new LowAgeCore.Buff(new Data.Buff(new BehaviourId("test-watched"), "", "",
            modificationFlags: [EntityModificationFlag.ProvidesVisionToOriginPlayer], endsAt: Data.EndsAt.Death));

        seeing.ApplyBehaviour(watched, new EffectChain(Sut.Effects, TeleportToHighGround.Id, [seeing], CoreTestData.Uee, own), false);
        Sut.Map.UpdateVision(Sut.Entities.All.ToList(), View);

        tile.IsVisibleTo(CoreTestData.Uee).Should().BeTrue();
        tile.IsVisibleTo(CoreTestData.Revelators).Should().BeTrue("its own player sees with it too");

        watched.TakeOff();
        Sut.Map.UpdateVision(Sut.Entities.All.ToList(), View);

        tile.IsVisibleTo(CoreTestData.Uee).Should().BeFalse();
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
