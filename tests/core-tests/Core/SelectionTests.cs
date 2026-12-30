using FluentAssertions;
using LowAgeCommon;
using Moq;

namespace LowAgeTests.Core;

/// <summary>
/// What can be chosen from build and research selections, and the research an ability still needs.
/// </summary>
public class SelectionTests
{
    private static readonly Data.ResearchDefinition Slits = new(new ResearchId("test-slits"), "", "",
        FactionId.Revelators);
    private static readonly Data.ResearchDefinition Claws = new(new ResearchId("test-claws"), "", "",
        FactionId.Revelators);
    private static readonly Data.Unit Plain = TestBlueprints.Unit("test-plain");
    private static readonly Data.Unit Advanced = TestBlueprints.Unit("test-advanced");
    private static readonly Data.Unit Unique = TestBlueprints.Unit("test-unique");
    private static readonly Blueprint Content = new TestContent()
        .With(Slits, Claws)
        .With(Plain, Advanced, Unique)
        .Build();

    private readonly ResourceLedger _resources = new(Content, [CoreTestData.Revelators, CoreTestData.Uee]);
    private readonly ResearchState _research = new(Content, [CoreTestData.Revelators, CoreTestData.Uee]);
    private readonly EntityRegistry _registry = new();
    private readonly EffectContext _effects;

    public SelectionTests()
    {
        _effects = new EffectContext
        {
            Content = Content, Resources = _resources, Research = _research, Entities = _registry,
            Tiles = new TileGrid(new Vector2Int(5, 5), Content.Tiles), MapSize = new Vector2Int(5, 5),
            Host = Mock.Of<IEffectHost>()
        };
    }

    private AbilityServices Services(bool researchEnabled) => new()
    {
        Resources = _resources,
        Research = _research,
        CurrentPhase = () => TurnPhase.Planning,
        Effects = () => _effects,
        Perspective = () => CoreTestData.Revelators,
        LoadingSavedGame = () => false,
        TrackedEntitiesByPassive = new Dictionary<LowAgeCore.Passive, HashSet<LowAgeCore.Entity>>(),
        Options = new GameOptions(ResearchEnabled: researchEnabled)
    };

    private static LowAgeCore.Unit Owner()
    {
        var owner = new LowAgeCore.Unit(Plain, CoreTestData.Revelators, Guid.NewGuid());
        owner.Complete();
        return owner;
    }

    private LowAgeCore.Build Build(bool researchEnabled) => new(new Data.Build(new AbilityId("test-build"), "", "",
        new Circle(1), false,
        [
            new Selection<EntityId>(Plain.Id),
            new Selection<EntityId>(Advanced.Id, researchNeeded: [Slits.Id]),
            new Selection<EntityId>(Unique.Id, grayOutIfAlreadyExists: true)
        ]), _resources) { Owner = Owner(), Services = Services(researchEnabled) };

    private LowAgeCore.Research Research(bool researchEnabled) => new(new Data.Research(new AbilityId(
        "test-research"), "", "",
        [
            new Selection<ResearchId>(Slits.Id, grayOutIfAlreadyExists: true),
            new Selection<ResearchId>(Claws.Id, researchNeeded: [Slits.Id])
        ]), _resources) { Owner = Owner(), Services = Services(researchEnabled) };

    [Fact]
    public void Build_ShouldOfferAnItemNeedingResearch_WhenResearchIsNotPlayed_OrOnceThePlayerHasIt()
    {
        var withResearch = Build(researchEnabled: true);
        var withoutResearch = Build(researchEnabled: false);

        withResearch.IsSelectable(Plain.Id).Should().BeTrue();
        withResearch.IsSelectable(Advanced.Id).Should().BeFalse("the player lacks slits");
        withoutResearch.IsSelectable(Advanced.Id).Should().BeTrue("research is not played");

        _research.GainResearch(CoreTestData.Revelators, Slits.Id);

        withResearch.IsSelectable(Advanced.Id).Should().BeTrue("the player has slits now");
    }

    [Fact]
    public void Build_ShouldRefuseAnItemNeedingResearch_ThePlayerLacks_WhileResearchIsPlayed()
    {
        var sut = Build(researchEnabled: true);
        var advanced = _registry.Create(Advanced, CoreTestData.Revelators, Guid.NewGuid());

        var result = sut.ValidateActivation(new BuildRequest
        {
            EntityToBuild = advanced, EntityAlreadyPlaced = false, UseConsumableResources = true
        });

        result.IsValid.Should().BeFalse();
        result.Message.Should().Contain("missing research");
    }

    [Fact]
    public void Build_ShouldGreyOutAnItem_OnlyWhileThePlayerHasOne()
    {
        var sut = Build(researchEnabled: false);
        sut.IsSelectable(Unique.Id).Should().BeTrue("the player has none");

        _registry.Create(Unique, CoreTestData.Uee, Guid.NewGuid()).ForceCandidate(new Vector2Int(1, 1), 1);
        sut.IsSelectable(Unique.Id).Should().BeTrue("only another player has one");

        var preview = _registry.Create(Unique, CoreTestData.Revelators, Guid.NewGuid());
        sut.IsSelectable(Unique.Id).Should().BeTrue("an entity being placed does not exist yet");

        preview.ForceCandidate(new Vector2Int(2, 2), 2);
        sut.IsSelectable(Unique.Id).Should().BeFalse("the player has one (a candidate)");
        sut.ValidateActivation(new BuildRequest
        {
            EntityToBuild = _registry.Create(Unique, CoreTestData.Revelators, Guid.NewGuid()),
            EntityAlreadyPlaced = false, UseConsumableResources = true
        }).Message.Should().Be("This already exists.");
    }

    [Fact]
    public void Research_ShouldOfferAnItemNeedingResearch_OnceThePlayerHasIt_AndNotWhatThePlayerAlreadyHas()
    {
        var sut = Research(researchEnabled: true);

        sut.IsSelectable(Slits.Id).Should().BeTrue();
        sut.IsSelectable(Claws.Id).Should().BeFalse("it needs slits while research is played");
        Research(researchEnabled: false).IsSelectable(Claws.Id).Should().BeTrue("research is not played");

        _research.GainResearch(CoreTestData.Revelators, Slits.Id);

        sut.IsSelectable(Slits.Id).Should().BeFalse("the player has it");
        sut.IsSelectable(Claws.Id).Should().BeTrue("the player has slits now");
    }

    [Fact]
    public void Research_ShouldRefuseAnItemNeedingResearch_AndWhatThePlayerAlreadyHas()
    {
        var sut = Research(researchEnabled: true);

        sut.ValidateActivation(Researching(Claws.Id)).Message.Should().Contain("missing research");

        _research.GainResearch(CoreTestData.Revelators, Slits.Id);

        sut.ValidateActivation(Researching(Slits.Id)).Message.Should().Be("This already exists.");
    }

    private static ResearchRequest Researching(ResearchId researchId) => new()
    {
        IsRequeued = false, UseConsumableResources = true, ResearchId = researchId
    };

    [Fact]
    public void MissingResearch_ShouldBeWhatTheAbilityNeeds_AndThePlayerLacks()
    {
        var sut = new LowAgeCore.Instant(new Data.Instant(new AbilityId("test-instant"), TurnPhase.Planning, "", "",
            [], researchNeeded: [Slits.Id, Claws.Id]), _resources) { Owner = Owner(), Services = Services(true) };

        _research.GainResearch(CoreTestData.Revelators, Slits.Id);

        sut.MissingResearch().Should().Equal(Claws.Id);
    }
}
