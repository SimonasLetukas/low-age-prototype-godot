using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core;

using Entity = LowAgeCore.Entity;
using EffectChain = LowAgeCore.EffectChain;
using Game = LowAgeCore.Game;
using Unit = LowAgeCore.Unit;

/// <summary>
/// A behaviour applied after what ends it already happened ends at once (<see cref="LowAgeCore.Behaviour.CatchUp"/>):
/// one listening for the destruction of the chain's origin or source, and a tether whose source is gone (as when a
/// grasping unit dies on its way onto the unit it seized), on an 8×8 grass map.
/// </summary>
public class BehaviourCatchUpTests
{
    private static readonly Data.Unit Plain = TestBlueprints.Unit("test-plain", health: 20);

    private static readonly Data.Tether Seized = new(new BehaviourId("test-seized"), "", "",
        source: Location.Inherited, sharedDamage: true, maximumLeashRange: 3, calculatedForSourcePathfinding: false);

    private static readonly Data.Buff HeldByOrigin = new(new BehaviourId("test-held-by-origin"), "", "",
        modificationFlags: [EntityModificationFlag.MovementDisabled], canStack: false,
        triggers: [new Trigger(Event.OriginIsDestroyed)], removeOnConditionsMet: true);

    private static readonly Data.Buff HeldBySource = new(new BehaviourId("test-held-by-source"), "", "",
        modificationFlags: [EntityModificationFlag.MovementDisabled], canStack: false,
        triggers: [new Trigger(Event.SourceIsDestroyed)], removeOnConditionsMet: true);

    private static readonly Data.ApplyBehaviour Seize = new(new EffectId("test-seize"),
        [Seized.Id, HeldByOrigin.Id, HeldBySource.Id], target: Location.Entity);

    private readonly Game _game = new(new TestContent().With(Plain).With(Seized, HeldByOrigin, HeldBySource)
        .With(Seize).Build(), [CoreTestData.Uee, CoreTestData.Revelators], CoreTestData.Uee);

    public BehaviourCatchUpTests()
    {
        _game.CreateMap(new Vector2Int(8, 8), new FakeMapView()).Initialize(IterateVector2Int
            .Positions(new Vector2Int(8, 8)).Select(position => (position, TileId.Grass)).ToList());
    }

    [Fact]
    public void BehavioursEndingWithTheirOrigin_ShouldEndAtOnce_WhenItWasDestroyedBeforeTheyStarted()
    {
        var seized = Placed(new Vector2Int(1, 1));
        var seizing = Placed(new Vector2Int(3, 1));
        var chain = new EffectChain(_game.Effects, Seize.Id, [seized], seizing.Player, seizing);
        chain.ValidateLast().IsValid.Should().BeTrue();
        seizing.Destroy(null, true);

        chain.ExecuteLast();

        seized.Behaviours.Should().BeEmpty("the tether's source and the buffs' origin and source are gone");
        seized.ActionEconomy.MovementDisabled.Should().BeFalse("what the buffs changed was given back");
    }

    [Fact]
    public void BehavioursEndingWithTheirOrigin_ShouldStay_WhileItLives_AndEndWithIt()
    {
        var seized = Placed(new Vector2Int(1, 1));
        var seizing = Placed(new Vector2Int(3, 1));
        var chain = new EffectChain(_game.Effects, Seize.Id, [seized], seizing.Player, seizing);
        chain.ValidateLast().IsValid.Should().BeTrue();

        chain.ExecuteLast();

        seized.Behaviours.Select(behaviour => behaviour.Blueprint.Id).Should()
            .BeEquivalentTo([Seized.Id, HeldByOrigin.Id, HeldBySource.Id]);
        seized.ActionEconomy.MovementDisabled.Should().BeTrue();

        seizing.Destroy(null, true);

        seized.Behaviours.Should().BeEmpty();
        seized.ActionEconomy.MovementDisabled.Should().BeFalse();
    }

    private Unit Placed(Vector2Int at)
    {
        var unit = (Unit)_game.Entities.Create(Plain, CoreTestData.Uee, Guid.NewGuid());
        unit.ForceCandidate(at, 1);
        unit.TryPlace();
        return unit;
    }
}
