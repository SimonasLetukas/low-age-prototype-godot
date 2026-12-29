using FluentAssertions;

namespace LowAgeTests.Core;

/// <summary>Content the rules can't play as written is found (<see cref="LowAgeCore.ContentChecks"/>).</summary>
public class ContentChecksTests
{
    private static readonly Data.AttackReach MeleeReach = new(AttackType.Melee);

    [Fact]
    public void AnAttacksReach_ShouldBeFound_WhereThereIsNoOwnersAttackToFollow_OrOnAnOwnerWithoutThatAttack()
    {
        var search = new Data.Search(new EffectId("test-reach-search"), MeleeReach, SearchHeight.HighestPossible, [], [],
            [], Location.Self);
        var mask = new Data.MaskProvider(new BehaviourId("test-reach-mask"), "", "", new MaskId("test-mask"), MeleeReach);
        var leashed = new Data.Target(new AbilityId("test-reach-leash"), TurnPhase.Action, "", "", new Data.Circle(2),
            [], leashArea: MeleeReach);
        var intoItself = new Data.Build(new AbilityId("test-reach-into-itself"), "", "", MeleeReach, true, []);
        var reaching = new Data.Build(new AbilityId("test-reach-build"), "", "", MeleeReach, false, []);
        var withMelee = TestBlueprints.Unit("test-with-melee", meleeAttack: 1, abilities: [reaching.Id]);
        var withoutMelee = TestBlueprints.Unit("test-without-melee", rangedAttack: 1, abilities: [reaching.Id]);
        var content = new TestContent()
            .With(withMelee, withoutMelee)
            .With(search)
            .With(mask)
            .With(leashed, intoItself, reaching)
            .Build();

        var problems = LowAgeCore.ContentChecks.AttackReachProblems(content).ToList();

        problems.Should().HaveCount(5);
        problems.Should().Contain(problem => problem.StartsWith("test-reach-search"));
        problems.Should().Contain(problem => problem.StartsWith("test-reach-mask"));
        problems.Should().Contain(problem => problem.StartsWith("test-reach-leash"));
        problems.Should().Contain(problem => problem.StartsWith("test-reach-into-itself"));
        problems.Should().Contain(problem => problem.StartsWith("test-without-melee"), "it has no melee attack");
    }

    [Fact]
    public void ACounter_ShouldBeFound_WhenItCantBePlayedAsWritten_AndAModificationOfWhatIsNoCounterOrOfItsMaximum()
    {
        static Data.Counter Counting(string id, int max, int trigger, bool separateDurations = false)
            => new(new BehaviourId(id), "", "", max, trigger, [], separateDurations: separateDurations);
        var fine = Counting("test-fine", 3, 3);
        var buff = new Data.Buff(new BehaviourId("test-buff"), "", "");
        var content = new TestContent()
            .With(fine, Counting("test-unreachable", 3, 4), Counting("test-never", 3, 0),
                Counting("test-separate", 3, 1, separateDurations: true), buff)
            .With(
                new Data.ModifyCounter(new EffectId("test-add"), [fine.Id], Change.AddCurrent, 1),
                new Data.ModifyCounter(new EffectId("test-add-max"), [fine.Id], Change.AddMax, 1),
                new Data.ModifyCounter(new EffectId("test-add-to-buff"), [buff.Id], Change.AddCurrent, 1))
            .Build();

        var problems = LowAgeCore.ContentChecks.CounterProblems(content).ToList();

        problems.Select(problem => problem.Split(':')[0]).Should().BeEquivalentTo("test-unreachable", "test-never",
            "test-separate", "test-add-max", "test-add-to-buff");
    }

    [Fact]
    public void ADurationModification_ShouldBeFound_WhenItChangesNoCountdown_OrNotByWholeCountsAddedTakenOrSet()
    {
        static Data.Buff Modifying(string id, Change change, float amount, string modified)
            => new(new BehaviourId(id), "", "",
                finalModifications: [new DurationModification(change, amount, new BehaviourId(modified))]);
        var content = new TestContent()
            .With(new Data.Wait(new BehaviourId("test-wait"), "", "", Data.EndsAt.StartOf.Next.Planning),
                new Data.Buff(new BehaviourId("test-lasting"), "", "", endsAt: Data.EndsAt.Death),
                Modifying("test-fine", Change.SubtractCurrent, 1, "test-wait"),
                Modifying("test-multiplied", Change.MultiplyCurrent, 2, "test-wait"),
                Modifying("test-of-maximum", Change.AddMax, 1, "test-wait"),
                Modifying("test-by-half", Change.AddCurrent, 0.5f, "test-wait"),
                Modifying("test-of-lasting", Change.AddCurrent, 1, "test-lasting"),
                Modifying("test-of-nothing", Change.AddCurrent, 1, "test-missing"))
            .Build();

        var problems = LowAgeCore.ContentChecks.DurationModificationProblems(content).ToList();

        problems.Select(problem => problem.Split(':')[0]).Should().BeEquivalentTo("test-multiplied", "test-of-maximum",
            "test-by-half", "test-of-lasting", "test-of-nothing");
    }
}
