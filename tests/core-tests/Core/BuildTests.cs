using FluentAssertions;
using LowAgeCommon;
using Moq;

namespace LowAgeTests.Core;

using Build = LowAgeCore.Build;
using Ability = LowAgeCore.Ability;

/// <summary>
/// The core build ability: helping on an entity's build progress, leaving it, and advancing it to completion.
/// </summary>
public class BuildTests
{
    private static readonly Data.Structure Structure = TestBlueprints.Structure(health: 10);
    private static readonly Data.Unit Builder = TestBlueprints.Unit("test-builder");
    private static readonly Blueprint Content = new TestContent().With(Structure).With(Builder).Build();

    private readonly ResourceLedger _resources = new(Content, [CoreTestData.Uee]);
    private readonly EntityRegistry _registry = new();
    private readonly EffectContext _effects;
    private readonly Data.Structure _structure = Structure;

    public BuildTests()
    {
        _effects = new EffectContext
        {
            Content = Content, Resources = _resources,
            Research = new ResearchState(Content, [CoreTestData.Uee]),
            Entities = _registry, Tiles = new TileGrid(new Vector2Int(9, 9), Content.Tiles),
            MapSize = new Vector2Int(9, 9), Host = Mock.Of<IEffectHost>()
        };
    }

    private Build CreateBuilder(bool canHelp = true)
    {
        var owner = (LowAgeCore.Unit)_registry.Create(Builder, CoreTestData.Uee,
            Guid.NewGuid());
        return new Build(new Data.Build(new AbilityId("test-build"), "Build", "", "", new Circle(3), false,
            [new Selection<EntityId>(_structure.Id, cost: [new Payment(ResourceId.Celestium, 4)])],
            canHelp: canHelp, helpEfficiency: 1f), _resources)
        {
            Owner = owner,
            Services = new AbilityServices
            {
                Resources = _resources,
                Research = _effects.Research,
                CurrentPhase = () => TurnPhase.Planning,
                Effects = () => _effects,
                Perspective = () => CoreTestData.Uee,
                LoadingSavedGame = () => false,
                TrackedEntitiesByPassive = new Dictionary<LowAgeCore.Passive, HashSet<LowAgeCore.Entity>>()
            }
        };
    }

    private static BuildRequest Join(LowAgeCore.Entity entity) => new()
    {
        EntityToBuild = entity, EntityAlreadyPlaced = true, UseConsumableResources = false
    };

    private (LowAgeCore.Entity Entity, Buildable<Ability> Progress) Candidate()
    {
        var entity = _registry.Create(_structure, CoreTestData.Uee, Guid.NewGuid());
        var progress = new Buildable<Ability>(new Data.Buildable(new BehaviourId("test-buildable"), "", "", ""),
            _resources);
        entity.ApplyBehaviour(progress, null, false);
        progress.SetTotalCost([new Payment(ResourceId.Celestium, 4)]);
        entity.CreationProgress = progress;
        entity.ForceCandidate(Vector2Int.Zero, 1);
        return (entity, progress);
    }

    [Fact]
    public void JoinAndLeave_ShouldAddAndRemoveTheHelper_AndDestroyACandidateNobodyBuilds()
    {
        var sut = CreateBuilder();
        var (entity, progress) = Candidate();
        var helpersChanged = 0;
        progress.HelpersChanged += () => helpersChanged++;

        sut.HandleReservation(Join(entity));
        progress.Helpers.Keys.Should().Equal(sut);

        var refund = sut.Leave(entity);

        progress.Helpers.Should().BeEmpty();
        entity.Lifecycle.IsBeingDestroyed.Should().BeTrue("a candidate nobody builds anymore is dropped");
        refund.Should().BeEquivalentTo([new Payment(ResourceId.Celestium, 4)]);
        helpersChanged.Should().Be(2);
    }

    [Fact]
    public void Leave_ShouldKeepTheCandidate_WhileOthersStillBuildIt()
    {
        var first = CreateBuilder();
        var second = CreateBuilder();
        var (entity, _) = Candidate();
        first.HandleReservation(Join(entity));
        second.HandleReservation(Join(entity));

        first.Leave(entity).Should().BeEmpty();

        entity.Lifecycle.IsBeingDestroyed.Should().BeFalse();
    }

    [Fact]
    public void Advance_ShouldReportProgress_AndCompletion()
    {
        var sut = CreateBuilder();
        var (entity, progress) = Candidate();
        entity.TryPlace();
        sut.HandleReservation(Join(entity));
        var log = new List<string>();
        progress.ProgressUpdated += (_, _) => log.Add("progress");
        progress.Completed += () => log.Add("completed");
        var focus = new BuildFocus
        {
            EntityToBuildId = entity.InstanceId,
            Reservation = new AbilityReservationResult
            {
                PlayerStableId = CoreTestData.Uee.StableId, ActionWasReserved = true, ReservedConsumableResources = []
            }
        };
        _resources.RequestGain(CoreTestData.Uee, [new Payment(ResourceId.Celestium, 4)]);
        var requested = new List<BuildFocus>();
        sut.ExecutionRequested += requested.Add;

        sut.RequestExecution(focus);
        requested.Should().Equal(focus);
        focus.EfficiencyFactor.Should().Be(1f, "the efficiency is fixed when the execution is requested");
        sut.ExecutePostPaymentAndDetermineIfPaymentCompleted(focus);

        log.Should().NotBeEmpty();
        log.First().Should().Be("progress");
        sut.EntityOf(focus).Should().BeSameAs(entity);
    }

    [Fact]
    public void AMissingEntity_ShouldCountAsCompleted()
    {
        var sut = CreateBuilder();
        var focus = new BuildFocus
        {
            EntityToBuildId = Guid.NewGuid(),
            Reservation = new AbilityReservationResult
            {
                PlayerStableId = CoreTestData.Uee.StableId, ActionWasReserved = true, ReservedConsumableResources = []
            }
        };

        sut.ExecutePostPaymentAndDetermineIfPaymentCompleted(focus).Should().BeTrue();
        sut.WasAlreadyCompleted(focus).Should().BeTrue();
        sut.Invoking(b => b.ExecuteFocus(focus)).Should().NotThrow("there is nothing to clean up");
    }
}
