using FluentAssertions;
using LowAgeCommon;
using Moq;
using EndsAt = LowAgeData.EndsAt;

namespace LowAgeTests.Core;

using Instant = LowAgeCore.Instant;

/// <summary>
/// The core instant ability: validation, focus, payment and execution of its effects on its owner.
/// </summary>
public class InstantTests
{
    private static readonly EffectId Lose = new("test-lose");

    private readonly ResourceLedger _resources = new(CoreTestData.Blueprint, [CoreTestData.Uee]);
    private readonly EffectContext _effects;
    private readonly List<Player> _lost = [];
    private TurnPhase _phase = TurnPhase.Planning;

    public InstantTests()
    {
        var content = new Blueprint
        {
            Behaviours = CoreTestData.Blueprint.Behaviours,
            Abilities = CoreTestData.Blueprint.Abilities,
            Tiles = CoreTestData.Blueprint.Tiles,
            Effects = [new Data.ModifyPlayer(Lose, Location.Self, [PlayerModificationFlag.GameLost])]
        };
        _effects = new EffectContext
        {
            Content = content, Resources = _resources,
            Research = new ResearchState(CoreTestData.Blueprint, [CoreTestData.Uee]),
            Entities = new EntityRegistry(), Tiles = new TileGrid(Vector2Int.One, CoreTestData.Blueprint.Tiles),
            MapSize = Vector2Int.One, Host = Mock.Of<IEffectHost>()
        };
        _effects.GameLost += _lost.Add;
    }

    private Instant Create(EndsAt? cooldown = null)
    {
        var owner = new LowAgeCore.Unit(CoreTestData.Blueprint.Entities.Units.First(), CoreTestData.Uee,
            Guid.NewGuid());
        owner.ActionEconomy.Config.MaxAbilitiesInPlanningPhase = 1;
        owner.ActionEconomy.Restore(TurnPhase.Planning);
        return new Instant(new Data.Instant(new AbilityId("test-instant"), TurnPhase.Planning, "Test", "", "", [Lose],
            cooldown: cooldown), _resources)
        {
            Owner = owner,
            Services = new AbilityServices
            {
                Resources = _resources,
                Research = _effects.Research,
                CurrentPhase = () => _phase,
                Effects = () => _effects,
                Perspective = () => CoreTestData.Uee,
                LoadingSavedGame = () => false,
                TrackedEntitiesByPassive = new Dictionary<LowAgeCore.Passive, HashSet<LowAgeCore.Entity>>()
            }
        };
    }

    [Fact]
    public void ValidateActivation_ShouldPass_InItsPhase_WithTheActionAvailable()
    {
        Create().ValidateActivation(false, true, true).IsValid.Should().BeTrue();
    }

    [Fact]
    public void ValidateActivation_ShouldFail_OutsideItsPhase()
    {
        var sut = Create();
        _phase = TurnPhase.Action;

        sut.ValidateActivation(false, true, true).IsValid.Should().BeFalse();
    }

    [Fact]
    public void Execute_ShouldRunTheEffectsOnTheOwner_AndStartTheCooldown()
    {
        var sut = Create(EndsAt.EndOf.Next.ActionPhase);
        var focus = sut.CreateFocus(new AbilityReservationResult
        {
            PlayerStableId = CoreTestData.Uee.StableId, ActionWasReserved = true, ReservedConsumableResources = []
        });

        sut.IsPaymentComplete(focus).Should().BeTrue("it has no non-consumable cost");
        sut.Execute(focus);

        _lost.Should().Equal(CoreTestData.Uee);
        sut.Cooldown.HasCompleted().Should().BeFalse();
        sut.ValidateActivation(false, true, true).IsValid.Should().BeFalse("the cooldown runs");
    }
}
