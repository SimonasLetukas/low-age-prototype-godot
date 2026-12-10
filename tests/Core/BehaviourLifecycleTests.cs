using FluentAssertions;
using EndsAt = LowAgeData.EndsAt;

namespace LowAgeTests.Core;

using Behaviour = LowAgeCore.Behaviour;
using Buff = LowAgeCore.Buff;

/// <summary>
/// Behaviours put on core entities: attaching, stacking, starting and ending them.
/// </summary>
public class BehaviourLifecycleTests
{
    private static readonly BehaviourId BuffId = new("test-buff");

    private static LowAgeCore.Unit Soldier()
    {
        List<Data.Stat> stats =
        [
            new Data.CombatStat(10, true, StatType.Health),
            new Data.CombatStat(4, false, StatType.Vision),
        ];
        var blueprint = CoreTestData.Blueprint.Entities.Units.First();
        var unitBlueprint = new Data.Unit(new UnitId("test-unit"), blueprint.DisplayName, blueprint.Description,
            blueprint.Sprite!, blueprint.CenterOffset, stats, blueprint.OriginalFaction, blueprint.ActorAttributes,
            blueprint.Abilities, blueprint.Size);
        return new LowAgeCore.Unit(unitBlueprint, CoreTestData.Uee, Guid.NewGuid());
    }

    private static Data.Buff Blueprint(bool canStack = false, bool restoreChangesOnEnd = true) => new(BuffId, "", "",
        "",
        modificationFlags: [EntityModificationFlag.AbilitiesDisabled],
        initialModifications: [new StatModification(Change.AddMax, 2, StatType.Vision)],
        finalModifications: [new StatModification(Change.AddMax, 1, StatType.Vision)],
        endsAt: EndsAt.Death,
        canStack: canStack,
        restoreChangesOnEnd: restoreChangesOnEnd);

    [Fact]
    public void Create_ShouldBuildTheCoreBehaviourOfTheBlueprintType()
    {
        Behaviour.Create(Blueprint()).Should().BeOfType<Buff>();
    }

    [Fact]
    public void ApplyBehaviour_ShouldAttachStackAndStartIt_NotifyingInThatOrder()
    {
        var unit = Soldier();
        var log = new List<string>();
        unit.BehaviourAttached += b => log.Add($"attached, on owner: {unit.Behaviours.Contains(b)}");
        unit.ModificationFlagsChanged += () => log.Add("flags changed");
        unit.BehaviourStarted += _ => log.Add("started");
        var sut = new Buff(Blueprint());

        unit.ApplyBehaviour(sut, null, true);

        log.Should().Equal("attached, on owner: True", "flags changed", "started");
        sut.Owner.Should().BeSameAs(unit);
        unit.HasModificationFlag(EntityModificationFlag.AbilitiesDisabled).Should().BeTrue();
        unit.Stats.Vision!.MaxAmount.Should().Be(6);
    }

    [Fact]
    public void Remove_ShouldUndoTheBuff_ApplyItsFinalModifications_AndLeaveTheOwner()
    {
        var unit = Soldier();
        var sut = new Buff(Blueprint());
        var ended = 0;
        sut.Ended += _ => ended++;
        unit.ApplyBehaviour(sut, null, true);

        sut.Remove();

        ended.Should().Be(1);
        unit.Behaviours.Should().BeEmpty();
        unit.HasModificationFlag(EntityModificationFlag.AbilitiesDisabled).Should().BeFalse();
        unit.Stats.Vision!.MaxAmount.Should().Be(5, "initial +2 restored, final +1 kept");
    }

    [Fact]
    public void OwnerDestroyed_WithoutOnDeathBehaviours_ShouldSkipTheFinalModifications_AndEndOnlyOnce()
    {
        var unit = Soldier();
        var sut = new Buff(Blueprint());
        var ended = 0;
        sut.Ended += _ => ended++;
        unit.ApplyBehaviour(sut, null, true);

        sut.OnOwnerDestroyed(false);
        sut.OnOwnerDestroyed(true);
        sut.OnDurationEnded();

        ended.Should().Be(1);
        unit.Stats.Vision!.MaxAmount.Should().Be(4);
    }

    [Fact]
    public void ApplyBehaviour_ShouldEndANonStackableDuplicateRightAway_WithoutItsFinalModifications()
    {
        var unit = Soldier();
        var first = new Buff(Blueprint());
        var second = new Buff(Blueprint());
        unit.ApplyBehaviour(first, null, true);

        unit.ApplyBehaviour(second, null, true);

        unit.Behaviours.Should().Equal(first);
        second.IsBeingDestroyed.Should().BeTrue();
        unit.HasModificationFlag(EntityModificationFlag.AbilitiesDisabled).Should().BeTrue(
            "flags are a list: the duplicate removed only its own");
        unit.Stats.Vision!.MaxAmount.Should().Be(6, "the duplicate's initial modification was restored");
    }

    [Fact]
    public void ApplyBehaviour_ShouldStackStackableBehaviours()
    {
        var unit = Soldier();
        var first = new Buff(Blueprint(canStack: true));
        var second = new Buff(Blueprint(canStack: true));

        unit.ApplyBehaviour(first, null, true);
        unit.ApplyBehaviour(second, null, true);

        unit.Behaviours.Should().Equal(first, second);
        first.Stack.Should().Contain(second);
        second.Stack.Should().Contain(first);
        unit.Stats.Vision!.MaxAmount.Should().Be(8);
    }

    [Fact]
    public void ApplyBehaviour_WithoutNotifyingOthers_ShouldKeepADuplicate()
    {
        var unit = Soldier();
        var first = new Buff(Blueprint());
        var second = new Buff(Blueprint());
        unit.ApplyBehaviour(first, null, true);

        unit.ApplyBehaviour(second, null, false);

        unit.Behaviours.Should().Equal(first, second);
    }
}
