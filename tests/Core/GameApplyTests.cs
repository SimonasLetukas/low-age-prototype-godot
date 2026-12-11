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
    private static readonly Data.Passive Passive = new(new AbilityId("test-passive"), "", "", null);
    private static readonly Data.Instant Instant = new(new AbilityId("test-instant"), TurnPhase.Planning, "", "", "",
        []);
    private static readonly Data.Unit Plain = TestBlueprints.Unit("test-plain", vision: 4);
    private static readonly Data.Unit WithPassive = TestBlueprints.Unit("test-with-passive", abilities: [Passive.Id]);
    private static readonly Data.Unit WithInstant = TestBlueprints.Unit("test-with-instant", initiative: 5,
        abilities: [Instant.Id]);
    private static readonly Data.Structure Big = TestBlueprints.Structure("test-big", size: new Vector2Int(2, 2));

    /// <summary>Starting entities are placed on unoccupied low ground (like the real starting buildable).</summary>
    private static readonly Data.Buildable StartingBuildable = new(BehaviourId.Shared.StartingEntityBuildable, "",
        "", "", placementValidators:
        [
            new Validator([new Condition(ConditionFlag.TargetIsUnoccupied)]),
            new Validator([new Condition(ConditionFlag.TargetIsLowGround)])
        ]);

    private static readonly Blueprint Content = new TestContent()
        .With(Passive, Instant)
        .With(Plain, WithPassive, WithInstant)
        .With(Big)
        .With(StartingBuildable)
        .With(new Data.Faction(FactionId.Uee, "", "", [ResourceId.Scraps, ResourceId.Celestium], 
            [Plain.Id, Big.Id]))
        .Build();

    private readonly Game _sut = new(Content, [CoreTestData.Uee, CoreTestData.Revelators], CoreTestData.Uee);
    private const int MapSize = 8;
    private readonly FakeHost _host = new();
    private readonly FakeMapView _view = new();

    public GameApplyTests()
    {
        _sut.CreateMap(new Vector2Int(MapSize, MapSize), _view).Initialize(GrassTiles(MapSize));
    }

    private static List<(Vector2Int, TileId)> GrassTiles(int size) => IterateVector2Int
        .Positions(new Vector2Int(size, size))
        .Select(position => (position, TileId.Grass))
        .ToList();

    [Fact]
    public void MapCreated_ShouldCreateTheMap_LetTheHostShowIt_ThenInitializeIt()
    {
        var game = new Game(Content, [CoreTestData.Uee, CoreTestData.Revelators], CoreTestData.Uee);
        var host = new FakeHost();
        var tilesAddedBeforeTheHostKnew = -1;
        host.MapCreated = () => tilesAddedBeforeTheHostKnew = game.Map!.Grid.GetTile(Vector2Int.Zero, false) is null 
            ? 0 : 1;

        game.Apply(new MapCreatedEvent("test", new Vector2Int(4, 4), [], GrassTiles(4)), host).Should().BeTrue();

        tilesAddedBeforeTheHostKnew.Should().Be(0, "the host's views see the tiles being added");
        game.Map!.Size.Should().Be(new Vector2Int(4, 4));
        game.MapView.Should().BeSameAs(host.MapView);
        game.Map.IsInitialized.Should().BeTrue();
        game.Map.Grid.GetTile(new Vector2Int(3, 3), false)!.Point.Should().NotBeNull();
        host.Log.Should().Equal("map");
    }

    private LowAgeCore.Unit PlacedUnit(Player player, int health = 10, int meleeAttack = 0, Vector2Int? at = null, 
        bool onHighGround = false)
    {
        List<Data.Stat> stats = [new Data.CombatStat(health, true, StatType.Health), 
            new Data.CombatStat(3, true, StatType.Movement)];
        if (meleeAttack > 0)
            stats.Add(new Data.AttackStat("Claw", meleeAttack, AttackType.Melee, 1, 1));
        var unit = (LowAgeCore.Unit)_sut.Entities.Create(new Data.Unit(new UnitId("test-unit"), "test-unit", "", "",
            Vector2Int.Zero, stats, FactionId.Uee, [], [], 1), player, Guid.NewGuid());
        unit.IsOnHighGround = onHighGround;
        unit.ForceCandidate(at ?? Vector2Int.Zero, 1);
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
        var candidate = (LowAgeCore.Unit)_sut.Entities.Create(Plain,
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
    public void PhaseStarted_ShouldRestoreTheMovementOfTheGamesUnits_UntilTheyAreDetached()
    {
        var unit = (LowAgeCore.Unit)_sut.CreateEntity(Plain,
            CoreTestData.Uee, Guid.NewGuid(), []);
        unit.Movement.Apply(Change.SetCurrent, 0);

        _sut.Apply(new ActionPhaseStartedEvent { Turn = 1 }, _host);

        unit.Movement.CurrentAmount.Should().BeGreaterThan(0);

        unit.Detach();
        unit.Movement.Apply(Change.SetCurrent, 0);
        _sut.Apply(new ActionPhaseStartedEvent { Turn = 2 }, _host);

        unit.Movement.CurrentAmount.Should().Be(0);
    }

    [Fact]
    public void AttachedAbility_ShouldRequestItsExecutionThroughTheGame()
    {
        var actor = (LowAgeCore.Actor)_sut.CreateEntity(WithPassive, CoreTestData.Uee, Guid.NewGuid(), []);
        var passive = actor.Abilities.OfType<LowAgeCore.Passive>().First();
        var requested = new List<IGameEvent>();
        _sut.EventRequested += requested.Add;
        var focus = new PassiveFocus { TargetEntities = [], TargetTiles = [], EffectToExecute = new EffectId("none") };

        passive.RequestExecution(focus);

        requested.Should().ContainSingle().Which.Should().BeOfType<AbilityExecutionRequestedEvent>()
            .Which.Should().Match<AbilityExecutionRequestedEvent>(e => e.SourceActorId == actor.InstanceId 
                && e.AbilityId.Equals(passive.Blueprint.Id) && e.Focus == focus);
    }

    [Fact]
    public void AttachedEndsAt_ShouldCountDownWithPhases_AndEndOnItsOwnersDestruction()
    {
        var owner = PlacedUnit(CoreTestData.Uee);
        var countdown = new LowAgeCore.EndsAt(Data.EndsAt.EndOf.Next.Planning);
        countdown.ResetDuration();
        countdown.Attach(_sut.Notifications, owner);
        var untilDeath = new LowAgeCore.EndsAt(Data.EndsAt.Death);
        untilDeath.Attach(_sut.Notifications, owner);
        var completed = 0;
        untilDeath.Completed += _ => completed++;

        _sut.Apply(new PlanningPhaseEndedResponseEvent { CancelledCandidateEntities = [] }, _host);
        var afterFirstPlanning = countdown.Counter;
        afterFirstPlanning.Should().Be(1, "the end of the first planning phase counted down");

        countdown.Detach();
        _sut.Apply(new ActionPhaseStartedEvent { Turn = 1 }, _host);
        _sut.Apply(new PlanningPhaseEndedResponseEvent { CancelledCandidateEntities = [] }, _host);
        countdown.Counter.Should().Be(afterFirstPlanning, "a detached duration no longer counts down");

        owner.Destroy(null);
        completed.Should().Be(1, "it ends on its owner's death");
    }

    [Fact]
    public void BehaviourOnAGamesEntity_ShouldDoItsGameWork_AndEndWithItsOwner()
    {
        var owner = PlacedUnit(CoreTestData.Uee);
        var income = new LowAgeCore.Income(new Data.Income(new BehaviourId("test-income"), "", "", "", 
            [new ResourceModification(3, ResourceId.Scraps)]));
        var extraAttack = new LowAgeCore.ExtraAttack(new Data.ExtraAttack(new BehaviourId("test-extra-attack"), "", 
            "", "", [AttackType.Ranged]));
        var untilDeath = new LowAgeCore.Buff(new Data.Buff(new BehaviourId("test-buff"), "", "", ""));
        var rangedActions = owner.ActionEconomy.Config.MaxRangedAttackActions;
        var ended = new List<LowAgeCore.Behaviour>();
        untilDeath.Ended += ended.Add;

        owner.ApplyBehaviour(income, null, false);
        owner.ApplyBehaviour(extraAttack, null, false);
        owner.ApplyBehaviour(untilDeath, null, false);

        income.Provider.Should().NotBeNull("its income provider is registered");
        income.Provider!.EntityId.Should().Be(owner.InstanceId);
        owner.ActionEconomy.Config.MaxRangedAttackActions.Should().Be(rangedActions + 1);

        owner.Destroy(null);

        ended.Should().Equal(untilDeath);
    }

    [Fact]
    public void PlaceStartingEntities_ShouldPlaceThePlayersFactionsStartingEntitiesAsCandidates_AndRequestThem()
    {
        var requests = new List<EntityPlacedRequestEvent>();
        _sut.EventRequested += gameEvent => requests.Add((EntityPlacedRequestEvent)gameEvent);
        var startingEntities = Content.Factions.First(f => f.Id.Equals(CoreTestData.Uee.Faction)).StartingEntities;

        _sut.PlaceStartingEntities(new Area(new Vector2Int(0, 0), new Vector2Int(4, 4)));

        requests.Should().HaveCount(startingEntities.Count);
        requests.Select(r => r.BlueprintId).Should().Equal(startingEntities);
        foreach (var request in requests)
        {
            var entity = _sut.Entities.GetById(request.InstanceId)!;
            entity.Lifecycle.IsCandidate.Should().BeTrue();
            entity.Player.Should().Be(CoreTestData.Uee);
            request.ActorRotation.Should().Be(IsometricRotation.BottomLeft, 
                "the map's centre is diagonal (ties face along y)");
            _sut.Map!.Grid.GetTile(entity.PrimaryPosition, false)!.GetOccupants().Should().Contain(entity);
        }
        _view.Log.Should().Contain(entry => entry.StartsWith("occupied"));
    }

    [Fact]
    public void ActorsSortedByInitiative_ShouldSkipActorsWorkingOnPlanningAbilitiesThatConsumeTheAction()
    {
        var blueprint = WithInstant;
        List<LowAgeCore.Actor> actors = [];
        for (var i = 0; i < 2; i++)
        {
            var actor = (LowAgeCore.Actor)_sut.CreateEntity(blueprint, CoreTestData.Uee, Guid.NewGuid(), []);
            actor.Complete();
            actors.Add(actor);
        }
        var ability = actors[1].Abilities.FirstOrDefault() 
                      ?? throw new InvalidOperationException("The test unit needs an ability.");
        actors[1].AddWorkingOnAbility(ability, TurnPhase.Planning, true);

        _sut.GetActorsSortedByInitiative().Should().Equal(actors[0]);
    }

    [Fact]
    public void RequestAttack_ShouldRequestAValidAttack_AndRejectSameTeamTargetsOrMissingActions()
    {
        var attacker = PlacedUnit(CoreTestData.Uee, meleeAttack: 3);
        var enemy = PlacedUnit(CoreTestData.Revelators);
        var ally = PlacedUnit(CoreTestData.Uee);
        var requested = new List<IGameEvent>();
        _sut.EventRequested += requested.Add;

        _sut.RequestAttack(attacker, ally, AttackType.Melee).Message.Should().Be("Target cannot be on the same team!");
        _sut.RequestAttack(attacker, enemy, AttackType.Ranged).Message.Should()
            .Be($"This unit has no action for a {AttackType.Ranged} attack.");
        requested.Should().BeEmpty();

        _sut.RequestAttack(attacker, enemy, AttackType.Melee).IsValid.Should().BeTrue();
        requested.Should().ContainSingle().Which.Should().BeOfType<EntityAttackedEvent>()
            .Which.Should().Match<EntityAttackedEvent>(e => e.SourceId == attacker.InstanceId 
                && e.TargetId == enemy.InstanceId && e.AttackType.Equals(AttackType.Melee));
    }

    [Fact]
    public void AttackTargetTiles_ShouldBeTheTilesWithinTheAttacksDistance()
    {
        var attacker = PlacedUnit(CoreTestData.Uee, meleeAttack: 3);

        var melee = attacker.GetAttackTargetTiles(AttackType.Melee, _sut.Map!);
        var ranged = attacker.GetAttackTargetTiles(AttackType.Ranged, _sut.Map!);

        melee.Select(tile => tile.Position).Should().BeEquivalentTo(
            [new Vector2Int(1, 0), new Vector2Int(0, 1), new Vector2Int(1, 1)], "its own tile is not a target");
        ranged.Should().BeEmpty("it has no ranged attack");
    }

    [Fact]
    public void Destroying_ShouldEndItsBehavioursWork_LeaveItsTiles_TheRegistry_AndTheGame()
    {
        var owner = PlacedUnit(CoreTestData.Uee);
        var extraAttack = new LowAgeCore.ExtraAttack(new Data.ExtraAttack(new BehaviourId("test-extra-attack"), "", 
            "", "", [AttackType.Ranged]));
        var rangedActions = owner.ActionEconomy.Config.MaxRangedAttackActions;
        owner.ApplyBehaviour(extraAttack, null, false);
        var origin = _sut.Map!.Grid.GetTile(Vector2Int.Zero, false)!;

        owner.Destroy(null);

        owner.ActionEconomy.Config.MaxRangedAttackActions.Should().Be(rangedActions, "the extra attack is revoked");
        origin.Occupants.Should().NotContain(owner);
        _sut.Entities.GetById(owner.InstanceId).Should().BeNull();
        owner.Movement.Apply(Change.SetCurrent, 0);
        _sut.Apply(new ActionPhaseStartedEvent { Turn = 1 }, _host);
        owner.Movement.CurrentAmount.Should().Be(0, "a destroyed unit no longer listens to the game");
    }

    [Fact]
    public void DestroyingHighGround_ShouldDropTheUnitsOnIt_WithFallDamage_BeforeTheHighGroundGoes()
    {
        var structure = _sut.Entities.Create(Big, CoreTestData.Uee, Guid.NewGuid());
        structure.ForceCandidate(new Vector2Int(1, 1), 1);
        structure.TryPlace();
        structure.ApplyBehaviour(new LowAgeCore.HighGround(new Data.HighGround(new BehaviourId("test-high-ground"), 
            "", "", "", [new HighGroundArea(new Area(Vector2Int.Zero, Vector2Int.One), new Vector2Int(0, 5))])), 
            null, false);
        var highGroundTile = _sut.Map!.Grid.GetTile(new Vector2Int(1, 1), true);
        highGroundTile.Should().NotBeNull();
        var unit = PlacedUnit(CoreTestData.Revelators, health: 10, at: new Vector2Int(1, 1), onHighGround: true);
        highGroundTile!.Occupants.Should().Contain(unit);
        _view.Log.Clear();

        structure.Destroy(null);

        unit.IsOnHighGround.Should().BeFalse();
        unit.Stats.Health!.CurrentAmount.Should().Be(5, "the fall deals half its maximum vitals");
        _sut.Map.Grid.GetTile(new Vector2Int(1, 1), false)!.Occupants.Should().Contain(unit);
        _view.Log.Should().Contain("dropped");
        _sut.Map.Grid.GetTile(new Vector2Int(1, 1), true).Should().BeNull("the high ground went after the drop");
    }

    [Fact]
    public void CancelCandidate_ShouldDestroyThePlayersCandidate_AndRequestTheCancellationOnce()
    {
        var blueprint = Plain;
        var own = _sut.CreateEntity(blueprint, CoreTestData.Uee, Guid.NewGuid(), []);
        own.ForceCandidate(new Vector2Int(2, 2), 1);
        var others = _sut.CreateEntity(blueprint, CoreTestData.Revelators, Guid.NewGuid(), []);
        others.ForceCandidate(new Vector2Int(4, 4), 2);
        var requested = new List<IGameEvent>();
        _sut.EventRequested += requested.Add;

        _sut.CancelCandidate(others);
        _sut.CancelCandidate(own);

        others.Lifecycle.IsBeingDestroyed.Should().BeFalse("only the player's own candidates are cancelled");
        own.Lifecycle.IsBeingDestroyed.Should().BeTrue();
        requested.Should().ContainSingle().Which.Should().BeOfType<EntityCandidatePlacementCancelledEvent>()
            .Which.InstanceId.Should().Be(own.InstanceId);
    }

    [Fact]
    public void RequestMove_ShouldRequestThePathToTheTarget_WhenTheUnitCanMove()
    {
        var unit = PlacedUnit(CoreTestData.Uee);
        var requested = new List<IGameEvent>();
        _sut.EventRequested += requested.Add;
        var target = _sut.GetAvailableMoves(unit).First(point => point.Position.Equals(new Vector2Int(2, 0)));

        _sut.RequestMove(unit, target).IsValid.Should().BeTrue();

        var move = requested.Should().ContainSingle().Which.Should().BeOfType<UnitMovedAlongPathEvent>().Subject;
        move.EntityInstanceId.Should().Be(unit.InstanceId);
        move.Path.Should().HaveCount(3, "from its tile through (1, 0) to (2, 0)");

        unit.ActionEconomy.Moved(3, false);
        _sut.RequestMove(unit, target).Message.Should().Be("Can't move!");
    }

    [Fact]
    public void LosingThroughAnEffect_ShouldBeRequested_OnlyForThisPeersPlayer()
    {
        var requested = new List<IGameEvent>();
        _sut.EventRequested += requested.Add;

        _sut.Effects.RaiseGameLost(CoreTestData.Revelators);
        _sut.Effects.RaiseGameLost(CoreTestData.Uee);

        requested.Should().ContainSingle().Which.Should().BeOfType<GameLostEvent>()
            .Which.PlayerStableId.Should().Be(CoreTestData.Uee.StableId);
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
    public void ServerOnlyEvents_ShouldNotBeApplied()
    {
        _sut.Apply(new AbilityExecutionCompletedEvent { PlayerStableId = 1, AbilityExecutionRequestedEventId = Guid.NewGuid() },
            _host).Should().BeFalse();

        _host.Log.Should().BeEmpty();
    }

    [Fact]
    public void EntityPlaced_ShouldCreateAnotherPlayersEntity_FaceItsRotation_AndPlaceIt()
    {
        var blueprint = Plain;
        var instanceId = Guid.NewGuid();

        _sut.Apply(new EntityPlacedResponseEvent
        {
            BlueprintId = blueprint.Id, MapPosition = new Vector2Int(1, 1), Cost = [], InstanceId = instanceId,
            ActorRotation = IsometricRotation.TopLeft, PlayerStableId = CoreTestData.Revelators.StableId,
            CreationToken = 7
        }, _host).Should().BeTrue();

        var entity = (LowAgeCore.Unit)_sut.Entities.GetById(instanceId)!;
        entity.Player.Should().Be(CoreTestData.Revelators);
        entity.Rotation.Should().Be(IsometricRotation.TopLeft);
        entity.CreationToken.Should().Be(7);
        entity.PrimaryPosition.Should().Be(new Vector2Int(1, 1));
        entity.Lifecycle.IsCompleted.Should().BeTrue("an entity without a cost is placed complete");
        _sut.Map!.Grid.GetTile(new Vector2Int(1, 1), false)!.GetOccupants().Should().Equal(entity);
        _view.Log.Should().Equal("occupied 1");
        _host.Log.Should().Equal("placed True");
    }

    [Fact]
    public void GameLost_ShouldDefeatThePlayer_DestroyTheirEntities_AndTellTheHost()
    {
        var own = PlacedUnit(CoreTestData.Revelators);
        var other = PlacedUnit(CoreTestData.Uee);

        try
        {
            _sut.Apply(new GameLostEvent { PlayerStableId = CoreTestData.Revelators.StableId }, _host)
                .Should().BeTrue();

            CoreTestData.Revelators.Defeated.Should().BeTrue();
            own.Lifecycle.IsBeingDestroyed.Should().BeTrue();
            other.Lifecycle.IsBeingDestroyed.Should().BeFalse();
            _host.Log.Should().Equal("lost");
        }
        finally
        {
            CoreTestData.Revelators.Defeated = false;
        }
    }

    [Fact]
    public void AbilityExecution_ShouldExecuteTheFocus_AndAcknowledgeIt()
    {
        var unit = PlacedUnit(CoreTestData.Uee);
        var requestId = Guid.NewGuid();
        _sut.EventRequested += gameEvent => _host.Log.Add($"sent {gameEvent.GetType().Name}");

        _sut.Apply(new AbilityExecutionRequestedEvent
        {
            Id = requestId, SourceActorId = unit.InstanceId, AbilityId = new AbilityId("unknown-ability"),
            Focus = new InstantFocus
            {
                Reservation = new AbilityReservationResult
                {
                    PlayerStableId = CoreTestData.Uee.StableId, ActionWasReserved = false, 
                    ReservedConsumableResources = []
                }
            }
        }, _host);
        _host.Log.Should().BeEmpty("an unknown ability is skipped without acknowledgement");

        unit.PopulateAbilities(WithInstant.Abilities, Content, new AbilityServices
            {
                Resources = _sut.Resources, Research = _sut.Research, CurrentPhase = () => _sut.Turns.CurrentPhase,
                Effects = () => throw new InvalidOperationException("Not executed in this test."),
                Perspective = () => _sut.Perspective, LoadingSavedGame = () => false,
                TrackedEntitiesByPassive = new Dictionary<LowAgeCore.Passive, HashSet<LowAgeCore.Entity>>()
            });
        var ability = unit.Abilities.First(a => a is not LowAgeCore.Passive);
        _sut.Apply(new AbilityExecutionRequestedEvent
        {
            Id = requestId, SourceActorId = unit.InstanceId, AbilityId = ability.Blueprint.Id,
            // A focus of another type is ignored by the ability; the execution is still acknowledged
            Focus = new PassiveFocus { TargetEntities = [], TargetTiles = [], EffectToExecute = new EffectId("none") }
        }, _host);

        _host.Log.Should().Equal($"sent {nameof(AbilityExecutionCompletedEvent)}");
    }

    private class FakeHost : IGameHost
    {
        public List<string> Log { get; } = [];
        public IMapView MapView { get; } = new FakeMapView();
        public Action MapCreated { get; set; } = () => { };

        public void OnMapCreated(MapCreatedEvent @event)
        {
            MapCreated();
            Log.Add("map");
        }
        public void OnInitializationCompleted(InitializationCompletedEvent @event) => Log.Add("initialized");
        public void OnUnitMoving(LowAgeCore.Unit unit) => Log.Add("moving");
        public void OnEntityPlaced(LowAgeCore.Entity entity, bool shown) => Log.Add($"placed {shown}");
        public void OnGameLost(GameLostEvent @event) => Log.Add("lost");
    }
}
