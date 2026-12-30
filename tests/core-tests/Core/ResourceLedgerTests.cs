using FluentAssertions;

namespace LowAgeTests.Core;

public class ResourceLedgerTests
{
    private static readonly Data.Resource Faith = new(ResourceId.Faith, nameof(ResourceId.Faith), "",
        hasLimit: false, isConsumable: false, hasBank: false);
    private static readonly Data.Resource MeleeWeapon = new(ResourceId.MeleeWeapon, nameof(ResourceId.MeleeWeapon), 
        "", hasLimit: false, isConsumable: true, hasBank: true);

    private readonly ResourceLedger _sut = new(new TestContent()
        .With(Faith, MeleeWeapon)
        .With(new Data.Faction(FactionId.Revelators, "", "", [ResourceId.Scraps, ResourceId.MeleeWeapon],
                TestBlueprints.Start([], new Payment(ResourceId.Scraps, 17), new Payment(ResourceId.MeleeWeapon, 4))),
            new Data.Faction(FactionId.Uee, "", "", [ResourceId.Scraps, ResourceId.Celestium, ResourceId.Faith],
                TestBlueprints.Start([], new Payment(ResourceId.Scraps, 17))))
        .Build(), [CoreTestData.Revelators, CoreTestData.Uee]);

    private int Amount(Player player, ResourceId resource) => _sut.GetCurrentPlayerStockpile(player)
        .Where(p => p.Resource.Equals(resource)).Sum(p => p.Amount);

    [Fact]
    public void Stockpile_ShouldContainFactionResourcesAtZero_WhenCreated()
    {
        _sut.GetCurrentPlayerStockpile(CoreTestData.Uee).Select(p => p.Resource)
            .Should().BeEquivalentTo([ResourceId.Scraps, ResourceId.Celestium, ResourceId.Faith]);
        _sut.GetCurrentPlayerStockpile(CoreTestData.Uee).Should().OnlyContain(p => p.Amount == 0);
    }

    [Fact]
    public void StartPlanningPhase_ShouldAddFactionStartingResources_OnlyOnFirstTurn()
    {
        var updates = new List<Player>();
        _sut.PlayerResourcesUpdated += (player, _) => updates.Add(player);

        _sut.StartPlanningPhase(turn: 1);
        _sut.StartPlanningPhase(turn: 2);

        Amount(CoreTestData.Revelators, ResourceId.Scraps).Should().Be(17);
        Amount(CoreTestData.Revelators, ResourceId.MeleeWeapon).Should().Be(4);
        Amount(CoreTestData.Uee, ResourceId.Scraps).Should().Be(17);
        updates.Should().Contain([CoreTestData.Revelators, CoreTestData.Uee]);
    }

    [Fact]
    public void RequestPayment_ShouldSubtractAndRaiseSpent_WhenStockpileIsSufficient()
    {
        _sut.StartPlanningPhase(turn: 1);
        var spent = new List<(Player, IList<Payment>, bool)>();
        _sut.ResourcesSpent += (player, payment, isRefund) => spent.Add((player, payment, isRefund));

        _sut.RequestPayment(CoreTestData.Uee, [new Payment(ResourceId.Scraps, 10)], isRefund: false);

        Amount(CoreTestData.Uee, ResourceId.Scraps).Should().Be(7);
        spent.Should().ContainSingle().Which.Item1.Should().Be(CoreTestData.Uee);
    }

    [Fact]
    public void RequestPayment_ShouldChangeNothing_WhenStockpileIsInsufficient()
    {
        _sut.StartPlanningPhase(turn: 1);
        var spent = 0;
        _sut.ResourcesSpent += (_, _, _) => spent++;

        _sut.RequestPayment(CoreTestData.Uee, [new Payment(ResourceId.Scraps, 18)], isRefund: false);

        Amount(CoreTestData.Uee, ResourceId.Scraps).Should().Be(17);
        spent.Should().Be(0);
    }

    [Fact]
    public void RequestPayment_ShouldGiveResourcesBack_WhenRefund()
    {
        _sut.StartPlanningPhase(turn: 1);
        _sut.RequestPayment(CoreTestData.Uee, [new Payment(ResourceId.Scraps, 10)], isRefund: false);

        _sut.RequestPayment(CoreTestData.Uee, [new Payment(ResourceId.Scraps, 10)], isRefund: true);

        Amount(CoreTestData.Uee, ResourceId.Scraps).Should().Be(17);
    }

    [Fact]
    public void StartPlanningPhase_ShouldCollectIncome_FromRegisteredFreeProvider()
    {
        _sut.RegisterIncomeProvider(Provider(CoreTestData.Uee, [new Payment(ResourceId.Scraps, 5)], cost: []));

        _sut.StartPlanningPhase(turn: 2);

        Amount(CoreTestData.Uee, ResourceId.Scraps).Should().Be(5);
        Amount(CoreTestData.Revelators, ResourceId.Scraps).Should().Be(0);
        _sut.GetMaximumPlayerIncome(CoreTestData.Uee).Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new Payment(ResourceId.Scraps, 5));
    }

    [Fact]
    public void StartPlanningPhase_ShouldStopCollectingIncome_WhenProviderUnregistered()
    {
        var provider = Provider(CoreTestData.Uee, [new Payment(ResourceId.Scraps, 5)], cost: []);
        _sut.RegisterIncomeProvider(provider);
        _sut.UnregisterIncomeProvider(provider);

        _sut.StartPlanningPhase(turn: 2);

        Amount(CoreTestData.Uee, ResourceId.Scraps).Should().Be(0);
    }

    [Fact]
    public void ResourceCalculations_ShouldSplitConsumableFromNonConsumable_UsingResourceDefinitions()
    {
        IList<Payment> cost = [new Payment(ResourceId.Scraps, 3), new Payment(ResourceId.Celestium, 2)];

        _sut.GetConsumableResources(cost).Should().ContainSingle().Which.Resource.Should().Be(ResourceId.Scraps);
        _sut.GetNonConsumableResources(cost).Should().ContainSingle().Which.Resource.Should().Be(ResourceId.Celestium);
        _sut.StringifyResources(cost).Should().Be("3 Scraps, 2 Celestium");
    }

    private static IncomeProvider Provider(Player player, IList<Payment> gained, IList<Payment> cost) => new()
    {
        Id = Guid.NewGuid(),
        EntityId = Guid.NewGuid(),
        Player = player,
        ProviderType = new BehaviourId("behaviour-test-income"),
        ResourcesGained = gained,
        DiminishingReturn = 0,
        InstantUpdate = false,
        Cost = cost,
        OverflowPayment = false,
        WaitForAvailableStorage = false
    };
}
