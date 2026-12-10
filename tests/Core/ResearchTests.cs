using FluentAssertions;

namespace LowAgeTests.Core;

using Research = LowAgeCore.Research;

/// <summary>
/// The core research ability: the selected research's cost, reservation and gaining the research.
/// </summary>
public class ResearchTests
{
    private static readonly ResearchId Slits = ResearchId.Revelators.PoisonedSlits;

    private readonly ResourceLedger _resources = new(CoreTestData.Blueprint, [CoreTestData.Revelators]);
    private readonly ResearchState _research = new(CoreTestData.Blueprint, [CoreTestData.Revelators]);
    private TurnPhase _phase = TurnPhase.Planning;

    private Research Create()
    {
        var owner = new LowAgeCore.Unit(CoreTestData.Blueprint.Entities.Units.First(), CoreTestData.Revelators,
            Guid.NewGuid());
        return new Research(new Data.Research(new AbilityId("test-research"), "Test", "", "",
            [new Selection<ResearchId>(Slits, cost: [new Payment(ResourceId.Scraps, 2)])]), _resources)
        {
            Owner = owner,
            Services = new AbilityServices
            {
                Resources = _resources,
                Research = _research,
                CurrentPhase = () => _phase,
                Effects = () => throw new InvalidOperationException("Research has no effects."),
                Perspective = () => CoreTestData.Revelators,
                LoadingSavedGame = () => false,
                TrackedEntitiesByPassive = new Dictionary<LowAgeCore.Passive, HashSet<LowAgeCore.Entity>>()
            }
        };
    }

    [Fact]
    public void ValidateActivation_ShouldNeedThePlanningPhase()
    {
        var sut = Create();
        _resources.RequestGain(CoreTestData.Revelators, [new Payment(ResourceId.Scraps, 5)]);

        sut.ValidateActivation(Slits, false, true, false).IsValid.Should().BeTrue();
        _phase = TurnPhase.Action;
        sut.ValidateActivation(Slits, false, true, false).IsValid.Should().BeFalse();
    }

    [Fact]
    public void ReserveResources_ShouldPayTheSelectedResearchsConsumableCost_WhenUsed()
    {
        var sut = Create();
        _resources.RequestGain(CoreTestData.Revelators, [new Payment(ResourceId.Scraps, 5)]);
        var scrapsBefore = Scraps();

        sut.ReserveResources(Slits, useConsumableResources: false).Should().BeEmpty();
        sut.ReserveResources(Slits, useConsumableResources: true).Should().BeEquivalentTo([new Payment(ResourceId.Scraps, 2)]);

        Scraps().Should().Be(scrapsBefore - 2);
    }

    [Fact]
    public void Execute_ShouldGainTheFocusedResearch()
    {
        var sut = Create();
        var focus = sut.CreateFocus(Slits, new AbilityReservationResult
        {
            PlayerStableId = CoreTestData.Revelators.StableId, ActionWasReserved = false,
            ReservedConsumableResources = []
        });

        sut.PayAndCheckCompleted(focus).Should().BeTrue("the research has no non-consumable cost");
        sut.Execute(focus);

        _research.GetResearchByPlayer(CoreTestData.Revelators).Should().Contain(Slits);
    }

    private int Scraps() => _resources.GetCurrentPlayerStockpile(CoreTestData.Revelators)
        .Where(p => p.Resource.Equals(ResourceId.Scraps))
        .Sum(p => p.Amount);
}
