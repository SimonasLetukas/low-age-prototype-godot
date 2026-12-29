using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core.Rules;

using EffectChain = LowAgeCore.EffectChain;
using Game = LowAgeCore.Game;
using Unit = LowAgeCore.Unit;

/// <summary>
/// Behaviours kept apart by whose they are (<see cref="LowAgeCore.Behaviour.BelongsTo"/>): instances, stacks, conditions
/// and removals naming an owner; and the attack distance condition (<see cref="Data.AttackDistanceCondition"/>).
/// </summary>
public class BehaviourOwnerTests
{
    private const string Apply = "test-mark-apply";
    private const string RemoveOwn = "test-mark-remove-own";
    private const string RemoveAny = "test-mark-remove-any";
    private const string IfMarked = "test-if-marked";
    private const string IfInReach = "test-if-in-reach";
    private const string IfOutOfReach = "test-if-out-of-reach";

    private static readonly Data.Unit Plain = TestBlueprints.Unit("test-plain", health: 20, meleeAttack: 1);

    private static Data.Buff Mark(bool ownerAllowed = true, bool sameForAll = false, bool stacks = false,
        bool resets = false)
        => new(new BehaviourId("test-mark"), "", "", endsAt: Data.EndsAt.EndOf.Second.ActionPhase, canStack: stacks,
            canResetDuration: resets, ownerAllowed: ownerAllowed, hasSameInstanceForAllOwners: sameForAll);

    private sealed record Scene(Game Game, Unit Target, Unit First, Unit Second)
    {
        public IEnumerable<LowAgeCore.Entity?> Owners => Target.Behaviours.Select(behaviour => behaviour.BelongsTo);

        public bool Run(string effect, Unit by)
        {
            var chain = new EffectChain(Game.Effects, new EffectId(effect), [Target], by.Player, by);
            if (chain.ValidateLast().IsValid is false)
                return false;

            chain.ExecuteLast();
            return true;
        }
    }

    //   0123456
    // 1 .S.FT..    the target T next to the first F, the second S three away, each reaching a tile
    private static Scene Of(Data.Buff mark)
    {
        static Data.ApplyBehaviour If(string id, Condition condition) => new(new EffectId(id), [],
            target: Location.Entity, validators: [new Validator([condition])]);
        static Data.AttackDistanceCondition Reach(ConditionFlag flag) => new(flag, AttackType.Melee, Location.Origin);
        var game = new Game(new TestContent().With(Plain).With(mark)
            .With(
                new Data.ApplyBehaviour(new EffectId(Apply), [mark.Id], target: Location.Entity,
                    behaviourOwner: Location.Origin),
                new Data.RemoveBehaviour(new EffectId(RemoveOwn), [mark.Id], target: Location.Entity,
                    behaviourOwner: Location.Origin),
                new Data.RemoveBehaviour(new EffectId(RemoveAny), [mark.Id], target: Location.Entity),
                If(IfMarked, new BehaviourCondition(ConditionFlag.Exists, mark.Id, behaviourOwner: Location.Origin)),
                If(IfInReach, Reach(ConditionFlag.Exists)),
                If(IfOutOfReach, Reach(ConditionFlag.DoesNotExist)))
            .Build(), [CoreTestData.Uee, CoreTestData.Revelators], CoreTestData.Uee);
        game.CreateMap(new Vector2Int(8, 8), new FakeMapView()).Initialize(IterateVector2Int
            .Positions(new Vector2Int(8, 8)).Select(position => (position, TileId.Grass)).ToList());
        return new Scene(game, Placed(4, 1), Placed(3, 2), Placed(1, 3));

        Unit Placed(int x, int token)
        {
            var unit = (Unit)game.Entities.Create(Plain, CoreTestData.Uee, Guid.NewGuid());
            unit.ForceCandidate(new Vector2Int(x, 1), token);
            unit.TryPlace();
            return unit;
        }
    }

    [Fact]
    public void ANonStackingOne_ShouldBeThereOncePerOwner()
    {
        var scene = Of(Mark());

        scene.Run(Apply, scene.First);
        scene.Run(Apply, scene.Second);
        scene.Run(Apply, scene.First);

        scene.Owners.Should().BeEquivalentTo([scene.First, scene.Second]);
    }

    [Fact]
    public void AStackingOne_ShouldStackPerOwner()
    {
        var scene = Of(Mark(stacks: true));

        scene.Run(Apply, scene.First);
        scene.Run(Apply, scene.Second);
        scene.Run(Apply, scene.First);

        scene.Target.Behaviours.Where(behaviour => scene.First.Equals(behaviour.BelongsTo))
            .Select(behaviour => behaviour.Stack.Count).Should().Equal(2, 2);
        scene.Target.Behaviours.Single(behaviour => scene.Second.Equals(behaviour.BelongsTo)).Stack.Count.Should()
            .Be(1);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ApplyingItAgain_ShouldResetOnlyThatOwnersDuration(bool stacks)
    {
        var scene = Of(Mark(resets: true, stacks: stacks));
        scene.Run(Apply, scene.First);
        scene.Run(Apply, scene.Second);
        var (firsts, seconds) = (Durations(scene.First).Single(), Durations(scene.Second).Single());
        firsts.Modify(Change.SubtractCurrent, 1);
        seconds.Modify(Change.SubtractCurrent, 1);

        scene.Run(Apply, scene.First);

        firsts.Counter.Should().Be(3, "reset by its own owner");
        seconds.Counter.Should().Be(2, "another owner's");
        return;

        IEnumerable<LowAgeCore.EndsAt> Durations(Unit owner) => scene.Target.Behaviours
            .Where(behaviour => owner.Equals(behaviour.BelongsTo)).Select(behaviour => behaviour.Duration).ToList();
    }

    [Fact]
    public void WithoutAnOwnerAllowed_ItShouldBelongToNobody_OnceForAll()
    {
        var scene = Of(Mark(ownerAllowed: false));

        scene.Run(Apply, scene.First);
        scene.Run(Apply, scene.Second);

        scene.Owners.Should().Equal([null]);
    }

    [Fact]
    public void WithTheSameInstanceForAllOwners_TheLatestOwners_ShouldTakeItsPlace()
    {
        var scene = Of(Mark(sameForAll: true));

        scene.Run(Apply, scene.First);
        scene.Run(Apply, scene.Second);

        scene.Owners.Should().Equal([scene.Second]);
    }

    [Fact]
    public void AConditionNamingAnOwner_ShouldFindOnlyThatOwnersOnTheTarget()
    {
        var scene = Of(Mark());
        scene.Run(Apply, scene.First);

        scene.Run(IfMarked, scene.First).Should().BeTrue();
        scene.Run(IfMarked, scene.Second).Should().BeFalse("it is the first's");
    }

    [Fact]
    public void ARemovalNamingAnOwner_ShouldTakeOnlyThatOwners_OneNamingNone_Everyones()
    {
        var scene = Of(Mark());
        scene.Run(Apply, scene.First);
        scene.Run(Apply, scene.Second);

        scene.Run(RemoveOwn, scene.First);
        scene.Owners.Should().Equal([scene.Second]);

        scene.Run(Apply, scene.First);
        scene.Run(RemoveAny, scene.First);
        scene.Owners.Should().BeEmpty();
    }

    [Fact]
    public void AnAttackDistanceCondition_ShouldPassWithinTheAttackersReach_ItsOppositeOutOfIt()
    {
        var scene = Of(Mark());

        scene.Run(IfInReach, scene.First).Should().BeTrue("next to it");
        scene.Run(IfOutOfReach, scene.First).Should().BeFalse();
        scene.Run(IfInReach, scene.Second).Should().BeFalse("three away");
        scene.Run(IfOutOfReach, scene.Second).Should().BeTrue();
    }
}
