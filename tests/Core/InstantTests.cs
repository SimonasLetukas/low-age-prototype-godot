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
        Create().ValidateActivation(new InstantRequest()).IsValid.Should().BeTrue();
    }

    [Fact]
    public void ValidateActivation_ShouldFail_OutsideItsPhase()
    {
        var sut = Create();
        _phase = TurnPhase.Action;

        sut.ValidateActivation(new InstantRequest()).IsValid.Should().BeFalse();
    }

    [Fact]
    public void Execute_ShouldRunTheEffectsOnTheOwner_AndStartTheCooldown()
    {
        var sut = Create(EndsAt.EndOf.Next.ActionPhase);
        var (result, focus) = sut.Activate(new InstantRequest());
        result.IsValid.Should().BeTrue();
        sut.IsActivated.Should().BeTrue();

        sut.ExecutePostPaymentAndDetermineIfPaymentCompleted(focus!).Should().BeTrue("it has no non-consumable cost");
        sut.ExecuteFocus(focus!);

        _lost.Should().Equal(CoreTestData.Uee);
        sut.Cooldown.HasCompleted().Should().BeFalse();
        sut.ValidateActivation(new InstantRequest { IsRequeued = true }).IsValid.Should().BeFalse("the cooldown runs");
    }

    [Fact]
    public void CancelActivation_ShouldDropTheFocus_AndRefundTheAction()
    {
        var sut = Create();
        sut.Activate(new InstantRequest());
        sut.Owner.ActionEconomy.CanUseAbilityAction.Should().BeFalse();
        sut.Owner.Lifecycle.ForceCandidate();
        sut.Owner.Lifecycle.MarkPlaced();
        sut.Owner.Lifecycle.MarkCompleted();

        sut.CancelActivation(new InstantRequest());

        sut.IsActivated.Should().BeFalse();
        sut.Owner.WorkingOn.Should().BeEmpty();
        sut.Owner.ActionEconomy.CanUseAbilityAction.Should().BeTrue();
    }
}
