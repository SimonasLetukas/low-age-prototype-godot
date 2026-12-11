using FluentAssertions;

namespace LowAgeTests.Core;

using Ability = LowAgeCore.Ability;

/// <summary>
/// Abilities owned by core actors, and what the actors work on.
/// </summary>
public class ActorAbilitiesTests
{
    private static readonly Data.Instant First = new(new AbilityId("test-first"), TurnPhase.Planning, "", "", "", []);
    private static readonly Data.Toggle NotImplemented = new(new AbilityId("test-toggle"), TurnPhase.Action, "", "", 
        "", [], []);
    private static readonly Data.Instant Second = new(new AbilityId("test-second"), TurnPhase.Action, "", "", "", []);

    /// <summary>A unit with two implemented abilities and a toggle between them (toggles are not implemented).</summary>
    private static readonly Data.Unit UnitWithAbilities = TestBlueprints.Unit(
        abilities: [First.Id, NotImplemented.Id, Second.Id]);

    private static readonly Blueprint Content = new TestContent()
        .With(First, NotImplemented, Second)
        .With(UnitWithAbilities)
        .Build();

    private readonly ResourceLedger _resources = new(Content, [CoreTestData.Uee]);

    private AbilityServices Services() => new()
    {
        Resources = _resources,
        Research = new ResearchState(Content, [CoreTestData.Uee]),
        CurrentPhase = () => TurnPhase.Planning,
        Effects = () => throw new InvalidOperationException("No effects in these tests."),
        Perspective = () => CoreTestData.Uee,
        LoadingSavedGame = () => false,
        TrackedEntitiesByPassive = new Dictionary<LowAgeCore.Passive, HashSet<LowAgeCore.Entity>>()
    };

    private LowAgeCore.Unit Create(Data.Unit blueprint) => new(blueprint, CoreTestData.Uee, Guid.NewGuid());

    [Fact]
    public void PopulateAbilities_ShouldAddEachImplementedAbilityOnce_InContentOrder_AndNotifyIt()
    {
        var blueprint = UnitWithAbilities;
        var sut = Create(blueprint);
        var added = new List<Ability>();
        sut.AbilityAdded += added.Add;

        sut.PopulateAbilities(blueprint.Abilities.Concat(blueprint.Abilities), Content, Services());

        sut.Abilities.Select(a => a.Blueprint.Id).Should().Equal(First.Id, Second.Id);
        added.Should().Equal(sut.Abilities);
        sut.Abilities.Should().AllSatisfy(a => a.Owner.Should().BeSameAs(sut));
        sut.GetAbility(sut.Abilities[0].Blueprint.Id).Should().BeSameAs(sut.Abilities[0]);
    }

    [Fact]
    public void WorkingOn_ShouldBeAddedOnce_AndRemovedPerAbility()
    {
        var blueprint = UnitWithAbilities;
        var sut = Create(blueprint);
        sut.PopulateAbilities(blueprint.Abilities, Content, Services());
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
        var blueprint = UnitWithAbilities;
        var sut = Create(blueprint);
        sut.PopulateAbilities(blueprint.Abilities, Content, Services());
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
