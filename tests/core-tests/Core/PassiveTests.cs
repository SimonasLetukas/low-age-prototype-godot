using FluentAssertions;
using LowAgeCommon;
using MultipurposePathfinding;
using Moq;

namespace LowAgeTests.Core;

using Passive = LowAgeCore.Passive;

/// <summary>
/// The core passive ability: when it is triggered (only for its owner's player), its on-hit and on-birth
/// activations, its focus and its on-hit damage preview.
/// </summary>
public class PassiveTests
{
    private static readonly EffectId Hit = new("test-hit");
    private static readonly EffectId Look = new("test-look");
    private static readonly EffectId LookAtTimes = new("test-look-at-times");

    private readonly ResourceLedger _resources = new(TestContent.Default, [CoreTestData.Uee,
        CoreTestData.Revelators]);
    private readonly EntityRegistry _registry = new();
    private readonly TileGrid _grid = new(new Vector2Int(5, 5), TestContent.DefaultTiles);
    private readonly EffectContext _effects;
    private readonly Dictionary<Passive, HashSet<LowAgeCore.Entity>> _tracked = new();
    private Player _perspective = CoreTestData.Uee;
    private bool _loading;

    public PassiveTests()
    {
        var content = new Blueprint
        {
            Behaviours = [],
            Abilities = [],
            Tiles = TestContent.DefaultTiles,
            Effects = [new Data.Damage(Hit, DamageType.Melee, new Data.Amount(2), target: Location.Entity),
                new Data.Search(Look, new Circle(1), SearchHeight.All, [],
                    [SearchTriggerFlag.AppliedOnEnter, SearchTriggerFlag.AppliedOnPlanningPhaseStart],
                    target: Location.Self),
                new Data.Search(LookAtTimes, new Circle(1), SearchHeight.All, [],
                    [SearchTriggerFlag.AppliedOnPlanningPhaseStart], target: Location.Self)]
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
            Entities = _registry, Tiles = _grid, MapSize = new Vector2Int(5, 5), Host = Mock.Of<IEffectHost>()
        };
    }

    private LowAgeCore.Unit Place(Player player, int x, int y, bool isCompleted = false)
    {
        var unit = (LowAgeCore.Unit)_registry.Create(TestBlueprints.Unit(),
            player, Guid.NewGuid());
        if (isCompleted)
            unit.Lifecycle.RemoveCost();
        unit.ForceCandidate(new Vector2Int(x, y), 1);
        unit.TryPlace();
        _grid.AddOccupation(unit);
        return unit;
    }

    private Passive Create(LowAgeCore.Unit owner, IList<EffectId>? onBirth = null,
        EffectId? periodic = null) => new(
        new Data.Passive(new AbilityId("test-passive"), "Test", "", onHitEffects: [Hit],
            onHitAttackTypes: [AttackType.Melee], onBirthEffects: onBirth,
            periodicSearchEffect: periodic), _resources)
    {
        Owner = owner,
        Services = new AbilityServices
        {
            Resources = _resources,
            Research = _effects.Research,
            CurrentPhase = () => TurnPhase.Planning,
            Effects = () => _effects,
            Perspective = () => _perspective,
            LoadingSavedGame = () => _loading,
            TrackedEntitiesByPassive = _tracked
        }
    };

    [Fact]
    public void OnAttackExecuted_ShouldActivateTheOnHitEffects_ForItsAttackTypesOnly()
    {
        var owner = Place(CoreTestData.Uee, 0, 0);
        var target = Place(CoreTestData.Revelators, 1, 0);
        var sut = Create(owner);
        var requested = new List<PassiveFocus>();
        sut.ExecutionRequested += requested.Add;

        sut.OnAttackExecuted(AttackType.Ranged, target);
        requested.Should().BeEmpty();

        sut.OnAttackExecuted(AttackType.Melee, target);
        requested.Should().ContainSingle().Which.EffectToExecute.Should().Be(Hit);
        sut.FocusQueue.Should().ContainSingle("queued until its execution arrives");

        sut.OnExecutionRequested(requested[0]);
        sut.FocusQueue.Should().BeEmpty();
    }

    [Fact]
    public void Triggers_ShouldOnlyFire_ForTheOwnersPlayer_WhenEnabledAndNotLoading()
    {
        var owner = Place(CoreTestData.Uee, 0, 0);
        var target = Place(CoreTestData.Revelators, 1, 0);
        var sut = Create(owner, onBirth: [Hit]);
        var requested = 0;
        sut.ExecutionRequested += _ => requested++;

        _loading = true;
        sut.OnActorBirth(target);
        requested.Should().Be(0, "the replay brings the activations");
        _loading = false;

        _perspective = CoreTestData.Revelators;
        sut.OnAttackExecuted(AttackType.Melee, target);
        requested.Should().Be(0, "only the owner's player activates");
        _perspective = CoreTestData.Uee;

        sut.SetDisabled(true);
        sut.OnAttackExecuted(AttackType.Melee, target);
        requested.Should().Be(0);

        sut.SetDisabled(false);
        sut.OnActorBirth(target);
        requested.Should().Be(1);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Enabled_ItShouldSearchAgain_AskedForByTheOwnersPlayerAlone(bool isOwnersPeer, int expected)
    {
        var sut = Create(Place(CoreTestData.Uee, 0, 0, isCompleted: true), periodic: Look);
        var requested = 0;
        sut.ExecutionRequested += _ => requested++;
        _perspective = isOwnersPeer ? CoreTestData.Uee : CoreTestData.Revelators;

        sut.SetDisabled(true);
        sut.SetDisabled(false);

        requested.Should().Be(expected, "every peer executes what one of them asks for");
    }

    [Fact]
    public void Enabling_ShouldNotSearchAnew_WhenItSearchesOnlyAtCertainMoments()
    {
        var sut = Create(Place(CoreTestData.Uee, 0, 0, isCompleted: true), periodic: LookAtTimes);
        var requested = 0;
        sut.ExecutionRequested += _ => requested++;

        sut.SetDisabled(true);
        sut.SetDisabled(false);
        requested.Should().Be(0, "it waits for the next planning phase");

        sut.OnPhaseStarted(TurnPhase.Planning);
        requested.Should().Be(1);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void BirthEffectsMissedWhileDisabled_ShouldComeOnceEnabled_AskedForByItsOwnersPeer(bool isOwnersPeer,
        int expected)
    {
        var owner = Place(CoreTestData.Uee, 0, 0, isCompleted: true);
        var sut = Create(owner, onBirth: [Hit]);
        var requested = new List<EffectId>();
        sut.ExecutionRequested += focus => requested.Add(focus.EffectToExecute);
        _perspective = isOwnersPeer ? CoreTestData.Uee : CoreTestData.Revelators;

        sut.SetDisabled(true);
        sut.OnActorBirth(owner);
        sut.Execute(sut.CreateFocus([owner], Hit));
        requested.Should().BeEmpty();

        sut.SetDisabled(false);
        requested.Should().Equal(Enumerable.Repeat(Hit, expected), "once");
        sut.SetDisabled(true);
        sut.SetDisabled(false);
        requested.Should().HaveCount(expected, "nothing is missed any more");
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    public void AnOwnerStillBeingBuilt_ShouldNotSearch(bool isBeingBuilt, int expected)
    {
        var owner = Place(CoreTestData.Uee, 0, 0, isBeingBuilt is false);
        owner.Lifecycle.IsCompleted.Should().Be(isBeingBuilt is false);
        var sut = Create(owner, periodic: Look);
        var requested = 0;
        sut.ExecutionRequested += _ => requested++;

        sut.OnPhaseStarted(TurnPhase.Planning);

        requested.Should().Be(expected);
    }

    [Fact]
    public void Focus_ShouldRoundTripItsTargets_AndValidateTheEffect()
    {
        var owner = Place(CoreTestData.Uee, 0, 0);
        var target = Place(CoreTestData.Revelators, 1, 0);
        var sut = Create(owner);

        var focus = sut.CreateFocus([target], Hit);

        sut.TargetsOf(focus).Should().Equal(target);
        sut.ValidateActivation([target], Hit).IsValid.Should().BeTrue();
    }

    [Fact]
    public void OnHitDamagePreview_ShouldListTheValidDamageEffects()
    {
        var owner = Place(CoreTestData.Uee, 0, 0);
        var target = Place(CoreTestData.Revelators, 1, 0);
        var sut = Create(owner);

        sut.GetValidOnHitDamageEffects(AttackType.Melee, target).Should().ContainSingle();
        sut.GetValidOnHitDamageEffects(AttackType.Ranged, target).Should().BeEmpty();
    }

    [Fact]
    public void Tracking_ShouldOnlyRegister_PassivesWithAPeriodicSearch()
    {
        var sut = Create(Place(CoreTestData.Uee, 0, 0));

        sut.RegisterTracking();

        _tracked.Should().BeEmpty("it has no periodic search");
        sut.PeriodicActivation.Should().BeNull();
    }
}
