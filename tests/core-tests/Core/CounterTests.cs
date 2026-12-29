using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core;

using Counter = LowAgeCore.Counter;
using EffectChain = LowAgeCore.EffectChain;
using Game = LowAgeCore.Game;
using Unit = LowAgeCore.Unit;

/// <summary>
/// A counter counts within nothing and its maximum as effects modify it, running its effects when it counts up to its
/// trigger amount (<see cref="Counter"/>, <see cref="LowAgeCore.ModifyCounter"/>), on an 8×8 grass map.
/// </summary>
public class CounterTests
{
    private static readonly Data.Unit Plain = TestBlueprints.Unit("test-plain", health: 20);

    /// <summary>Its stacks say how many times a counter ran its effects.</summary>
    private static readonly Data.Buff Rung = new(new BehaviourId("test-rung"), "", "", endsAt: Data.EndsAt.Death,
        canStack: true);
    private static readonly Data.ApplyBehaviour Ring = new(new EffectId("test-ring"), [Rung.Id],
        target: Location.Self);

    private static readonly BehaviourId CounterId = new("test-counter");

    [Theory]
    [InlineData(2, false, new[] { 1 }, 0)]
    [InlineData(2, false, new[] { 1, 1 }, 1)]
    [InlineData(2, false, new[] { 3 }, 1)] // passed on the way
    [InlineData(2, false, new[] { 2, 2 }, 1)] // not at 4 too
    [InlineData(2, true, new[] { 2, 2 }, 2)]
    [InlineData(2, true, new[] { 5 }, 2)]
    [InlineData(2, true, new[] { 1, 0 }, 0)]
    [InlineData(5, false, new[] { 9, 1 }, 1)] // once at its maximum, it counts no further
    public void CountingUp_ShouldRunItsEffects_AtItsTriggerAmount_AndItsMultiplesWhenSo(int trigger, bool atMultiples,
        int[] added, int timesRun)
    {
        var (game, owner, counter) = Counting(trigger, atMultiples);

        foreach (var amount in added)
            Modify(game, owner, Change.AddCurrent, amount);

        counter.Amount.Should().Be(Math.Min(added.Sum(), 5));
        Rings(owner).Should().Be(timesRun);
    }

    [Fact]
    public void Subtracting_ShouldStopAtNothing_AndRunNothing_UntilCountedUpToAgain()
    {
        var (game, owner, counter) = Counting(trigger: 2);
        Modify(game, owner, Change.AddCurrent, 3);
        Rings(owner).Should().Be(1);

        Modify(game, owner, Change.SubtractCurrent, 1);
        counter.Amount.Should().Be(2);
        Rings(owner).Should().Be(1, "counting down to it isn't reaching it");
        Modify(game, owner, Change.SubtractCurrent, 7);
        counter.Amount.Should().Be(0);

        Modify(game, owner, Change.AddCurrent, 2);
        Rings(owner).Should().Be(2);
    }

    [Fact]
    public void Setting_ShouldTakeTheAmount_WithinItsMaximum()
    {
        var (game, owner, counter) = Counting(trigger: 4);

        Modify(game, owner, Change.SetCurrent, 3);
        counter.Amount.Should().Be(3);
        Modify(game, owner, Change.SetCurrent, 1);
        counter.Amount.Should().Be(1);
        Rings(owner).Should().Be(0);
        Modify(game, owner, Change.SetCurrent, 8);
        counter.Amount.Should().Be(5);
        Rings(owner).Should().Be(1);
    }

    [Fact]
    public void ItsCount_ShouldBeTold_OnlyWhenItChanges()
    {
        var (game, owner, counter) = Counting(trigger: 5);
        var told = new List<int>();
        counter.CountChanged += behaviour => told.Add(behaviour.Count);
        counter.Count.Should().Be(0, "it starts from nothing, not from its one stack");

        Modify(game, owner, Change.SubtractCurrent, 1);
        Modify(game, owner, Change.AddCurrent, 4);
        Modify(game, owner, Change.AddCurrent, 4);
        Modify(game, owner, Change.AddCurrent, 4);

        told.Should().Equal(4, 5);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AtItsMaximum_ShouldGoOnlyWhenItRemovesItself_AfterItsEffects(bool selfRemoves)
    {
        var (game, owner, counter) = Counting(trigger: 5, selfRemoves: selfRemoves);
        Modify(game, owner, Change.AddCurrent, 4);
        owner.Behaviours.Should().Contain(counter);

        Modify(game, owner, Change.AddCurrent, 1);

        Rings(owner).Should().Be(1);
        owner.Behaviours.Contains(counter).Should().Be(selfRemoves is false);
    }

    [Fact]
    public void ItsDuration_ShouldEndIt_WithoutItsEffects()
    {
        var (game, owner, counter) = Counting(trigger: 5, endsAt: Data.EndsAt.EndOf.This.ActionPhase);
        Modify(game, owner, Change.AddCurrent, 4);

        counter.Duration.OnPhaseEnded(TurnPhase.Action);

        owner.Behaviours.Should().NotContain(counter);
        Rings(owner).Should().Be(0);
    }

    [Fact]
    public void OnlyTheNamedCounters_ShouldBeModified()
    {
        var (game, owner, counter) = Counting(trigger: 5);

        Modify(game, owner, Change.AddCurrent, 1, of: "test-other");

        counter.Amount.Should().Be(0);
    }

    private static readonly Change[] Changes = [Change.AddCurrent, Change.SubtractCurrent, Change.SetCurrent];

    private static EffectId Modifying(string counter, Change change, int amount)
        => new($"test-{counter}-{change}-{amount}");

    private static (Game Game, Unit Owner, Counter Counter) Counting(int trigger, bool atMultiples = false,
        bool selfRemoves = false, Data.EndsAt? endsAt = null)
    {
        var counter = new Data.Counter(CounterId, "", "", 5, trigger, [Ring.Id], selfRemoves, atMultiples, endsAt);
        var start = new Data.ApplyBehaviour(new EffectId("test-start"), [CounterId], target: Location.Self);
        var modifications = Changes
            .SelectMany(change => Enumerable.Range(0, 10), (change, amount) => (change, amount))
            .SelectMany(_ => new[] { CounterId.ToString(), "test-other" }, (each, id) => (Data.Effect)
                new Data.ModifyCounter(Modifying(id, each.change, each.amount), [new BehaviourId(id)], each.change,
                    each.amount, target: Location.Self))
            .ToArray();
        var game = new Game(new TestContent().With(Plain).With(counter, Rung).With(Ring, start).With(modifications)
            .Build(), [CoreTestData.Uee, CoreTestData.Revelators], CoreTestData.Uee);
        game.CreateMap(new Vector2Int(8, 8), new FakeMapView()).Initialize(IterateVector2Int
            .Positions(new Vector2Int(8, 8)).Select(position => (position, TileId.Grass)).ToList());
        var owner = (Unit)game.Entities.Create(Plain, CoreTestData.Uee, Guid.NewGuid());
        owner.ForceCandidate(Vector2Int.One, 1);
        owner.TryPlace();
        Run(game, owner, start.Id);
        return (game, owner, owner.Behaviours.OfType<Counter>().Single());
    }

    private static void Modify(Game game, Unit owner, Change change, int amount, string? of = null)
        => Run(game, owner, Modifying(of ?? CounterId.ToString(), change, amount));

    private static void Run(Game game, Unit owner, EffectId effect)
    {
        var chain = new EffectChain(game.Effects, effect, [owner], owner.Player, owner);
        chain.ValidateLast().IsValid.Should().BeTrue();
        chain.ExecuteLast();
    }

    private static int Rings(Unit owner) => owner.Behaviours.Count(behaviour => behaviour.Blueprint.Id.Equals(Rung.Id));
}
