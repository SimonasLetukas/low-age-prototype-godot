using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core;

using Game = LowAgeCore.Game;

/// <summary>
/// Applying game events to the core game: the core rules it applies itself and what it hands to its host.
/// </summary>
[Collection(SharedRandomCollection.Name)]
public class GameApplyTests
{
    private readonly Game _sut = new(CoreTestData.Blueprint, [CoreTestData.Uee, CoreTestData.Revelators],
        CoreTestData.Uee);
    private readonly FakeHost _host = new();

    private LowAgeCore.Unit PlacedUnit(Player player, int health = 10, int meleeAttack = 0)
    {
        List<Data.Stat> stats = [new Data.CombatStat(health, true, StatType.Health)];
        if (meleeAttack > 0)
            stats.Add(new Data.AttackStat("Claw", meleeAttack, AttackType.Melee, 1, 1));
        var blueprint = CoreTestData.Blueprint.Entities.Units.First();
        var unit = (LowAgeCore.Unit)_sut.Entities.Create(new Data.Unit(new UnitId("test-unit"), blueprint.DisplayName,
            blueprint.Description, blueprint.Sprite!, blueprint.CenterOffset, stats, blueprint.OriginalFaction,
            blueprint.ActorAttributes, blueprint.Abilities, 1), player, Guid.NewGuid());
        unit.ForceCandidate(Vector2Int.Zero, 1);
        unit.TryPlace();
        return unit;
    }

    [Fact]
    public void Attack_ShouldUseTheAttackersActionAndDamageTheTarget()
    {
        var attacker = PlacedUnit(CoreTestData.Uee, meleeAttack: 3);
        var target = PlacedUnit(CoreTestData.Revelators);

        _sut.Apply(new EntityAttackedEvent
        {
            SourceId = attacker.InstanceId, TargetId = target.InstanceId, AttackType = AttackType.Melee
        }, _host).Should().BeTrue();

        target.Stats.Health!.CurrentAmount.Should().Be(7);
        attacker.ActionEconomy.CanMeleeAttack.Should().BeFalse();
    }

    [Fact]
    public void Attack_ShouldBeIgnored_WhenTheTargetIsBeingDestroyed()
    {
        var attacker = PlacedUnit(CoreTestData.Uee, meleeAttack: 3);
        var target = PlacedUnit(CoreTestData.Revelators);
        target.Destroy(null);

        _sut.Apply(new EntityAttackedEvent
        {
            SourceId = attacker.InstanceId, TargetId = target.InstanceId, AttackType = AttackType.Melee
        }, _host);

        attacker.ActionEconomy.CanMeleeAttack.Should().BeTrue();
    }

    [Fact]
    public void PlanningPhaseEnded_ShouldDestroyTheCancelledCandidates_AndEndThePhase()
    {
        var candidate = (LowAgeCore.Unit)_sut.Entities.Create(CoreTestData.Blueprint.Entities.Units.First(),
            CoreTestData.Uee, Guid.NewGuid());
        candidate.ForceCandidate(Vector2Int.Zero, 1);
        var placed = PlacedUnit(CoreTestData.Uee);
        var ended = new List<TurnPhase>();
        _sut.Turns.PhaseEnded += (_, phase) => ended.Add(phase);

        _sut.Apply(new PlanningPhaseEndedResponseEvent
        {
            CancelledCandidateEntities = [candidate.InstanceId, placed.InstanceId]
        }, _host);

        candidate.Lifecycle.IsBeingDestroyed.Should().BeTrue();
        placed.Lifecycle.IsBeingDestroyed.Should().BeFalse("only candidates are cancelled");
        ended.Should().Equal(TurnPhase.Planning);
    }

    [Fact]
    public void ActionPhaseStarted_ShouldAdvanceTheTurnFlow()
    {
        _sut.Apply(new ActionPhaseStartedEvent { Turn = 1 }, _host);

        _sut.Turns.CurrentPhase.Should().Be(TurnPhase.Planning, "the empty action phase ends right away");
        _sut.Turns.CurrentTurn.Should().Be(2, "action phase 1 ended into planning phase 2");
    }

    [Fact]
    public void InitializationCompleted_ShouldSetTheGameId_AndTellTheHost()
    {
        var gameId = Guid.NewGuid();
        var previousSeed = SharedRandom.Seed;

        try
        {
            _sut.Apply(new InitializationCompletedEvent { RandomSeed = 42, GameId = gameId }, _host);

            _sut.GameId.Should().Be(gameId);
            SharedRandom.Seed.Should().Be(42);
            _host.Log.Should().Equal("initialized");
        }
        finally
        {
            SharedRandom.Set(previousSeed);
        }
    }

    [Fact]
    public void EngineSideEvents_ShouldGoToTheHost_AndServerOnlyEventsAreNotApplied()
    {
        _sut.Apply(new GameLostEvent { PlayerStableId = CoreTestData.Uee.StableId }, _host).Should().BeTrue();
        _sut.Apply(new AbilityExecutionCompletedEvent { PlayerStableId = 1, AbilityExecutionRequestedEventId = Guid.NewGuid() },
            _host).Should().BeFalse();

        _host.Log.Should().Equal("lost");
    }

    private class FakeHost : IGameHost
    {
        public List<string> Log { get; } = [];
        public IMapView MapView => throw new NotSupportedException();
        public void OnMapCreated(MapCreatedEvent @event) => Log.Add("map");
        public void OnInitializationCompleted(InitializationCompletedEvent @event) => Log.Add("initialized");
        public void OnUnitMoving(LowAgeCore.Unit unit) => Log.Add("moving");
        public void PlaceEntity(EntityPlacedResponseEvent @event) => Log.Add("placed");
        public void ExecuteAbility(AbilityExecutionRequestedEvent @event) => Log.Add("ability");
        public void OnGameLost(GameLostEvent @event) => Log.Add("lost");
    }
}
