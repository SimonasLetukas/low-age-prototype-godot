using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core.Rules;

/// <summary>
/// An ability's area that is its owner's attack reach (<see cref="Data.AttackReach"/>): the tiles that attack reaches,
/// at their levels, as a build's placement area and as a targeted ability's target area.
/// </summary>
public class AttackReachTests : GameTestBed
{
    private static readonly Data.Build MeleeBuild = new(new AbilityId("test-melee-build"), "", "",
        new Data.AttackReach(AttackType.Melee), false, []);

    private static readonly Data.Target RangedTarget = new(new AbilityId("test-ranged-target"), TurnPhase.Action, "", "",
        new Data.AttackReach(AttackType.Ranged), []);

    private static readonly Blueprint ReachContent = new TestContent().With(MeleeBuild, RangedTarget).Build();

    private TAbility WithAbility<TAbility>(LowAgeCore.Actor actor, Data.Ability ability) where TAbility : LowAgeCore.Ability
    {
        actor.PopulateAbilities([ability.Id], ReachContent, Sut.AbilityServices);
        return actor.Abilities.OfType<TAbility>().Single();
    }

    private IList<LowAgeCore.Tile> Tiles(params (int X, int Y, bool High)[] tiles) => tiles
        .Select(tile => Sut.Map!.Grid.GetTile(new Vector2Int(tile.X, tile.Y), tile.High)!)
        .ToList();

    //   01234
    // 0 _Uo__    the unit U beside a wall o (high ground without a path): its crowbar reaches the wall's ground tile,
    // 1 _____    not its top
    [Fact]
    public void AMeleeReach_FromTheLowGround_ShouldTakeTheTilesNextToIt_NotTheHighGroundAboveWithoutAPathUp()
    {
        HighGroundStructure(new Vector2Int(2, 0), Vector2Int.One, ascendable: false);
        var unit = PlacedUnit(CoreTestData.Uee, meleeAttack: 1, at: new Vector2Int(1, 0));
        var build = WithAbility<LowAgeCore.Build>(unit, MeleeBuild);

        var tiles = build.GetTargetTiles()!;

        tiles.Should().BeEquivalentTo(unit.GetAttackTargetTiles(AttackType.Melee, Sut.Map!), "as the attack reaches");
        tiles.Should().Contain(Tiles((2, 0, false), (0, 0, false), (1, 1, false)));
        tiles.Should().NotContain(Tiles((2, 0, true)), "no path up from below");
        build.GetTargetPositions().Should().Contain(new Vector2Int(2, 0));
    }

    //   01234
    // 0 _oU__    the unit U on a wall o next to another wall: it reaches that wall's top, nothing on the low ground
    [Fact]
    public void AMeleeReach_FromHighGround_ShouldTakeTheHighGroundNextToIt_NotTheLowGroundWithoutAPathDown()
    {
        HighGroundStructure(new Vector2Int(1, 0), Vector2Int.One, ascendable: false);
        HighGroundStructure(new Vector2Int(2, 0), Vector2Int.One, ascendable: false);
        var unit = PlacedUnit(CoreTestData.Uee, meleeAttack: 1, at: new Vector2Int(2, 0), onHighGround: true);
        var build = WithAbility<LowAgeCore.Build>(unit, MeleeBuild);

        var tiles = build.GetTargetTiles()!;

        tiles.Should().Contain(Tiles((1, 0, true)));
        tiles.Should().NotContain(tile => tile.IsHighGroundTile == false, "no path down");
    }

    [Fact]
    public void AMeleeReach_ShouldFollowTheAttacksModifications()
    {
        var unit = PlacedUnit(CoreTestData.Uee, meleeAttack: 1, at: new Vector2Int(1, 1));
        var build = WithAbility<LowAgeCore.Build>(unit, MeleeBuild);
        build.GetTargetTiles().Should().NotContain(Tiles((3, 1, false)));

        unit.ApplyBehaviour(new LowAgeCore.Buff(new Data.Buff(new BehaviourId("test-longer-reach"), "", "",
            initialModifications: [new AttackModification(Change.AddMax, 1, AttackType.Melee,
                AttackAttribute.MaxDistance)])), null, false);

        build.GetTargetTiles().Should().Contain(Tiles((3, 1, false)), "a tile farther");
    }

    [Fact]
    public void ARangedReach_AsATargetArea_ShouldTakeTheTilesWithinItsDistance_ForAnEntityOrATile()
    {
        var unit = (LowAgeCore.Unit)Sut.Entities.Create(TestBlueprints.Unit("test-archer", rangedAttack: 1,
            rangedDistance: 3), CoreTestData.Uee, Guid.NewGuid());
        unit.ForceCandidate(Vector2Int.Zero, 1);
        unit.TryPlace();
        var target = WithAbility<LowAgeCore.Target>(unit, RangedTarget);
        var near = PlacedUnit(CoreTestData.Revelators, at: new Vector2Int(3, 0));
        var far = PlacedUnit(CoreTestData.Revelators, at: new Vector2Int(5, 0));

        target.IsWithinTargetArea(null, near).Should().BeTrue("3 tiles away");
        target.IsWithinTargetArea(null, far).Should().BeFalse("5 tiles away");
        target.IsWithinTargetArea(Sut.Map!.Grid.GetTile(new Vector2Int(2, 0), false), null).Should().BeTrue();
        target.IsWithinTargetArea(Sut.Map.Grid.GetTile(new Vector2Int(4, 0), false), null).Should().BeFalse();
    }
}
