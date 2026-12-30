using FluentAssertions;
using LowAgeCommon;
using MultipurposePathfinding;
using Moq;

namespace LowAgeTests.Core;

using Target = LowAgeCore.Target;

/// <summary>
/// The core target ability: target area, marking its target, focus and execution of its effects on the target.
/// </summary>
public class TargetTests
{
    private static readonly EffectId Hit = new("test-hit");
    private static readonly EffectId Blink = new("test-blink");
    private static readonly EffectId Mark = new("test-mark");
    private static readonly EffectId HitHurtStructure = new("test-hit-hurt-structure");
    private static readonly EffectId HitHurtUnit = new("test-hit-hurt-unit");

    private static Data.Damage HittingHurt(EffectId id, FilterFlag kind) => new(id, DamageType.Melee, new Data.Amount(3),
        target: Location.Entity, filters: [new SpecificFlag(kind)],
        validators: [new Data.Validator([new Condition(ConditionFlag.TargetDoesNotHaveFullHealth)])]);

    private readonly ResourceLedger _resources = new(TestContent.Default, [CoreTestData.Uee,
        CoreTestData.Revelators]);
    private readonly EntityRegistry _registry = new();
    private readonly TileGrid _grid = new(new Vector2Int(5, 5), TestContent.DefaultTiles);
    private readonly Mock<IEffectHost> _host = new();
    private readonly EffectContext _effects;
    private Player _perspective = CoreTestData.Uee;

    public TargetTests()
    {
        var content = new Blueprint
        {
            Behaviours = [],
            Abilities = [],
            Tiles = TestContent.DefaultTiles,
            Effects =
            [
                new Data.Damage(Hit, DamageType.Melee, new Data.Amount(3), target: Location.Entity),
                new Data.Teleport(Blink),
                new Data.ApplyBehaviour(Mark, []),
                HittingHurt(HitHurtStructure, FilterFlag.Structure), HittingHurt(HitHurtUnit, FilterFlag.Unit)
            ]
        };
        foreach (var position in IterateVector2Int.Positions(new Vector2Int(5, 5)))
        {
            _grid.AddGroundTile(position, TileId.Grass);
            _grid.SetPoint(new Point { Id = position.X * 5 + position.Y, Position = position,
                HighGroundAscensionLevel = 0, IsHighGround = false });
        }
        _effects = new EffectContext
        {
            Content = content, Resources = _resources,
            Research = new ResearchState(TestContent.Default, [CoreTestData.Uee, CoreTestData.Revelators]),
            Entities = _registry, Tiles = _grid, MapSize = new Vector2Int(5, 5), Host = _host.Object
        };
    }

    private LowAgeCore.Unit Place(Player player, int x, int y)
    {
        var unit = (LowAgeCore.Unit)_registry.Create(TestBlueprints.Unit(),
            player, Guid.NewGuid());
        unit.PrimaryPosition = new Vector2Int(x, y);
        unit.ForceCandidate(unit.PrimaryPosition, 1);
        unit.TryPlace();
        _grid.AddOccupation(unit);
        return unit;
    }

    private Target Create(LowAgeCore.Unit owner, int range = 1, EffectId? firstEffect = null,
        params EffectId[] moreEffects)
    {
        owner.Complete();
        owner.ActionEconomy.Config.MaxAbilitiesInPlanningPhase = 1;
        owner.ActionEconomy.Restore(TurnPhase.Planning);
        return new Target(new Data.Target(new AbilityId("test-target"), TurnPhase.Planning, "Test", "",
            new Circle(range), [firstEffect ?? Hit, .. moreEffects]), _resources)
        {
            Owner = owner,
            Services = new AbilityServices
            {
                Resources = _resources,
                Research = _effects.Research,
                CurrentPhase = () => TurnPhase.Planning,
                Effects = () => _effects,
                Perspective = () => _perspective,
                LoadingSavedGame = () => false,
                TrackedEntitiesByPassive = new Dictionary<LowAgeCore.Passive, HashSet<LowAgeCore.Entity>>()
            }
        };
    }

    private static AbilityReservationResult ReservedFor(Player player) => new()
    {
        PlayerStableId = player.StableId, ActionWasReserved = true, ReservedConsumableResources = []
    };

    [Theory]
    [InlineData("test-blink", true)]
    [InlineData("test-hit", false)]
    [InlineData("test-mark", false)]
    public void TargetsTiles_ShouldFollowTheFirstEffectsTargetLocation(string firstEffect, bool targetsTiles)
    {
        var sut = Create(Place(CoreTestData.Uee, 0, 0), firstEffect: new EffectId(firstEffect));

        sut.TargetsTiles.Should().Be(targetsTiles);
    }

    [Fact]
    public void ValidateActivation_ShouldNeedTheTargetWithinItsArea()
    {
        var owner = Place(CoreTestData.Uee, 0, 0);
        var near = Place(CoreTestData.Revelators, 1, 0);
        var far = Place(CoreTestData.Revelators, 4, 4);
        var sut = Create(owner);

        sut.ValidateActivation(new TargetRequest { Tile = null, Entity = near }).IsValid.Should().BeTrue();
        sut.ValidateActivation(new TargetRequest { Tile = null, Entity = far }).IsValid.Should().BeFalse();
    }

    [Fact]
    public void ValidateActivation_ShouldNeedAnEntity_WhenAimedAtEntities()
    {
        var owner = Place(CoreTestData.Uee, 0, 0);
        var emptyTile = _grid.GetTile(new Vector2Int(1, 0), false)!;

        Create(owner).ValidateActivation(new TargetRequest { Tile = emptyTile, Entity = null })
            .Should().Be(AbilityValidator.EffectsFindTargets.NothingToActOn);
        Create(owner, firstEffect: Blink).ValidateActivation(new TargetRequest { Tile = emptyTile, Entity = null })
            .IsValid.Should().BeTrue("an ability aimed at tiles needs no entity there");
    }

    [Fact]
    public void WithAnEffectForEachKindOfTarget_ShouldBeJudgedByTheEffectOfWhatItIsAimedAt()
    {
        var owner = Place(CoreTestData.Uee, 1, 1);
        var target = Place(CoreTestData.Revelators, 2, 1);
        var sut = Create(owner, 1, HitHurtStructure, HitHurtUnit);

        sut.ValidateActivation(new TargetRequest { Tile = null, Entity = target }).Message.Should().Be("Target has full health.",
            "the units' effect refuses it, though the structures' finds nothing");

        target.Stats.Health!.Apply(Change.SubtractCurrent, 1);
        sut.ValidateActivation(new TargetRequest { Tile = null, Entity = target }).Message.Should()
            .BeNullOrEmpty("the structures' effect has nothing to say about a unit");
    }

    [Fact]
    public void Focus_ShouldMarkItsTarget_UntilExecuted_ThenRunTheEffectsOnIt()
    {
        var owner = Place(CoreTestData.Uee, 0, 0);
        var target = Place(CoreTestData.Revelators, 1, 0);
        var sut = Create(owner);
        var (result, focus) = sut.Activate(new TargetRequest { Tile = null, Entity = target });
        result.IsValid.Should().BeTrue();
        target.TargetedBy.Should().Contain(sut, "activating marks the target");

        sut.ExecutePostPaymentAndDetermineIfPaymentCompleted(focus!).Should().BeTrue();
        sut.ExecuteFocus(focus!);

        target.TargetedBy.Should().BeEmpty();
        _host.Verify(h => h.ReceiveDamage(target, owner, 3, DamageType.Melee, false, false, false, null, null), Times.Once);
    }

    [Fact]
    public void OtherPlayersFocus_ShouldMarkItsTarget_WhenItsExecutionArrives()
    {
        var owner = Place(CoreTestData.Revelators, 0, 0);
        var target = Place(CoreTestData.Uee, 1, 0);
        var sut = Create(owner);
        var focus = new TargetFocus
        {
            Reservation = ReservedFor(CoreTestData.Revelators), TargetEntity = target.InstanceId, TargetTile = null
        };

        sut.ExecutePostPaymentAndDetermineIfPaymentCompleted(focus);

        target.TargetedBy.Should().Contain(sut, "the owner's peer marked it when activating; others mark it now");
        sut.TargetsOf(focus).Entity.Should().BeSameAs(target);
    }
}
