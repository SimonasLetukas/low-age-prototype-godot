using FluentAssertions;

namespace LowAgeTests.Core;

public class ResearchStateTests
{
    private static readonly Data.ResearchDefinition Definition = new(new ResearchId("test-research"), "", "",
        FactionId.Revelators);

    private readonly ResearchState _sut = new(new TestContent().With(Definition).Build(),
        [CoreTestData.Revelators, CoreTestData.Uee]);

    [Fact]
    public void GainResearch_ShouldOnlyAffectThatPlayer()
    {
        var research = Definition.Id;

        _sut.GainResearch(CoreTestData.Revelators, research);

        _sut.GetResearchByPlayer(CoreTestData.Revelators).Should().BeEquivalentTo([research]);
        _sut.GetResearchByPlayer(CoreTestData.Uee).Should().BeEmpty();
    }

    [Fact]
    public void GainResearch_ShouldTellOnlyOfResearchThePlayerDidNotHave()
    {
        var gained = new List<(Player, ResearchId)>();
        _sut.ResearchGained += (player, research) => gained.Add((player, research));

        _sut.GainResearch(CoreTestData.Revelators, Definition.Id);
        _sut.GainResearch(CoreTestData.Revelators, Definition.Id);

        gained.Should().Equal((CoreTestData.Revelators, Definition.Id));
    }

    [Fact]
    public void WhatWasPaid_ShouldBeKeptPerPlayer_UntilTheResearchIsGained()
    {
        _sut.GetPaidSoFar(CoreTestData.Revelators, Definition.Id).Should().BeNull("not started");

        _sut.KeepPaidSoFar(CoreTestData.Revelators, Definition.Id, []);
        _sut.GetPaidSoFar(CoreTestData.Revelators, Definition.Id).Should().BeEmpty("started, with nothing to pay with");
        _sut.KeepPaidSoFar(CoreTestData.Revelators, Definition.Id, [new Payment(ResourceId.Celestium, 3)]);

        _sut.GetPaidSoFar(CoreTestData.Revelators, Definition.Id).Should()
            .BeEquivalentTo([new Payment(ResourceId.Celestium, 3)]);
        _sut.GetPaidSoFar(CoreTestData.Uee, Definition.Id).Should().BeNull();
        _sut.GetStartedByPlayer(CoreTestData.Revelators).Should().Equal(Definition.Id);

        _sut.GainResearch(CoreTestData.Revelators, Definition.Id);
        _sut.GetPaidSoFar(CoreTestData.Revelators, Definition.Id).Should().BeNull();
        _sut.GetStartedByPlayer(CoreTestData.Revelators).Should().BeEmpty();
    }

    [Fact]
    public void GetResearchById_ShouldReturnDefinitionFromBlueprint()
    {
        _sut.GetResearchById(Definition.Id).Should().BeSameAs(Definition);
    }

    [Fact]
    public void GetResearchByPlayer_ShouldAcceptAnotherInstanceOfTheSamePlayer()
    {
        var research = Definition.Id;
        _sut.GainResearch(CoreTestData.Uee, research);

        var reconnected = CoreTestData.CreatePlayer(stableId: 1, Data.FactionId.Uee);

        _sut.GetResearchByPlayer(reconnected).Should().Contain(research);
    }
}
