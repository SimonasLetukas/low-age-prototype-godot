using FluentAssertions;

namespace LowAgeTests.Core;

/// <summary>
/// What can be chosen from build and research selections, and the research an ability still needs.
/// </summary>
public class SelectionTests
{
    private static readonly Data.ResearchDefinition Slits = new(new ResearchId("test-slits"), "", "",
        FactionId.Revelators, "");
    private static readonly Data.ResearchDefinition Claws = new(new ResearchId("test-claws"), "", "",
        FactionId.Revelators, "");
    private static readonly Data.Unit Plain = TestBlueprints.Unit("test-plain");
    private static readonly Data.Unit Advanced = TestBlueprints.Unit("test-advanced");
    private static readonly Data.Unit Unique = TestBlueprints.Unit("test-unique");
    private static readonly Blueprint Content = new TestContent()
        .With(Slits, Claws)
        .With(Plain, Advanced, Unique)
        .Build();

    private readonly ResourceLedger _resources = new(Content, [CoreTestData.Revelators]);
    private readonly ResearchState _research = new(Content, [CoreTestData.Revelators]);

    private AbilityServices Services(bool researchEnabled) => new()
    {
        Resources = _resources,
        Research = _research,
        CurrentPhase = () => TurnPhase.Planning,
        Effects = () => throw new InvalidOperationException("No effects in these tests."),
        Perspective = () => CoreTestData.Revelators,
        LoadingSavedGame = () => false,
        TrackedEntitiesByPassive = new Dictionary<LowAgeCore.Passive, HashSet<LowAgeCore.Entity>>(),
        Options = new GameOptions(ResearchEnabled: researchEnabled)
    };

    private LowAgeCore.Unit Owner() => new(Plain, CoreTestData.Revelators, Guid.NewGuid());

    private LowAgeCore.Build Build(bool researchEnabled) => new(new Data.Build(new AbilityId("test-build"), "", "",
        "", new Circle(1), false,
        [
            new Selection<EntityId>(Plain.Id),
            new Selection<EntityId>(Advanced.Id, researchNeeded: [Slits.Id]),
            new Selection<EntityId>(Unique.Id, grayOutIfAlreadyExists: true)
        ]), _resources) { Owner = Owner(), Services = Services(researchEnabled) };

    private LowAgeCore.Research Research(bool researchEnabled) => new(new Data.Research(new AbilityId(
        "test-research"), "", "", "",
        [
            new Selection<ResearchId>(Slits.Id, grayOutIfAlreadyExists: true),
            new Selection<ResearchId>(Claws.Id, researchNeeded: [Slits.Id])
        ]), _resources) { Owner = Owner(), Services = Services(researchEnabled) };

    [Fact]
    public void Build_ShouldOfferItemsNeedingResearch_OnlyWhenResearchIsNotPlayed_AndNeverGreyedOutOnes()
    {
        var withResearch = Build(researchEnabled: true);
        var withoutResearch = Build(researchEnabled: false);

        withResearch.IsSelectable(Plain.Id).Should().BeTrue();
        withResearch.IsSelectable(Advanced.Id).Should().BeFalse();
        withoutResearch.IsSelectable(Advanced.Id).Should().BeTrue();
        withoutResearch.IsSelectable(Unique.Id).Should().BeFalse();
    }

    [Fact]
    public void Research_ShouldNotOfferWhatThePlayerAlreadyHas_WhenGreyedOut()
    {
        var sut = Research(researchEnabled: true);

        sut.IsSelectable(Slits.Id).Should().BeTrue();
        sut.IsSelectable(Claws.Id).Should().BeFalse("it needs research while research is played");

        _research.GainResearch(CoreTestData.Revelators, Slits.Id);
        sut.IsSelectable(Slits.Id).Should().BeFalse("the player has it");
    }

    [Fact]
    public void MissingResearch_ShouldBeWhatTheAbilityNeeds_AndThePlayerLacks()
    {
        var sut = new LowAgeCore.Instant(new Data.Instant(new AbilityId("test-instant"), TurnPhase.Planning, "", "",
            "", [], researchNeeded: [Slits.Id, Claws.Id]), _resources) { Owner = Owner(), Services = Services(true) };

        _research.GainResearch(CoreTestData.Revelators, Slits.Id);

        sut.MissingResearch().Should().Equal(Claws.Id);
    }
}
