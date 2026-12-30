using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core;

using Actor = LowAgeCore.Actor;
using Doodad = LowAgeCore.Doodad;
using EffectChain = LowAgeCore.EffectChain;
using Entity = LowAgeCore.Entity;
using Game = LowAgeCore.Game;

/// <summary>
/// What a doodad stands in as (<see cref="Doodad.StandsIn"/>): only one that can be attacked with stats copied from its
/// creator, as whatever that is, a unit or a structure of any size; how filters judge it, and its fall.
/// </summary>
public class StandingInTests
{
    private static readonly Data.Unit Original = TestBlueprints.Unit("test-original", health: 20,
        attributes: [ActorAttribute.Biological], faction: FactionId.Uee);
    private static readonly Data.Structure Long = TestBlueprints.Structure("test-long", health: 30,
        size: new Vector2Int(3, 2));
    private static readonly Data.Structure Platform = TestBlueprints.Structure("test-platform", size: new Vector2Int(2, 2));
    private static readonly Data.Doodad Copy = Making("copy", attackable: true, stats: true);
    private static readonly Data.Doodad OnlyAttackable = Making("only-attackable", attackable: true, stats: false);
    private static readonly Data.Doodad OnlyStats = Making("only-stats", attackable: false, stats: true);

    private readonly Game _game = new(new TestContent().With(Original).With(Long, Platform).With(Copy)
            .With(OnlyAttackable).With(OnlyStats)
            .With(CreateOf(Copy), CreateOf(OnlyAttackable), CreateOf(OnlyStats)).Build(),
        [CoreTestData.Uee, CoreTestData.Revelators], CoreTestData.Uee);

    private static Data.Doodad Making(string name, bool attackable, bool stats) => new(new DoodadId($"test-{name}"), name, "",
        canBeAttacked: attackable, occupiesSpace: true, statsCopiedFromSource: stats, sizeCopiedFromSource: true);

    private static Data.CreateEntity CreateOf(Data.Doodad doodad) => new(new EffectId($"{doodad.Id}-create"), doodad.Id,
        target: Location.Point);

    public StandingInTests()
    {
        _game.CreateMap(new Vector2Int(10, 10), new FakeMapView()).Initialize(IterateVector2Int
            .Positions(new Vector2Int(10, 10)).Select(position => (position, TileId.Grass)).ToList());
    }

    private Actor Placed(Data.Actor blueprint, Vector2Int at)
    {
        var actor = (Actor)_game.CreateEntity(blueprint, CoreTestData.Uee, Guid.NewGuid(), []);
        actor.ForceCandidate(at, 1);
        actor.TryPlace().Should().BeTrue();
        return actor;
    }

    private EffectChain Creating(Data.Doodad doodad, Actor of, Vector2Int at, bool isHigh = false) => new(_game.Effects,
        CreateOf(doodad).Id, [_game.Map!.Grid.GetTile(at, isHigh)!], of.Player, of);

    private Doodad Made(Data.Doodad doodad, Actor of, Vector2Int at, bool isHigh = false)
    {
        var chain = Creating(doodad, of, at, isHigh);
        chain.ValidateLast().Message.Should().BeNullOrEmpty();
        chain.ExecuteLast();
        return _game.Entities.All.OfType<Doodad>().Single(each => each.Blueprint.Id.Equals(doodad.Id));
    }

    private static bool Is(Entity entity, IFilterItem filter, Actor to) => FilterEvaluator.Matches(entity, [filter],
        new FilterContext { Initiator = to, InitiatorPlayer = to.Player, Chain = null! });

    [Fact]
    public void OnlyOneThatCanBeAttackedWithCopiedStats_ShouldStandIn()
    {
        var unit = Placed(Original, new Vector2Int(0, 0));

        Made(Copy, unit, new Vector2Int(2, 0)).StandsIn.Should().BeTrue();
        foreach (var other in new[]
                 {
                     Made(OnlyAttackable, unit, new Vector2Int(4, 0)), Made(OnlyStats, unit, new Vector2Int(6, 0))
                 })
        {
            (other.StandsIn, other.Vitals is null, other.CountsAsUnit).Should().Be((false, true, false));
            other.CanBeTargetedBy(unit, true).IsValid.Should().BeFalse();
        }
    }

    [Fact]
    public void ItShouldPassFiltersAsWhatItIsOf_ButNotAsThatVeryKind()
    {
        var unit = Placed(Original, new Vector2Int(0, 0));
        var copy = Made(Copy, unit, new Vector2Int(2, 0));

        Is(copy, new SpecificFlag(FilterFlag.Unit), unit).Should().BeTrue();
        Is(copy, new SpecificFlag(FilterFlag.Structure), unit).Should().BeFalse();
        Is(copy, new SpecificCombatAttribute(ActorAttribute.Biological), unit).Should().BeTrue();
        Is(copy, new SpecificCombatAttribute(ActorAttribute.Armoured), unit).Should().BeFalse();
        Is(copy, new SpecificEntity(Original.Id), unit).Should().BeFalse("it is a doodad of its own kind");
    }

    [Fact]
    public void OfAStructure_ShouldBeAsLarge_CountAsOne_AndNotBePushed()
    {
        var structure = Placed(Long, new Vector2Int(0, 0));

        var copy = Made(Copy, structure, new Vector2Int(4, 4));

        copy.OccupyingPositions.Should().BeEquivalentTo(new Area(new Vector2Int(4, 4), new Vector2Int(3, 2)).ToList());
        (copy.CountsAsUnit, copy.CountsAsStructure).Should().Be((false, true));
        LowAgeCore.Force.CanBePushed(copy).Should().BeFalse();
        copy.Stats!.Health!.CurrentAmount.Should().Be(30);
    }

    [Theory]
    [InlineData(1, 1, false)] // on the structure itself
    [InlineData(8, 4, false)] // over the map's edge
    [InlineData(5, 8, true)]
    [InlineData(5, 9, false)]
    [InlineData(2, 2, true)]
    [InlineData(2, 1, false)] // one of its tiles is taken
    public void OnATile_ItShouldNeedAllItsTilesFree(int x, int y, bool fits)
    {
        var structure = Placed(Long, new Vector2Int(0, 0));

        Creating(Copy, structure, new Vector2Int(x, y)).ValidateLast().IsValid.Should().Be(fits);
    }

    [Fact]
    public void DamageDoneToIt_ShouldBeToldAsAnyOther_AndItsStatsShouldBeItsOwn()
    {
        var unit = Placed(Original, new Vector2Int(0, 0));
        var copy = Made(Copy, unit, new Vector2Int(2, 0));
        var told = new List<(Entity To, int Amount)>();
        _game.Entities.FinalDamageDone += (to, _, amount, _) => told.Add((to, amount));

        copy.Vitals!.ReceiveDamage(unit, 6, DamageType.Pure, false, false, false);

        told.Should().Equal((copy, 6));
        (copy.Stats!.Health!.CurrentAmount, unit.Stats.Health!.CurrentAmount).Should().Be((14, 20));
        copy.Vitals.Heal(100, false);
        copy.Stats.Health.CurrentAmount.Should().Be(20);
        copy.Vitals.ReceiveDamage(unit, 20, DamageType.Pure, false, false, false);
        _game.Entities.GetById(copy.InstanceId).Should().BeNull("destroyed as a unit would be");
    }

    [Fact]
    public void WithTheHighGroundUnderItGone_ItShouldFall_HurtAsAUnit()
    {
        var unit = Placed(Original, new Vector2Int(0, 0));
        var platform = Placed(Platform, new Vector2Int(4, 4));
        platform.ApplyBehaviour(new LowAgeCore.HighGround(new Data.HighGround(new BehaviourId("test-high-ground"), "", "",
            [new Area(Vector2Int.Zero, new Vector2Int(2, 2))])), null, false);
        var copy = Made(Copy, unit, new Vector2Int(4, 4), isHigh: true);
        copy.IsOnHighGround.Should().BeTrue();

        platform.Destroy(null);

        copy.IsOnHighGround.Should().BeFalse();
        copy.Stats!.Health!.CurrentAmount.Should().Be(10, "half of what it can have");
        unit.Stats.Health!.CurrentAmount.Should().Be(20);
    }
}
