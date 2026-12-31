using FluentAssertions;
using LowAgeCommon;
using Moq;

namespace LowAgeTests.Core;

using Research = LowAgeCore.Research;

/// <summary>
/// The core research ability: the selected research's cost, reservation and gaining the research.
/// </summary>
public class ResearchTests
{
    private static readonly Data.ResearchDefinition Definition = new(new ResearchId("test-poisoned-slits"),
        "Poisoned Slits", "", FactionId.Revelators);
    private static readonly ResearchId Slits = Definition.Id;
    private static readonly Blueprint Content = new TestContent().With(Definition).Build();

    private readonly ResourceLedger _resources = new(Content, [CoreTestData.Revelators]);
    private readonly ResearchState _research = new(Content, [CoreTestData.Revelators]);
    private TurnPhase _phase = TurnPhase.Planning;

    private readonly EntityRegistry _registry = new();
    private readonly EffectContext _effects;

    public ResearchTests()
    {
        _effects = new EffectContext
        {
            Content = Content, Resources = _resources, Research = _research, Entities = _registry,
            Tiles = new TileGrid(new Vector2Int(9, 9), Content.Tiles), MapSize = new Vector2Int(9, 9),
            Host = Mock.Of<IEffectHost>()
        };
    }

    private Research Create()
    {
        var owner = (LowAgeCore.Unit)_registry.Create(TestBlueprints.Unit(faction: FactionId.Revelators),
            CoreTestData.Revelators, Guid.NewGuid());
        owner.Complete();
        owner.ActionEconomy.Config.MaxAbilitiesInPlanningPhase = 1;
        owner.ActionEconomy.Restore(TurnPhase.Planning);
        return new Research(new Data.Research(new AbilityId("test-research"), "Test", "",
            [new Selection<ResearchId>(Slits, cost: [new Payment(ResourceId.Scraps, 2)])]), _resources)
        {
            Owner = owner,
            Services = new AbilityServices
            {
                Resources = _resources,
                Research = _research,
                CurrentPhase = () => _phase,
                Effects = () => _effects,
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

        sut.ValidateActivation(Request(true)).IsValid.Should().BeTrue();
        _phase = TurnPhase.Action;
        sut.ValidateActivation(Request(true)).IsValid.Should().BeFalse();
    }

    [Fact]
    public void ReserveResources_ShouldPayTheSelectedResearchsConsumableCost_WhenUsed()
    {
        var sut = Create();
        _resources.RequestGain(CoreTestData.Revelators, [new Payment(ResourceId.Scraps, 5)]);
        var scrapsBefore = Scraps();

        var (result, focus) = sut.Activate(Request(true));

        result.IsValid.Should().BeTrue();
        focus!.Reservation.ReservedConsumableResources.Should().BeEquivalentTo([new Payment(ResourceId.Scraps, 2)]);
        Scraps().Should().Be(scrapsBefore - 2);
    }

    [Fact]
    public void Execute_ShouldGainTheFocusedResearch()
    {
        var sut = Create();
        var focus = new ResearchFocus
        {
            ResearchId = Slits,
            Reservation = new AbilityReservationResult
            {
                PlayerStableId = CoreTestData.Revelators.StableId, ActionWasReserved = false,
                ReservedConsumableResources = []
            }
        };

        sut.ExecutePostPaymentAndDetermineIfPaymentCompleted(focus).Should().BeTrue("no non-consumable cost");
        sut.ExecuteFocus(focus);

        _research.GetResearchByPlayer(CoreTestData.Revelators).Should().Contain(Slits);
    }

    [Fact]
    public void CanAfford_ShouldNeedTheConsumableCost_UntilItIsStarted()
    {
        var sut = Create();
        sut.CanAfford(Slits).Should().BeFalse("it costs 2 scraps");

        _resources.RequestGain(CoreTestData.Revelators, [new Payment(ResourceId.Scraps, 2)]);
        sut.CanAfford(Slits).Should().BeTrue();

        _resources.RequestPayment(CoreTestData.Revelators, [new Payment(ResourceId.Scraps, 2)], false);
        _research.KeepPaidSoFar(CoreTestData.Revelators, Slits, []);
        sut.CanAfford(Slits).Should().BeTrue("started before, its cost is paid");
    }

    private static ResearchRequest Request(bool useConsumableResources) => new()
    {
        ResearchId = Slits, UseConsumableResources = useConsumableResources
    };

    private int Scraps() => _resources.GetCurrentPlayerStockpile(CoreTestData.Revelators)
        .Where(p => p.Resource.Equals(ResourceId.Scraps))
        .Sum(p => p.Amount);

    [Fact]
    public void AResearchWorkedOnElsewhere_ShouldBeRefused_WithoutPaying_UntilTheOtherStops()
    {
        _resources.RequestGain(CoreTestData.Revelators, [new Payment(ResourceId.Scraps, 10)]);
        var (sut, other) = (Offered(), Offered());
        other.Activate(Request(true)).Result.IsValid.Should().BeTrue();
        var scraps = Scraps();

        sut.IsResearchedElsewhere(Slits).Should().BeTrue();
        other.IsResearchedElsewhere(Slits).Should().BeFalse("it works on it itself");
        sut.IsSelectable(Slits).Should().BeFalse();
        var (result, focus) = sut.Activate(Request(true));
        result.Message.Should().Be("This is already being worked on elsewhere.");
        focus.Should().BeNull();
        sut.FocusQueue.Should().BeEmpty();
        Scraps().Should().Be(scraps, "nothing is paid for it");

        other.CancelActivations();
        sut.IsSelectable(Slits).Should().BeTrue();
        sut.Activate(Request(true)).Result.IsValid.Should().BeTrue();
        return;

        Research Offered()
        {
            var ability = Create();
            ability.Owner.PopulateAbilities([ability.Blueprint.Id], new TestContent().With(ability.Blueprint).Build(),
                ability.Services);
            return (Research)ability.Owner.GetAbility(ability.Blueprint.Id)!;
        }
    }
}
