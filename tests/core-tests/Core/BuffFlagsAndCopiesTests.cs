using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core;

using Buff = LowAgeCore.Buff;
using EffectChain = LowAgeCore.EffectChain;
using Entity = LowAgeCore.Entity;
using Game = LowAgeCore.Game;
using Unit = LowAgeCore.Unit;

/// <summary>
/// What a buff changes on an actor: a stat copied from another entity (<see cref="Data.StatCopyModification"/>), the
/// flags for attacks, moves and each phase's abilities (<see cref="LowAgeCore.Actor.Disables"/>), and taking them back
/// however the buff stops.
/// </summary>
public class BuffFlagsAndCopiesTests
{
    private static readonly Data.Instant Plan = new(new AbilityId("test-plan"), TurnPhase.Planning, "", "", []);
    private static readonly Data.Instant PlanOther = new(new AbilityId("test-plan-other"), TurnPhase.Planning, "", "",
        []);
    private static readonly Data.Instant Act = new(new AbilityId("test-act"), TurnPhase.Action, "", "", []);
    private static readonly Data.Passive Aura = new(new AbilityId("test-aura"), "", "");
    private static readonly Data.Passive Nature = new(new AbilityId("test-nature"), "", "", cannotBeDisabled: true);
    private static readonly Data.Unit Slow = TestBlueprints.Unit("test-slow", movement: 3, meleeAttack: 1,
        abilities: [Plan.Id, Act.Id, Aura.Id, Nature.Id]);
    private static readonly Data.Unit Fast = TestBlueprints.Unit("test-fast", movement: 6);

    private readonly Game _game = new(new TestContent().With(Slow, Fast).With(Plan, PlanOther, Act, Aura, Nature)
            .With(Copying("setmax-source", Change.SetMax, Location.Source, 0),
                Copying("setmax-origin", Change.SetMax, Location.Origin, 0),
                Copying("addmax-self", Change.AddMax, Location.Self, 1), Flagged("held", EntityModificationFlag.MovementDisabled),
                Flagged("bound", EntityModificationFlag.MovementDisabled),
                new Data.Buff(new BehaviourId("test-dazed"), "", "",
                    modificationFlags: [EntityModificationFlag.CannotAttack],
                    initialModifications: [new StatModification(Change.SubtractMax, 1, StatType.Movement)],
                    removeOnConditionsMet: true, restoreChangesOnEnd: true))
            .With(Applying("test-copying-setmax-source"), Applying("test-copying-setmax-origin"),
                Applying("test-copying-addmax-self"), Applying("test-held"), Applying("test-bound"),
                Applying("test-dazed")).Build(),
        [CoreTestData.Uee, CoreTestData.Revelators], CoreTestData.Uee);

    private static Data.Buff Copying(string name, Change change, Location from, float additional) => new(
        new BehaviourId($"test-copying-{name}"), "", "", initialModifications: [new StatCopyModification(change, from, additional, StatType.Movement)],
        restoreChangesOnEnd: true);

    private static Data.Buff Flagged(string name, EntityModificationFlag flag) => new(new BehaviourId($"test-{name}"),
        "", "", modificationFlags: [flag]);

    private static Data.ApplyBehaviour Applying(string buff) => new(new EffectId($"{buff}-apply"),
        [new BehaviourId(buff)], target: Location.Entity);

    public BuffFlagsAndCopiesTests()
    {
        _game.CreateMap(new Vector2Int(8, 8), new FakeMapView()).Initialize(IterateVector2Int
            .Positions(new Vector2Int(8, 8)).Select(position => (position, TileId.Grass)).ToList());
    }

    [Theory]
    [InlineData("test-copying-setmax-source", 6)]
    [InlineData("test-copying-setmax-origin", 6)]
    [InlineData("test-copying-addmax-self", 7)]
    public void AStatCopy_ShouldApplyTheStatOfTheEntityItCopiesFrom_AndBeGivenBackWhenTheBuffEnds(string buff,
        int movement)
    {
        var owner = Placed(Slow, new Vector2Int(1, 1));
        var source = Placed(Fast, new Vector2Int(3, 1));

        Run($"{buff}-apply", owner, source);

        owner.Movement.MaxAmount.Should().Be(movement, "6 copied from the source (who applied it, the chain's origin), "
                                                       + "or 3 + 3 + 1 copied from itself");
        owner.Behaviours.OfType<Buff>().Single().End(true);
        owner.Movement.MaxAmount.Should().Be(3);
    }

    [Fact]
    public void AFlagSetByTwoBuffs_ShouldStay_UntilBothEnd()
    {
        var owner = Placed(Slow, new Vector2Int(1, 1));
        Run("test-held-apply", owner, owner);
        Run("test-bound-apply", owner, owner);

        owner.Behaviours.OfType<Buff>().First().End(true);
        owner.ActionEconomy.MovementDisabled.Should().BeTrue("the other buff still holds it");

        owner.Behaviours.OfType<Buff>().Single().End(true);
        owner.ActionEconomy.MovementDisabled.Should().BeFalse();
    }

    [Fact]
    public void ABuffRemovedByItsTrigger_ShouldTakeBackItsFlagsAndModifications()
    {
        var owner = Placed(Slow, new Vector2Int(1, 1));
        Run("test-dazed-apply", owner, owner);
        owner.ActionEconomy.AttacksDisabled.Should().BeTrue();
        owner.Movement.MaxAmount.Should().Be(2);

        owner.Behaviours.OfType<Buff>().Single().OnTriggered();

        owner.Behaviours.Should().BeEmpty();
        owner.HasModificationFlag(EntityModificationFlag.CannotAttack).Should().BeFalse();
        owner.ActionEconomy.AttacksDisabled.Should().BeFalse();
        owner.Movement.MaxAmount.Should().Be(3, "removed without its effects of ending, but its changes taken back");
    }

    [Theory]
    [InlineData(nameof(EntityModificationFlag.AbilitiesDisabled), true, true, true)]
    [InlineData(nameof(EntityModificationFlag.FullyDisabled), true, true, true)]
    [InlineData(nameof(EntityModificationFlag.PlanningAbilitiesDisabled), true, false, false)]
    [InlineData(nameof(EntityModificationFlag.ActionAbilitiesDisabled), false, true, false)]
    [InlineData(nameof(EntityModificationFlag.MustExecuteAttack), false, true, false)]
    public void AFlag_ShouldDisableTheAbilitiesOfItsPhase_AReplacementToo(string flagName, bool planning, bool action,
        bool passive)
    {
        var owner = Placed(Slow, new Vector2Int(1, 1));
        var flag = typeof(EntityModificationFlag).GetProperty(flagName)!.GetValue(null) as EntityModificationFlag;

        owner.AddModificationFlag(flag!);

        owner.GetAbility(Plan.Id)!.Disabled.Should().Be(planning);
        owner.GetAbility(Act.Id)!.Disabled.Should().Be(action);
        owner.GetAbility(Aura.Id)!.Disabled.Should().Be(passive);
        owner.GetAbility(Nature.Id)!.Disabled.Should().BeFalse("nothing disables it");

        owner.ReplaceAbility(owner.GetAbility(Plan.Id)!, PlanOther);
        owner.GetAbility(PlanOther.Id)!.Disabled.Should().Be(planning, "a replacement follows the same rule");

        owner.RemoveModificationFlag(flag!);
        owner.Abilities.Should().OnlyContain(ability => ability.Disabled == false);
    }

    [Theory]
    [InlineData(false, nameof(EntityModificationFlag.CannotAttack), nameof(EntityModificationFlag.MovementDisabled))]
    [InlineData(false, nameof(EntityModificationFlag.CannotAttack), nameof(EntityModificationFlag.ActionAbilitiesDisabled))]
    [InlineData(false, nameof(EntityModificationFlag.MovementDisabled), nameof(EntityModificationFlag.ActionAbilitiesDisabled))]
    [InlineData(true, nameof(EntityModificationFlag.CannotAttack), nameof(EntityModificationFlag.MovementDisabled),
        nameof(EntityModificationFlag.ActionAbilitiesDisabled))]
    [InlineData(true, nameof(EntityModificationFlag.FullyDisabled))]
    public void AnActionCanHoldNothing_OnlyWithoutAttackMoveAndAbilityForIt(bool nothing, params string[] flagNames)
    {
        var owner = Placed(Slow, new Vector2Int(1, 1));
        owner.Stats.GetAttack(AttackType.Melee).Should().NotBeNull();
        owner.ActionHoldsNothing.Should().BeFalse();

        foreach (var name in flagNames)
            owner.AddModificationFlag((EntityModificationFlag)typeof(EntityModificationFlag).GetProperty(name)!
                .GetValue(null)!);

        owner.ActionHoldsNothing.Should().Be(nothing);
    }

    private Unit Placed(Data.Unit blueprint, Vector2Int at)
    {
        var unit = (Unit)_game.CreateEntity(blueprint, CoreTestData.Uee, Guid.NewGuid(), []);
        unit.ForceCandidate(at, 1);
        unit.TryPlace();
        return unit;
    }

    private void Run(string effect, Entity target, Entity initiator)
    {
        var chain = new EffectChain(_game.Effects, new EffectId(effect), [target], initiator.Player, initiator);
        chain.ValidateLast().IsValid.Should().BeTrue();
        chain.ExecuteLast();
    }
}
