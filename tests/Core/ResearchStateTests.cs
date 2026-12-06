using FluentAssertions;
using LowAgeData.Domain.Researches;

namespace LowAgeTests.Core;

public class ResearchStateTests
{
    private readonly ResearchState _sut = new(CoreTestData.Blueprint, [CoreTestData.Revelators, CoreTestData.Uee]);

    [Fact]
    public void GainResearch_ShouldOnlyAffectThatPlayer()
    {
        var research = CoreTestData.Blueprint.Researches.First().Id;

        _sut.GainResearch(CoreTestData.Revelators, research);

        _sut.GetResearchByPlayer(CoreTestData.Revelators).Should().BeEquivalentTo([research]);
        _sut.GetResearchByPlayer(CoreTestData.Uee).Should().BeEmpty();
    }

    [Fact]
    public void GetResearchById_ShouldReturnDefinitionFromBlueprint()
    {
        var definition = CoreTestData.Blueprint.Researches.First();

        _sut.GetResearchById(definition.Id).Should().BeSameAs(definition);
    }

    [Fact]
    public void GetResearchByPlayer_ShouldAcceptAnotherInstanceOfTheSamePlayer()
    {
        var research = CoreTestData.Blueprint.Researches.First().Id;
        _sut.GainResearch(CoreTestData.Uee, research);

        var reconnected = CoreTestData.CreatePlayer(stableId: 1, LowAgeData.Domain.Factions.FactionId.Uee);

        _sut.GetResearchByPlayer(reconnected).Should().Contain(research);
    }
}
