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
    private static readonly Data.Unit Wide = TestBlueprints.Unit("test-wide", health: 20, size: 2);
    private static readonly Data.HighGround Top = new(new BehaviourId("test-top"), "", "",
        [new Area(Vector2Int.Zero, new Vector2Int(2, 2))]);
    private static readonly Data.Tether Bond = Leash("bond", 0);
    private static readonly Data.Tether LooseBond = Leash("loose-bond", 9);
    private static readonly Data.ApplyBehaviour Tie = new(new EffectId("test-tie"), [Bond.Id], target: Location.Entity);
    private static readonly Data.ApplyBehaviour TieLoosely = new(new EffectId("test-tie-loosely"), [LooseBond.Id],
        target: Location.Entity);
    private static readonly Data.Doodad Copy = Making("copy", attackable: true, stats: true);
    private static readonly Data.Doodad OnlyAttackable = Making("only-attackable", attackable: true, stats: false);
    private static readonly Data.Doodad OnlyStats = Making("only-stats", attackable: false, stats: true);

    private readonly Game _game = new(new TestContent().With(Original, Wide).With(Bond, LooseBond).With(Tie, TieLoosely).With(Long, Platform).With(Copy)
            .With(OnlyAttackable).With(OnlyStats)
            .With(CreateOf(Copy), CreateOf(OnlyAttackable), CreateOf(OnlyStats)).Build(),
        [CoreTestData.Uee, CoreTestData.Revelators], CoreTestData.Uee);

    private static Data.Doodad Making(string name, bool attackable, bool stats) => new(new DoodadId($"test-{name}"), name, "",
        canBeAttacked: attackable, occupiesSpace: true, statsCopiedFromSource: stats, sizeCopiedFromSource: true);

    private static Data.CreateEntity CreateOf(Data.Doodad doodad) => new(new EffectId($"{doodad.Id}-create"), doodad.Id,
        target: Location.Point);

    private static Data.Tether Leash(string name, int length) => new(new BehaviourId($"test-{name}"), "", "",
        source: Location.Origin, maximumLeashRange: length, calculatedForSourcePathfinding: true);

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
        Is(copy, new SpecificFaction(FactionId.Uee), unit).Should().BeTrue("it is a UEE unit it was made of");
        Is(copy, new SpecificFaction(FactionId.Revelators), unit).Should().BeFalse();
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
        platform.ApplyBehaviour(new LowAgeCore.HighGround(Top), null, false);
        var copy = Made(Copy, unit, new Vector2Int(4, 4), isHigh: true);
        copy.IsOnHighGround.Should().BeTrue();

        platform.Destroy(null);

        copy.IsOnHighGround.Should().BeFalse();
        copy.Stats!.Health!.CurrentAmount.Should().Be(10, "half of what it can have");
        unit.Stats.Health!.CurrentAmount.Should().Be(20);
    }

    /// <summary>
    /// Two platforms side by side (P, Q), the copy of a 2×2 unit on both (C); one goes from under it, its point's or the
    /// other: it stays up on what is left and on the ground beside it, as a unit does.
    /// <code>
    /// P C C Q
    /// P C C Q
    /// </code>
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WithHalfOfTheHighGroundUnderItGone_ItShouldStandOnBothLevels_AsAUnitWould(bool underItsPoint)
    {
        var unit = Placed(Wide, new Vector2Int(0, 0));
        var platforms = new[] { Placed(Platform, new Vector2Int(4, 4)), Placed(Platform, new Vector2Int(6, 4)) };
        foreach (var platform in platforms)
            platform.ApplyBehaviour(new LowAgeCore.HighGround(Top), null, false);
        var copy = Made(Copy, unit, new Vector2Int(5, 4), isHigh: true);

        platforms[underItsPoint ? 0 : 1].Destroy(null);

        copy.IsOnHighGround.Should().BeTrue();
        copy.IsPointOnHighGround.Should().Be(underItsPoint is false);
        copy.Stats!.Health!.CurrentAmount.Should().Be(20, "it didn't fall");
        var (gone, left) = underItsPoint ? (5, 6) : (6, 5);
        foreach (var y in new[] { 4, 5 })
        {
            _game.Map!.Grid.GetTile(new Vector2Int(gone, y), false)!.GetOccupants().Should().Contain(copy);
            _game.Map.Grid.GetTile(new Vector2Int(left, y), true)!.GetOccupants().Should().Contain(copy);
        }
    }

    [Fact]
    public void ItsTile_ShouldBeTheOneItStandsOn_OnHighGroundToo()
    {
        var unit = Placed(Original, new Vector2Int(0, 0));
        Placed(Platform, new Vector2Int(4, 4)).ApplyBehaviour(new LowAgeCore.HighGround(Top), null, false);

        _game.Areas.PrimaryTileOf(Made(Copy, unit, new Vector2Int(4, 4), isHigh: true))!.IsHighGroundTile.Should().BeTrue();
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void NothingShouldBePlacedOnIt_StandingInAsAUnit_WhateverTheDataSays(bool asUnit, bool canBePlaced)
    {
        var copy = Made(Copy, asUnit ? Placed(Original, new Vector2Int(0, 0)) : Placed(Long, new Vector2Int(0, 0)),
            new Vector2Int(4, 4));

        LowAgeCore.PlacementRules.IsGenerallyValid([_game.Map!.Grid.GetTile(copy.PrimaryPosition, false)],
            CoreTestData.Uee, null, false).Should().Be(canBePlaced, "a structure's tiles are its placement validators' matter");
    }

    [Fact]
    public void OfAStructure_ItShouldNeitherCome_NorFollow_NorBeHeldInABody()
    {
        var copy = Made(Copy, Placed(Long, new Vector2Int(0, 0)), new Vector2Int(4, 4));
        var holder = Placed(Original, new Vector2Int(9, 9));

        new EffectChain(_game.Effects, Tie.Id, [copy], holder.Player, holder).ValidateLast().IsValid.Should().BeFalse();
        var chain = new EffectChain(_game.Effects, TieLoosely.Id, [copy], holder.Player, holder);
        chain.ValidateLast().Message.Should().BeNullOrEmpty();
        chain.ExecuteLast();

        copy.Behaviours.OfType<LowAgeCore.Tether>().Single().AsFollower(_game.Map!.Grid).Should().BeNull();
        LowAgeCore.Tether.HoldsInBodyBetween(Bond, copy, holder).Should().BeFalse();
    }

    [Fact]
    public void OfAUnit_ItShouldFollow_AndCouldBeHeldInABody()
    {
        var copy = Made(Copy, Placed(Original, new Vector2Int(0, 0)), new Vector2Int(4, 4));
        var holder = Placed(Original, new Vector2Int(9, 9));

        var chain = new EffectChain(_game.Effects, TieLoosely.Id, [copy], holder.Player, holder);
        chain.ValidateLast().Message.Should().BeNullOrEmpty();
        chain.ExecuteLast();

        copy.Behaviours.OfType<LowAgeCore.Tether>().Single().AsFollower(_game.Map!.Grid).Should().NotBeNull();
        LowAgeCore.Tether.HoldsInBodyBetween(Bond, copy, holder).Should().BeTrue();
    }

    [Fact]
    public void OfAStructure_ItShouldBeRememberedOnceSeen_AsAStructureIs()
    {
        var structure = Placed(Long, new Vector2Int(0, 0));
        var copy = Made(Copy, structure, new Vector2Int(4, 4));
        var seer = (Actor)_game.CreateEntity(TestBlueprints.Unit("test-seer", vision: 3), CoreTestData.Revelators,
            Guid.NewGuid(), []);
        seer.ForceCandidate(new Vector2Int(7, 7), 1);
        seer.TryPlace();
        _game.Map!.UpdateVision(_game.Entities.All.ToList(), new FakeMapView());
        _game.Vision.IsVisibleTo(copy, CoreTestData.Revelators).Should().BeTrue();

        seer.Destroy(null);
        _game.Map.UpdateVision(_game.Entities.All.ToList(), new FakeMapView());

        _game.Vision.IsVisibleTo(copy, CoreTestData.Revelators).Should().BeTrue("players remember structures");
    }
}
