using FluentAssertions;

namespace LowAgeTests.Core;

using Ability = LowAgeCore.Ability;

/// <summary>
/// Abilities owned by core actors, and what the actors work on.
/// </summary>
public class ActorAbilitiesTests
{
    private readonly ResourceLedger _resources = new(CoreTestData.Blueprint, [CoreTestData.Uee]);

    private AbilityServices Services() => new()
    {
        Resources = _resources,
        Research = new ResearchState(CoreTestData.Blueprint, [CoreTestData.Uee]),
        CurrentPhase = () => TurnPhase.Planning,
        Effects = () => throw new InvalidOperationException("No effects in these tests."),
        Perspective = () => CoreTestData.Uee,
        LoadingSavedGame = () => false,
        TrackedEntitiesByPassive = new Dictionary<LowAgeCore.Passive, HashSet<LowAgeCore.Entity>>()
    };

    private static Data.Unit UnitWithAbilities() => CoreTestData.Blueprint.Entities.Units
        .First(u => u.Abilities.Count >= 2);

    private LowAgeCore.Unit Create(Data.Unit blueprint) => new(blueprint, CoreTestData.Uee, Guid.NewGuid());

    [Fact]
    public void PopulateAbilities_ShouldAddEachImplementedAbilityOnce_InContentOrder_AndNotifyIt()
    {
        var blueprint = UnitWithAbilities();
        var sut = Create(blueprint);
        var added = new List<Ability>();
        sut.AbilityAdded += added.Add;

        sut.PopulateAbilities(blueprint.Abilities.Concat(blueprint.Abilities), CoreTestData.Blueprint, Services());

        var expected = CoreTestData.Blueprint.Abilities
            .Where(a => blueprint.Abilities.Contains(a.Id) && a is not Data.Toggle)
            .Select(a => a.Id);
        sut.Abilities.Select(a => a.Blueprint.Id).Should().Equal(expected);
        added.Should().Equal(sut.Abilities);
        sut.Abilities.Should().AllSatisfy(a => a.Owner.Should().BeSameAs(sut));
        sut.GetAbility(sut.Abilities[0].Blueprint.Id).Should().BeSameAs(sut.Abilities[0]);
    }

    [Fact]
    public void WorkingOn_ShouldBeAddedOnce_AndRemovedPerAbility()
    {
        var blueprint = UnitWithAbilities();
        var sut = Create(blueprint);
        sut.PopulateAbilities(blueprint.Abilities, CoreTestData.Blueprint, Services());
        var ability = sut.Abilities[0];

        sut.AddWorkingOnAbility(ability, TurnPhase.Planning, true).Should().BeTrue();
        sut.AddWorkingOnAbility(ability, TurnPhase.Planning, true).Should().BeFalse();
        sut.WorkingOn.Should().ContainSingle();

        sut.RemoveWorkingOnAbility(ability);
        sut.WorkingOn.Should().BeEmpty();
    }

    [Fact]
    public void RestoreActionEconomy_ShouldWait_WhileWorkingOnAnAbilityThatConsumedTheAction()
    {
        var blueprint = UnitWithAbilities();
        var sut = Create(blueprint);
        sut.PopulateAbilities(blueprint.Abilities, CoreTestData.Blueprint, Services());
        sut.Lifecycle.ForceCandidate();
        sut.Lifecycle.MarkPlaced();
        sut.Lifecycle.MarkCompleted();
        sut.ActionEconomy.Config.MaxAbilitiesInPlanningPhase = 1;
        sut.ActionEconomy.Restore(TurnPhase.Planning, false);
        sut.ActionEconomy.UsedAbilityAction();
        sut.AddWorkingOnAbility(sut.Abilities[0], TurnPhase.Planning, true);

        sut.RestoreActionEconomy(TurnPhase.Planning, true);
        sut.ActionEconomy.AbilityActions.Should().Be(0);

        sut.RemoveWorkingOnAbility(sut.Abilities[0]);
        sut.RestoreActionEconomy(TurnPhase.Planning, true);
        sut.ActionEconomy.AbilityActions.Should().Be(1);
    }
}
