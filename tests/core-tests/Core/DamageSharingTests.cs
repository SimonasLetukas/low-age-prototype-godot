using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core;

using Actor = LowAgeCore.Actor;
using EffectChain = LowAgeCore.EffectChain;
using Entity = LowAgeCore.Entity;
using Game = LowAgeCore.Game;
using Unit = LowAgeCore.Unit;

/// <summary>
/// Damage shared through tethers (<see cref="LowAgeCore.DamageSharing"/>): single hits, areas as each tether's way of
/// sharing them says, chains, and what an area's lingering effect leaves, on an 8×8 grass map. Each bond ties its target
/// to the one applying it on a leash of 3, ignored by the pathfinding.
/// </summary>
public class DamageSharingTests
{
    private static readonly Data.Unit Plain = TestBlueprints.Unit("test-plain", health: 20);
    private static readonly Data.Tether NeverBond = Bond("never", AreaOfEffectSharing.Never);
    private static readonly Data.Tether WhenMissedBond = Bond("when-missed", AreaOfEffectSharing.WhenMissed);
    private static readonly Data.Tether AlwaysBond = Bond("always", AreaOfEffectSharing.Always);
    private static readonly Data.Damage Hit = new(new EffectId("test-hit"), DamageType.Pure, new Data.Amount(2));
    private static readonly Data.Damage AreaHit = new(new EffectId("test-area-hit"), DamageType.Pure,
        new Data.Amount(2), areaOfEffect: true);
    private static readonly Data.Buff Burning = new(new BehaviourId("test-burning"), "", "",
        initialEffects: [Hit.Id], canStack: true);
    private static readonly Data.ApplyBehaviour Ignite = new(new EffectId("test-ignite"), [Burning.Id],
        target: Location.Entity, areaOfEffect: true);
    private static readonly Data.Buff Smouldering = new(new BehaviourId("test-smouldering"), "", "",
        initialEffects: [new EffectId("test-catch")]);
    private static readonly Data.ApplyBehaviour Catch = new(new EffectId("test-catch"), [Burning.Id],
        target: Location.Self);
    private static readonly Data.ApplyBehaviour Smoulder = new(new EffectId("test-smoulder"), [Smouldering.Id],
        target: Location.Entity, areaOfEffect: true);

    private readonly Game _game = new(new TestContent().With(Plain)
            .With(NeverBond, WhenMissedBond, AlwaysBond, Burning, Smouldering)
            .With(Hit, AreaHit, Ignite, Catch, Smoulder, Tie(NeverBond), Tie(WhenMissedBond), Tie(AlwaysBond)).Build(),
        [CoreTestData.Uee, CoreTestData.Revelators], CoreTestData.Uee);

    private static Data.Tether Bond(string name, AreaOfEffectSharing sharing) => new(
        new BehaviourId($"test-{name}-bond"), "", "", source: Location.Inherited, sharedDamage: true,
        maximumLeashRange: 3, calculatedForSourcePathfinding: false, sharesAreaOfEffect: sharing);

    private static Data.ApplyBehaviour Tie(Data.Tether bond) => new(new EffectId($"{bond.Id}-tie"), [bond.Id],
        target: Location.Entity);

    public DamageSharingTests()
    {
        _game.CreateMap(new Vector2Int(8, 8), new FakeMapView()).Initialize(IterateVector2Int
            .Positions(new Vector2Int(8, 8)).Select(position => (position, TileId.Grass)).ToList());
    }

    [Fact]
    public void AHitOnEither_ShouldReachBoth_TheOneHitFirst()
    {
        var (owner, source) = Bonded(NeverBond);

        owner.HitReaches().Should().Equal(owner, source);
        source.HitReaches().Should().Equal(source, owner);
    }

    [Fact]
    public void AHitAlongAChain_ShouldReachEachActorOnce_NothingComingBack()
    {
        var first = Placed(new Vector2Int(1, 1));
        var second = Placed(new Vector2Int(2, 1));
        var third = Placed(new Vector2Int(3, 1));
        Run(Tie(NeverBond), first, second);
        Run(Tie(NeverBond), second, third);
        Run(Tie(NeverBond), third, first);

        first.HitReaches().Should().Equal(first, second, third);

        Run(Hit, second, third);
        Healths(first, second, third).Should().Equal([18, 18, 18], "each hurt once by the hit on the second");
    }

    [Fact]
    public void AnAreaReachingOnlyOne_ShouldHurtOnlyIt_WithATetherSharingAreasNever()
    {
        var (owner, source) = Bonded(NeverBond);

        RunArea(AreaHit, [owner], source);

        Healths(owner, source).Should().Equal([18, 20]);
    }

    [Fact]
    public void AnArea_ShouldBeSharedOnlyWithTheOneItMissed_WithATetherSharingAreasWhenMissed()
    {
        var (owner, source) = Bonded(WhenMissedBond);

        RunArea(AreaHit, [owner], source);
        Healths(owner, source).Should().Equal([18, 18], "the source, missed, is hurt through the owner");

        RunArea(AreaHit, [owner, source], source);
        Healths(owner, source).Should().Equal([16, 16], "an area reaching both hurts each once");
    }

    [Fact]
    public void AnAreaReachingBoth_ShouldHurtEachTwice_WithATetherSharingAreasAlways()
    {
        var (owner, source) = Bonded(AlwaysBond);

        RunArea(AreaHit, [owner, source], source);

        Healths(owner, source).Should().Equal([16, 16]);
    }

    [Fact]
    public void AnAreasLingeringEffect_ShouldBeAppliedToTheOneItMissed_ItsHitsNotSharedAgain()
    {
        var (owner, source) = Bonded(WhenMissedBond);

        RunArea(Ignite, [owner], source);

        owner.Behaviours.Should().ContainSingle(behaviour => behaviour.Blueprint.Id.Equals(Burning.Id));
        source.Behaviours.Should().ContainSingle(behaviour => behaviour.Blueprint.Id.Equals(Burning.Id),
            "the area missed it: applied through its tether");
        Healths(owner, source).Should().Equal([18, 18], "each hurt by its own burning, once");
    }

    [Fact]
    public void AHitDealtByWhatAnAreasLingeringEffectLeft_ShouldNotBeShared_AtAnyDepthOfItsChain()
    {
        var (owner, source) = Bonded(NeverBond);

        RunArea(Smoulder, [owner], source);

        owner.Behaviours.Should().Contain(behaviour => behaviour.Blueprint.Id.Equals(Burning.Id),
            "the smouldering it left set it burning");
        Healths(owner, source).Should().Equal([18, 20], "the burning's hit is its owner's own");
    }

    private (Unit Owner, Unit Source) Bonded(Data.Tether bond)
    {
        var owner = Placed(new Vector2Int(1, 1));
        var source = Placed(new Vector2Int(3, 1));
        Run(Tie(bond), owner, source);
        return (owner, source);
    }

    private Unit Placed(Vector2Int at)
    {
        var unit = (Unit)_game.Entities.Create(Plain, CoreTestData.Uee, Guid.NewGuid());
        unit.ForceCandidate(at, 1);
        unit.TryPlace();
        return unit;
    }

    /// <summary>The effect run by the initiator on the target (validated, then executed).</summary>
    private void Run(Data.Effect effect, Entity target, Entity initiator)
    {
        var chain = new EffectChain(_game.Effects, effect.Id, [target], initiator.Player, initiator);
        chain.ValidateLast().IsValid.Should().BeTrue();
        chain.ExecuteLast();
    }

    /// <summary>The effect run by the initiator as one area on each of the targets, with one record.</summary>
    private void RunArea(Data.Effect effect, IList<Entity> targets, Entity initiator)
    {
        var reached = new HashSet<LowAgeCore.Entity>();
        foreach (var target in targets)
        {
            var chain = new EffectChain(_game.Effects, effect.Id, [target], initiator.Player, initiator);
            chain.ValidateLast().IsValid.Should().BeTrue();
            chain.ExecuteLast(reached);
        }
    }

    private static float[] Healths(params Unit[] units)
        => units.Select(unit => unit.Stats.Health!.CurrentAmount).ToArray();
}
