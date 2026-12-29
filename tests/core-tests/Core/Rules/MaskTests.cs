using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core.Rules;

/// <summary>
/// Masks (<see cref="LowAgeCore.Masks"/>): where their providers give them, alone or passed on through chains, for one
/// side, on an 8×8 map; conditions on them, at a phase's start too; what is shown of them.
/// </summary>
public class MaskTests : GameTestBed
{
    private static readonly MaskId Current = new("test-current");
    private static readonly Data.Structure Post = TestBlueprints.Structure("test-post", size: Vector2Int.One);

    private static Data.MaskProvider Source(int radius = 1) => new(new BehaviourId("test-source"), "", "", Current,
        new Circle(radius));

    private static Data.MaskProvider Relay(int radius = 1) => new(new BehaviourId("test-relay"), "", "", Current,
        new Circle(radius), relays: true);

    /// <summary>A 1×1 structure of the player providing the mask at (x, 0).</summary>
    private LowAgeCore.MaskProvider Provider(int x, Data.MaskProvider blueprint, Player? of = null, int y = 0)
    {
        var post = ReadyActor(Post, of ?? CoreTestData.Uee, new Vector2Int(x, y));
        var provider = new LowAgeCore.MaskProvider(blueprint);
        post.ApplyBehaviour(provider, null, false);
        return provider;
    }

    private bool Has(int x, Player? player = null, int y = 0)
        => Sut.Map!.Grid.HasMask(Current, (player ?? CoreTestData.Uee).Team, new Vector2Int(x, y));

    private static Data.Validator On(ConditionFlag flag) => new([new MaskCondition(flag, Current)]);

    private LowAgeCore.ValidationResult Judge(ConditionFlag flag, Player player, params LowAgeCore.ITarget[] targets)
        => ValidationHandler.Validate([On(flag)], Sut.Resources, Sut.Research, Content).With(player).With(targets)
            .WithMasksOf(Sut.Map!.Grid).Handle();

    [Fact]
    public void AChainOfRelays_ShouldPassTheMaskOn_WhateverTheOrderTheyCameIn_AndGoDarkBehindACut()
    {
        var last = Provider(3, Relay());
        var middle = Provider(2, Relay());
        var first = Provider(1, Relay());
        var source = Provider(0, Source());
        Sut.Masks.Update();

        new[] { source, first, middle, last }.Should().OnlyContain(provider => provider.Provides);
        Has(4).Should().BeTrue("one farther than the last");
        Has(5).Should().BeFalse();

        first.Owner.Destroy(null);
        Sut.Masks.Update();

        source.Provides.Should().BeTrue();
        middle.Provides.Should().BeFalse();
        last.Provides.Should().BeFalse("everything behind the cut goes dark");
        Has(1).Should().BeTrue("the source's own");
        Has(2).Should().BeFalse("two relays in reach of each other don't keep each other going");

        Provider(1, Relay());
        Sut.Masks.Update();
        last.Provides.Should().BeTrue("the line is whole again");
    }

    [Fact]
    public void ARelayWithTwoWaysToASource_ShouldGoOn_UntilBothAreGone()
    {
        var left = Provider(0, Source(2));
        var relay = Provider(2, Relay());
        var right = Provider(4, Source(2));
        Sut.Masks.Update();
        left.Owner.Destroy(null);
        Sut.Masks.Update();
        relay.Provides.Should().BeTrue("the other source reaches it");

        right.Owner.Destroy(null);
        Sut.Masks.Update();
        relay.Provides.Should().BeFalse();
        Sut.Map!.Grid.MaskedPositions(Current, CoreTestData.Uee.Team).Should().BeEmpty();
    }

    [Fact]
    public void AMask_ShouldBeItsSides_AlliesIncluded_CutAtTheMapsEdge()
    {
        var ally = new Player { Id = 9, StableId = 9, Name = "", Faction = FactionId.Uee, Team = CoreTestData.Uee.Team,
            Ready = true };
        Provider(0, Source());
        Provider(1, Relay(), CoreTestData.Revelators);
        Provider(1, Relay(), ally, y: 1);
        Sut.Masks.Update();

        Has(1).Should().BeTrue();
        Has(1, ally).Should().BeTrue("allies share it");
        Has(2, y: 1).Should().BeTrue("an ally's relay passes it on");
        Has(1, CoreTestData.Revelators).Should().BeFalse("it means nothing to the enemy, nor does its relay take it");
        Sut.Map!.Grid.MaskedPositions(Current, CoreTestData.Uee.Team).Should()
            .OnlyContain(position => position.X >= 0 && position.Y >= 0);
    }

    [Fact]
    public void AMaskCondition_ShouldTakeOneTile_OfTilesOrAnEntity_ForTheSideJudged_BothWays()
    {
        Provider(0, Source());
        Sut.Masks.Update();
        LowAgeCore.ITarget At(int x) => Sut.Map!.Grid.GetTile(new Vector2Int(x, 0), false)!;
        var large = LargeUnit(CoreTestData.Uee, new Vector2Int(1, 0));
        var away = PlacedUnit(CoreTestData.Uee, at: new Vector2Int(5, 5));

        Judge(ConditionFlag.Exists, CoreTestData.Uee, At(1), At(2)).IsValid.Should().BeTrue("one tile is enough");
        Judge(ConditionFlag.DoesNotExist, CoreTestData.Uee, At(1), At(2)).IsValid.Should().BeFalse();
        Judge(ConditionFlag.Exists, CoreTestData.Uee, At(2), At(3)).IsValid.Should().BeFalse();
        Judge(ConditionFlag.DoesNotExist, CoreTestData.Uee, At(2), At(3)).IsValid.Should().BeTrue();
        Judge(ConditionFlag.Exists, CoreTestData.Uee, large).IsValid.Should().BeTrue("it stands partly on it");
        Judge(ConditionFlag.Exists, CoreTestData.Uee, away).IsValid.Should().BeFalse();
        Judge(ConditionFlag.Exists, CoreTestData.Revelators, At(1)).IsValid.Should().BeFalse("not the enemy's");
        Judge(ConditionFlag.DoesNotExist, CoreTestData.Uee).IsValid.Should().BeFalse("nothing is judged");
    }

    [Theory]
    [InlineData(TurnPhases.Action)]
    [InlineData(TurnPhases.Planning)]
    public void ATriggerOnAPhasesStart_ShouldLookAtItsValidators(TurnPhases starting)
    {
        var phase = starting is TurnPhases.Action ? TurnPhase.Action : TurnPhase.Planning;
        var trigger = new Trigger(starting is TurnPhases.Action ? Event.EntityStartedActionPhase
            : Event.EntityStartedPlanningPhase, [On(ConditionFlag.DoesNotExist)]);
        var source = Provider(0, Source());
        var post = ReadyActor(Post, CoreTestData.Uee, new Vector2Int(1, 0));
        Sut.Masks.Update();
        var fired = 0;
        var handler = TriggerHandler.Setup(trigger, ValidationHandler.Validate(trigger.Validators, Sut.Resources,
            Sut.Research, Content).WithMasksOf(Sut.Map!.Grid)).With(CoreTestData.Uee).With([post]);
        handler.Triggered += _ => fired++;

        handler.OnPhaseStarted(phase);
        fired.Should().Be(0, "it has the mask");

        source.Owner.Destroy(null);
        Sut.Masks.Update();
        handler.OnPhaseStarted(phase.Equals(TurnPhase.Action) ? TurnPhase.Planning : TurnPhase.Action);
        fired.Should().Be(0, "another phase");
        handler.OnPhaseStarted(phase);
        fired.Should().Be(1);
    }

    public enum TurnPhases { Planning, Action }

    [Fact]
    public void WhatIsShownForAnEntity_ShouldBeItsWholeSidesMask_OrToAnEnemyOnlyItsOwn()
    {
        var source = Provider(0, Source());
        Provider(1, Relay());
        var plain = ReadyActor(Post, CoreTestData.Uee, new Vector2Int(1, 2));
        Sut.Masks.Update();
        var all = Sut.Map!.Grid.MaskedPositions(Current, CoreTestData.Uee.Team);

        var own = Sut.Masks.AreasFor(source.Owner, CoreTestData.Uee).Should().ContainSingle().Subject;
        own.Mask.Should().Be(Current);
        own.Covered.Should().BeEquivalentTo(all);
        own.Added.Should().BeEmpty("it is there already");
        Sut.Masks.AreasFor(source.Owner, CoreTestData.Revelators).Should().ContainSingle()
            .Which.Covered.Should().BeEquivalentTo(new Circle(1).ToPositions(source.Owner, Sut.Map.Size));
        Sut.Masks.AreasFor(plain, CoreTestData.Uee).Should().BeEmpty("it neither provides nor needs a mask");
    }
}
