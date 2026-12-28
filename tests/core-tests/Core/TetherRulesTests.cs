using FluentAssertions;
using LowAgeCommon;
using MultipurposePathfinding;

namespace LowAgeTests.Core;

using EffectChain = LowAgeCore.EffectChain;
using Entity = LowAgeCore.Entity;
using Game = LowAgeCore.Game;
using Tether = LowAgeCore.Tether;
using Unit = LowAgeCore.Unit;

/// <summary>
/// A tether's own rules and its join (<see cref="LowAgeCore.Movement.CanTether"/>, <see cref="LowAgeCore.Movement.JoinTether"/>),
/// applied by an effect (<see cref="LowAgeCore.ApplyBehaviour"/>), the passing flags (<see cref="LowAgeCore.Unit"/>'s
/// pass rule) and behaviour conditions on the effect's initiator, source and origin, on an 8×8 grass map. The grip ties
/// its target to the one applying it on a leash of 0, the one applying it coming onto the target; the hitch ties its
/// target on a leash of 1.
/// </summary>
public class TetherRulesTests
{
    private static readonly Data.Unit Plain = TestBlueprints.Unit("test-plain");
    private static readonly Data.Unit Large = TestBlueprints.Unit("test-large", size: 2);
    private static readonly Data.Doodad Crate = new(new DoodadId("test-crate"), "", "", occupiesSpace: true);
    private static readonly Data.Structure Rock = TestBlueprints.Structure("test-rock", size: Vector2Int.One);
    private static readonly Data.Tether Grip = new(new BehaviourId("test-grip"), "", "", source: Location.Inherited,
        maximumLeashRange: 0, joining: Location.Source);
    private static readonly Data.Tether Hitch = new(new BehaviourId("test-hitch"), "", "", source: Location.Inherited,
        maximumLeashRange: 1);
    private static readonly Data.Buff Mark = new(new BehaviourId("test-mark"), "", "");
    private static readonly Data.ApplyBehaviour ApplyGrip = new(new EffectId("test-grip-apply"), [Grip.Id, Mark.Id],
        target: Location.Entity);
    private static readonly Data.ApplyBehaviour ApplyHitch = new(new EffectId("test-hitch-apply"), [Hitch.Id],
        target: Location.Entity);
    private static readonly Data.ApplyBehaviour ApplyMark = new(new EffectId("test-mark-apply"), [Mark.Id],
        target: Location.Entity);
    private static readonly Data.ApplyBehaviour UnlessInitiatorMarked = Unless("initiator", Location.Self);
    private static readonly Data.ApplyBehaviour UnlessSourceMarked = Unless("source", Location.Source);
    private static readonly Data.ApplyBehaviour UnlessOriginMarked = Unless("origin", Location.Origin);

    private readonly Game _game = new(new TestContent().With(Plain, Large).With(Crate).With(Rock)
            .With(Grip, Hitch, Mark).With(ApplyGrip, ApplyHitch, ApplyMark, UnlessInitiatorMarked,
            UnlessSourceMarked, UnlessOriginMarked).Build(),
        [CoreTestData.Uee, CoreTestData.Revelators], CoreTestData.Uee);

    private static Data.ApplyBehaviour Unless(string owner, Location location) => new(
        new EffectId($"test-unless-{owner}-marked"), [Mark.Id], target: Location.Entity,
        validators: [new Data.Validator([new BehaviourCondition(ConditionFlag.DoesNotExist, Mark.Id, location)])]);

    public TetherRulesTests()
    {
        _game.CreateMap(new Vector2Int(8, 8), new FakeMapView()).Initialize(IterateVector2Int
            .Positions(new Vector2Int(8, 8)).Select(position => (position, TileId.Grass)).ToList());
    }

    //   012345
    // 2 __OO__
    // 3 __OO*S    S comes onto the larger owner's tile closest to it
    [Fact]
    public void TheOneComing_ShouldComeOntoTheClosestTileOfALargerOwner_SpendingNothing()
    {
        var owner = Placed(Large, CoreTestData.Revelators, new Vector2Int(2, 2));
        var source = Placed(Plain, CoreTestData.Uee, new Vector2Int(5, 3));
        var movement = source.Movement.CurrentAmount;

        Apply(ApplyGrip, owner, source).IsValid.Should().BeTrue();

        source.PrimaryPosition.Should().Be(new Vector2Int(3, 3));
        source.Movement.CurrentAmount.Should().Be(movement);
        owner.PrimaryPosition.Should().Be(new Vector2Int(2, 2), "the owner stays");
        owner.Behaviours.OfType<Tether>().Single().Source.Should().Be(source);
        _game.Movement.BodyOf(source).Members.Should().BeEquivalentTo(new Entity[] { owner, source });
        _game.Map!.Grid.GetTile(new Vector2Int(3, 3), false)!.GetOccupants().Should().Contain([owner, source]);
    }

    //   0123
    // 2 _OS_    O on a lone high ground: S comes onto its tile, on its level
    [Fact]
    public void TheOneComing_ShouldComeOntoTheOwnersLevel()
    {
        HighGround(new Vector2Int(1, 2));
        var owner = Placed(Plain, CoreTestData.Revelators, new Vector2Int(1, 2), onHighGround: true);
        var source = Placed(Plain, CoreTestData.Uee, new Vector2Int(2, 2));

        Apply(ApplyGrip, owner, source).IsValid.Should().BeTrue();

        source.PrimaryPosition.Should().Be(new Vector2Int(1, 2));
        source.IsPointOnHighGround.Should().BeTrue();
        _game.Map!.Grid.GetTile(new Vector2Int(1, 2), true)!.GetOccupants().Should().Contain(source);
    }

    [Fact]
    public void ATether_ShouldBeRefused_TheWholeApplicationWithIt_OnAnEntityAlreadyFollowingAnotherSource()
    {
        var owner = Placed(Plain, CoreTestData.Revelators, new Vector2Int(2, 2));
        var drover = Placed(Plain, CoreTestData.Revelators, new Vector2Int(1, 2));
        var source = Placed(Plain, CoreTestData.Uee, new Vector2Int(3, 2));
        Apply(ApplyHitch, owner, drover).IsValid.Should().BeTrue();

        Apply(ApplyGrip, owner, source).Message.Should().Be("It already follows another.");

        owner.Behaviours.Should().ContainSingle(behaviour => behaviour.Blueprint.Id.Equals(Hitch.Id),
            "neither the grip nor the mark it applies with it took hold");
        source.PrimaryPosition.Should().Be(new Vector2Int(3, 2));
    }

    [Fact]
    public void ATether_ShouldBeRefused_WhenTheOneComingIsHeldInABodyOfItsOwn()
    {
        var first = Placed(Plain, CoreTestData.Revelators, new Vector2Int(2, 2));
        var second = Placed(Plain, CoreTestData.Revelators, new Vector2Int(4, 2));
        var source = Placed(Plain, CoreTestData.Uee, new Vector2Int(3, 2));
        Apply(ApplyGrip, first, source).IsValid.Should().BeTrue();

        Apply(ApplyGrip, second, source).Message.Should().Be("It can't leave the entities it stands with.");

        second.Behaviours.Should().BeEmpty();
        source.PrimaryPosition.Should().Be(first.PrimaryPosition);
    }

    [Fact]
    public void ATether_ShouldBeRefused_WhereTheOneComingCanNotStand()
    {
        var owner = Placed(Plain, CoreTestData.Revelators, new Vector2Int(2, 2));
        var source = Placed(Plain, CoreTestData.Uee, new Vector2Int(3, 2));
        var crate = (LowAgeCore.Doodad)_game.Entities.Create(Crate, CoreTestData.Revelators, Guid.NewGuid());
        crate.CreateAround(new Vector2Int(2, 2), false, new Vector2Int(8, 8), null);
        crate.Lifecycle.RemoveCost();
        crate.ForceCandidate(new Vector2Int(2, 2), 0);
        crate.TryPlace();

        Apply(ApplyGrip, owner, source).Message.Should()
            .Be("There is no place to stand within the tether's leash.");

        owner.Behaviours.Should().BeEmpty();
    }

    [Theory]
    [InlineData("initiator")]
    [InlineData("source")]
    [InlineData("origin")]
    public void ABehaviourCondition_ShouldLookAtTheBehavioursOfTheOwnerItNames(string owner)
    {
        var origin = Placed(Plain, CoreTestData.Uee, new Vector2Int(0, 0));
        var source = Placed(Plain, CoreTestData.Uee, new Vector2Int(1, 0));
        var initiator = Placed(Plain, CoreTestData.Uee, new Vector2Int(2, 0));
        var target = Placed(Plain, CoreTestData.Uee, new Vector2Int(3, 0));
        var (marked, conditioned) = owner switch
        {
            "initiator" => (initiator, UnlessInitiatorMarked),
            "source" => (source, UnlessSourceMarked),
            _ => (origin, UnlessOriginMarked)
        };
        Chain(conditioned).ValidateLast().IsValid.Should().BeTrue("nobody is marked yet");

        marked.ApplyBehaviour(new LowAgeCore.Buff(Mark), null, false);

        Chain(conditioned).ValidateLast().IsValid.Should().BeFalse($"the {owner} is marked, not the target");
        target.Behaviours.Should().BeEmpty();
        return;

        EffectChain Chain(Data.ApplyBehaviour last) => new(new EffectChain(new EffectChain(_game.Effects, ApplyMark.Id,
            [source], CoreTestData.Uee, origin), ApplyMark.Id, [initiator], CoreTestData.Uee, source), last.Id,
            [target], CoreTestData.Uee, initiator);
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, false)]
    [InlineData(false, true, true)]
    [InlineData(true, true, false)]
    public void ThePassingFlags_ShouldDecideWhoPassesAUnit_BlockingEveryoneWinning(bool blocksEveryone,
        bool blocksNobody, bool enemiesPass)
    {
        var unit = Placed(Plain, CoreTestData.Revelators, new Vector2Int(2, 2));
        if (blocksEveryone)
            unit.AddModificationFlag(EntityModificationFlag.BlocksEveryone);
        if (blocksNobody)
            unit.AddModificationFlag(EntityModificationFlag.BlocksNobody);
        var point = _game.Map!.Grid.GetTile(new Vector2Int(2, 2), false)!.Point!;
        var pathfinding = _game.Map.Pathfinding;

        pathfinding.GetPointById(point.Id, LowHighGroundConnector.Default, CoreTestData.Uee.Team, 1).IsImpassable
            .Should().Be(enemiesPass is false, "the pathfinding follows the flags");
        pathfinding.GetPointById(point.Id, LowHighGroundConnector.Default, CoreTestData.Revelators.Team, 1)
            .IsImpassable.Should().Be(blocksEveryone, "its allies pass it unless it blocks everyone");
        foreach (var team in new[] { CoreTestData.Uee.Team, CoreTestData.Revelators.Team })
            pathfinding.CanStandOn(point, LowHighGroundConnector.Default, team, 1).Should().BeFalse();
    }

    private Unit Placed(Data.Unit blueprint, Player player, Vector2Int at, bool onHighGround = false)
    {
        var unit = (Unit)_game.Entities.Create(blueprint, player, Guid.NewGuid());
        unit.IsPointOnHighGround = onHighGround;
        unit.ForceCandidate(at, 1);
        unit.TryPlace();
        return unit;
    }

    private void HighGround(Vector2Int at)
    {
        var rock = _game.CreateEntity(Rock, CoreTestData.Uee, Guid.NewGuid(), []);
        rock.ForceCandidate(at, 1);
        rock.TryPlace();
        rock.ApplyBehaviour(new LowAgeCore.HighGround(new Data.HighGround(new BehaviourId("test-high-ground"), "", "",
            [new Area(Vector2Int.Zero, Vector2Int.One)])), null, false);
    }

    /// <summary>The effect applied by the initiator to the target (validated, then executed when valid).</summary>
    private LowAgeCore.ValidationResult Apply(Data.ApplyBehaviour effect, Entity target, Entity initiator)
    {
        var chain = new EffectChain(_game.Effects, effect.Id, [target], initiator.Player, initiator);
        var result = chain.ValidateLast();
        if (result.IsValid)
            chain.ExecuteLast();
        return result;
    }
}
