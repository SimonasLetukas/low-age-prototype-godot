using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core;

using Actor = LowAgeCore.Actor;
using EffectChain = LowAgeCore.EffectChain;
using Game = LowAgeCore.Game;
using Unit = LowAgeCore.Unit;

/// <summary>
/// Damage an interception shares with who applied it (<see cref="Data.InterceptDamage.ShareWith"/>): how much and in which
/// type, reducing the hit or not, once for all owners or each in turn, through the armour of who takes it, never shared
/// on; with its previews.
/// </summary>
public class InterceptionSharingTests
{
    private static readonly Data.Unit Plain = TestBlueprints.Unit("test-plain", health: 40);
    private static readonly Data.Unit Shielded = TestBlueprints.Unit("test-shielded", health: 40, shields: 2);
    private static readonly Data.Unit Attacker = TestBlueprints.Unit("test-attacker", meleeAttack: 9, rangedAttack: 9);
    private static readonly Data.Unit Armoured = new(new UnitId("test-armoured"), "", "",
        [new Data.CombatStat(40, true, StatType.Health), new Data.CombatStat(2, false, StatType.MeleeArmour),
            new Data.CombatStat(3, true, StatType.Movement, allowsOverflow: true)], FactionId.Uee, [], []);

    private static readonly Data.InterceptDamage Once = Half("once", reduceOnce: true);
    private static readonly Data.InterceptDamage InTurn = Half("in-turn");
    private static readonly Data.InterceptDamage NotReduced = Half("not-reduced", reduces: false);
    private static readonly Data.InterceptDamage AsPure = Half("as-pure", type: DamageType.Pure);
    private static readonly Data.InterceptDamage Three = new(new BehaviourId("test-three"), "", "", Data.EndsAt.Death,
        shareWith: Location.Origin, amountShared: new Data.Amount(3), reduceByTheSharedAmount: true,
        numberOfInterceptions: 1);
    private static readonly Data.InterceptDamage Doubled = new(new BehaviourId("test-doubled"), "", "",
        Data.EndsAt.Death, amountDealtInstead: new Data.Amount(0, 2));
    private static readonly Data.InterceptDamage AsSourcesAttack = new(new BehaviourId("test-as-sources-attack"), "", "",
        Data.EndsAt.Death, amountDealtInstead: new Data.Amount(0), damageTypeDealtInstead: DamageType.OverrideMelee);
    private static readonly Data.Tether Bond = new(new BehaviourId("test-bond"), "", "", source: Location.Inherited,
        sharedDamage: true, maximumLeashRange: 3, calculatedForSourcePathfinding: false);
    private static readonly Data.Doodad Cart = new(new DoodadId("test-cart"), "", "");
    private static readonly Data.CreateEntity CreateCart = new(new EffectId("test-create-cart"), Cart.Id, [Bond.Id],
        target: Location.Point);
    private static readonly Data.InterceptDamage[] All = [Once, InTurn, NotReduced, AsPure, Three, Doubled, AsSourcesAttack];

    private static readonly Data.Damage AreaHit = new(new EffectId("test-area-hit"), DamageType.Melee,
        new Data.Amount(9), areaOfEffect: true);
    private static readonly Data.Damage Hit = new(new EffectId("test-hit"), DamageType.Melee, new Data.Amount(9));

    private readonly Game _game = new(new TestContent().With(Plain, Shielded, Attacker, Armoured).With([.. All]).With(Bond).With(Cart)
            .With(AreaHit, Hit, CreateCart).With(All.Select(Cover).ToArray<Data.Effect>()).Build(),
        [CoreTestData.Uee, CoreTestData.Revelators], CoreTestData.Uee);

    private readonly Unit _attacker;
    private int _placed;

    public InterceptionSharingTests()
    {
        _game.CreateMap(new Vector2Int(8, 8), new FakeMapView()).Initialize(IterateVector2Int
            .Positions(new Vector2Int(8, 8)).Select(position => (position, TileId.Grass)).ToList());
        _attacker = Placed(Attacker);
    }

    private static Data.InterceptDamage Half(string name, bool reduces = true, bool reduceOnce = false,
        DamageType? type = null) => new(new BehaviourId($"test-{name}"), "", "", Data.EndsAt.Death,
        interceptedDamageTypes: [DamageType.Melee, DamageType.Ranged], shareWith: Location.Origin,
        amountShared: new Data.Amount(0, 0.5f), damageTypeShared: type, reduceByTheSharedAmount: reduces,
        reduceOnceForAllOwners: reduceOnce, ownerAllowed: true);

    private static Data.ApplyBehaviour Cover(Data.InterceptDamage with) => new(new EffectId($"{with.Id}-cover"), [with.Id],
        target: Location.Entity, behaviourOwner: Location.Origin);

    private Unit Placed(Data.Unit blueprint)
    {
        var unit = (Unit)_game.CreateEntity(blueprint, CoreTestData.Uee, Guid.NewGuid(), []);
        unit.ForceCandidate(new Vector2Int(_placed % 8, _placed++ / 8), 1);
        unit.TryPlace().Should().BeTrue();
        return unit;
    }

    private void Covers(LowAgeCore.Entity protector, Data.InterceptDamage with, Actor unit)
    {
        var chain = new EffectChain(_game.Effects, Cover(with).Id, [unit], protector.Player, protector);
        chain.ValidateLast().IsValid.Should().BeTrue();
        chain.ExecuteLast();
    }

    private static int Lost(Actor actor) => (int)(actor.Stats.Health!.MaxAmount - actor.Stats.Health.CurrentAmount);

    /// <summary>The attack does to each what its preview says, the one hit first.</summary>
    private void AttackShouldTake(Actor target, params (Actor Actor, int Damage)[] expected)
    {
        target.Vitals.PreviewAttack(_attacker, AttackType.Melee)
            .Select(entry => ((Actor)entry.Entity, entry.Damage)).Should().Equal(expected);

        target.Vitals.ReceiveAttack(_attacker, AttackType.Melee, false);

        foreach (var (actor, damage) in expected)
            Lost(actor).Should().Be(damage);
    }

    [Fact]
    public void AnOddPoint_ShouldGoToWhoTakesTheShare()
    {
        var (unit, protector) = (Placed(Plain), Placed(Plain));
        Covers(protector, Once, unit);

        AttackShouldTake(unit, (unit, 4), (protector, 5));
    }

    [Fact]
    public void ReducedOnceForAllOwners_EachShouldTakeHalfOfTheHitAsItComesIn_AlsoWhenTheyCoverEachOther()
    {
        var (unit, first, second) = (Placed(Plain), Placed(Plain), Placed(Plain));
        Covers(first, Once, unit);
        Covers(second, Once, unit);
        Covers(first, Once, second);
        Covers(second, Once, first);

        AttackShouldTake(unit, (unit, 4), (first, 5), (second, 5));
    }

    [Fact]
    public void ReducedInTurn_EachShouldTakeHalfOfWhatTheOneBeforeLeft()
    {
        var (unit, first, second) = (Placed(Plain), Placed(Plain), Placed(Plain));
        Covers(first, InTurn, unit);
        Covers(second, InTurn, unit);

        AttackShouldTake(unit, (unit, 2), (first, 5), (second, 2));
    }

    [Fact]
    public void NotReduced_TheHitShouldBeWhole_AndTheShareOnTop()
    {
        var (unit, protector) = (Placed(Plain), Placed(Plain));
        Covers(protector, NotReduced, unit);

        AttackShouldTake(unit, (unit, 9), (protector, 5));
    }

    [Fact]
    public void ArmourAndShields_ShouldReduceEachOnesOwnPart_AndTheSharedTypeShouldCount()
    {
        var (unit, armoured, shielded, pure) = (Placed(Armoured), Placed(Armoured), Placed(Shielded), Placed(Armoured));
        Covers(armoured, Once, unit);
        Covers(shielded, Once, unit);
        unit.Vitals.ReceiveAttack(_attacker, AttackType.Melee, false);
        Lost(unit).Should().Be(4 - 2);
        Lost(armoured).Should().Be(5 - 2);
        Lost(shielded).Should().Be(5 - 2, "2 on its shields");

        var other = Placed(Plain);
        Covers(pure, AsPure, other);
        AttackShouldTake(other, (other, 4), (pure, 5));
    }

    [Fact]
    public void AHitOf1_ShouldGoWholeToWhoTakesTheShare_AndPureDamageShouldNotBeShared()
    {
        var (unit, protector) = (Placed(Plain), Placed(Plain));
        Covers(protector, Once, unit);

        unit.Vitals.ReceiveDamage(_attacker, 1, DamageType.Melee, false, false, false);
        (Lost(unit), Lost(protector)).Should().Be((0, 1));
        unit.Vitals.ReceiveDamage(_attacker, 6, DamageType.Pure, false, false, false);
        (Lost(unit), Lost(protector)).Should().Be((6, 1));
    }

    [Fact]
    public void AShare_ShouldMeetTheOtherInterceptionsOfWhoTakesIt()
    {
        var (unit, protector, further) = (Placed(Plain), Placed(Plain), Placed(Plain));
        Covers(protector, Once, unit);
        Covers(further, Once, protector);
        Covers(further, Doubled, protector);

        AttackShouldTake(unit, (unit, 4), (protector, 10));
        Lost(further).Should().Be(0, "a share isn't shared on");
    }

    [Fact]
    public void AFlatShare_ShouldBeAtMostTheHit_AndTheLastInterceptionShouldEndIt_ButNotInAPreview()
    {
        var (unit, protector) = (Placed(Plain), Placed(Plain));
        Covers(protector, Three, unit);

        unit.Vitals.PreviewAttack(_attacker, AttackType.Melee).Select(entry => entry.Damage).Should().Equal(6, 3);
        unit.Vitals.PreviewAttack(_attacker, AttackType.Melee).Select(entry => entry.Damage).Should().Equal(6, 3);
        unit.Vitals.ReceiveDamage(_attacker, 2, DamageType.Melee, false, false, false);

        (Lost(unit), Lost(protector)).Should().Be((0, 2));
        unit.Behaviours.OfType<LowAgeCore.InterceptDamage>().Should().BeEmpty();
    }

    [Fact]
    public void WithNobodyToTakeTheShare_TheHitShouldBeWhole()
    {
        var (unit, gone) = (Placed(Plain), Placed(Plain));
        Covers(gone, Once, unit);
        Covers(unit, Once, unit);
        gone.Destroy(null);

        AttackShouldTake(unit, (unit, 9));
    }

    [Fact]
    public void AppliedByWhatSharesItsDamageWithAnActor_TheShareShouldBeThatActors()
    {
        var (unit, hauler) = (Placed(Plain), Placed(Plain));
        var creating = new EffectChain(_game.Effects, CreateCart.Id,
            [_game.Map!.Grid.GetTile(new Vector2Int(2, 1), false)!], hauler.Player, hauler);
        creating.ValidateLast().Message.Should().BeNullOrEmpty();
        creating.ExecuteLast();
        Covers(_game.Entities.All.OfType<LowAgeCore.Doodad>().Single(), Once, unit);

        AttackShouldTake(unit, (unit, 4), (hauler, 5));
    }

    [Fact]
    public void AnInterceptionDealingTheAttackDamage_ShouldTakeItFromTheStatsItIsDealtWith_BeforeAnotherToo()
    {
        var unit = Placed(Plain);
        Covers(unit, AsSourcesAttack, unit);
        Covers(unit, Doubled, unit);
        var copied = _attacker.Stats.Copy();
        _attacker.Stats.MeleeAttack!.Apply(new Data.AttackModification(Change.AddMax, 20, AttackType.Melee,
            Data.AttackAttribute.MaxAmount), true);

        unit.Vitals.ReceiveDamage(_attacker, 1, DamageType.Pure, false, false, false, copied);

        Lost(unit).Should().Be(2 * 9);
    }

    [Fact]
    public void ADeathOfTheOneHit_ShouldNotSpareWhoTakesTheShare_AndAShareCanBeLethal()
    {
        var (unit, protector) = (Placed(Plain), Placed(Plain));
        Covers(protector, Once, unit);
        unit.Stats.Health!.Apply(Change.SetCurrent, 1);
        protector.Stats.Health!.Apply(Change.SetCurrent, 5);

        unit.Vitals.PreviewAttack(_attacker, AttackType.Melee).Should().OnlyContain(entry => entry.IsLethal);
        unit.Vitals.ReceiveAttack(_attacker, AttackType.Melee, false);

        unit.Lifecycle.IsBeingDestroyed.Should().BeTrue();
        protector.Lifecycle.IsBeingDestroyed.Should().BeTrue();
    }

    [Fact]
    public void AnAreaReachingBoth_ShouldHurtWhoTakesTheShareByItself_TheShareOnTop_AsItsDryRunSays()
    {
        var (unit, protector) = (Placed(Plain), Placed(Plain));
        Covers(protector, Once, unit);
        var reached = new HashSet<LowAgeCore.Entity>();
        var dryRun = new DryRun();
        Run(dryRun, new HashSet<LowAgeCore.Entity>());
        dryRun.Restore();
        dryRun.Damage.Select(pair => (pair.Key, pair.Value.Damage)).Should()
            .BeEquivalentTo([((LowAgeCore.Entity)unit, 4), (protector, 5 + 9)]);
        (Lost(unit), Lost(protector)).Should().Be((0, 0));

        Run(null, reached);
        (Lost(unit), Lost(protector)).Should().Be((4, 5 + 9));
        return;

        void Run(DryRun? within, HashSet<LowAgeCore.Entity> areaReached)
        {
            foreach (var target in new[] { unit, protector })
            {
                var chain = new EffectChain(_game.Effects, AreaHit.Id, [target], _attacker.Player, _attacker)
                    { DryRun = within };
                chain.ValidateLast().IsValid.Should().BeTrue();
                chain.ExecuteLast(areaReached);
            }
        }
    }

    [Fact]
    public void AShare_ShouldBeToldAsDamage_DoneByTheAttacker()
    {
        var (unit, protector) = (Placed(Plain), Placed(Plain));
        Covers(protector, Once, unit);
        var told = new List<string>();
        _game.Entities.FinalDamageDone += (to, from, amount, type)
            => told.Add($"{(to == unit ? "unit" : "protector")} {amount} {type} by {(from == _attacker ? "attacker" : "?")}");

        unit.Vitals.ReceiveAttack(_attacker, AttackType.Melee, false);

        told.Should().Equal("unit 4 DamageType.Melee by attacker", "protector 5 DamageType.Melee by attacker");
    }
}
