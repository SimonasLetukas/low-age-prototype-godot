using LowAgeCommon;

namespace LowAgeTests.Core;

using Game = LowAgeCore.Game;

/// <summary>
/// A core game for Uee (with Revelators as the other player) on an initialized 8×8 grass map, with content for its
/// rules' tests, a fake host and map view, and helpers.
/// </summary>
public abstract class GameTestBed
{
    protected static readonly Data.Passive Passive = new(new AbilityId("test-passive"), "", "", null);
    protected static readonly Data.Instant Instant = new(new AbilityId("test-instant"), TurnPhase.Planning, "", "", "",
        []);
    protected static readonly Data.Unit Plain = TestBlueprints.Unit("test-plain", vision: 4);
    protected static readonly Data.Unit Large = TestBlueprints.Unit("test-large", size: 2, meleeAttack: 2);
    protected static readonly Data.Unit WithPassive = TestBlueprints.Unit("test-with-passive", abilities: [Passive.Id]);
    protected static readonly Data.Unit WithInstant = TestBlueprints.Unit("test-with-instant", initiative: 5,
        abilities: [Instant.Id]);
    protected static readonly Data.Structure Big = TestBlueprints.Structure("test-big", size: new Vector2Int(2, 2));
    /// <summary>A small structure is built over turns (its passive gives it a build progress when built).</summary>
    protected static readonly Data.Buildable SmallBuildable = new(new BehaviourId("test-small-buildable"), "", "", "");
    protected static readonly Data.Passive BuiltOverTurns = new(new AbilityId("test-built-over-turns"), "", "", null,
        onBuildBehaviour: SmallBuildable.Id);
    protected static readonly Data.Structure Small = TestBlueprints.Structure("test-small", 
        size: new Vector2Int(1, 1), abilities: [BuiltOverTurns.Id]);

    /// <summary>Builds a small structure (for celestium, paid over turns) within 2 tiles of its owner.</summary>
    protected static readonly Data.Build BuildSmall = new(new AbilityId("test-build"), "", "", "", new Circle(2), 
        false, [new Selection<EntityId>(Small.Id, cost: [new Payment(ResourceId.Celestium, 4)])]);
    protected static readonly Data.Unit Builder = TestBlueprints.Unit("test-builder", vision: 4, 
        abilities: [BuildSmall.Id]);

    /// <summary>Starting entities are placed on unoccupied low ground (like the real starting buildable).</summary>
    protected static readonly Data.Buildable StartingBuildable = new(BehaviourId.Shared.StartingEntityBuildable, "",
        "", "", placementValidators:
        [
            new Validator([new Condition(ConditionFlag.TargetIsUnoccupied)]),
            new Validator([new Condition(ConditionFlag.TargetIsLowGround)])
        ]);

    /// <summary>The wait of <see cref="TeleportToHighGround"/>: until the end of this action phase.</summary>
    protected static readonly Data.Wait TeleportWait = new(new BehaviourId("test-teleport-wait"), "", "", "",
        Data.EndsAt.EndOf.This.ActionPhase);
    /// <summary>Teleports its initiator onto unoccupied high ground once its wait completes.</summary>
    protected static readonly Data.Teleport TeleportToHighGround = new(new EffectId("test-teleport"), TeleportWait.Id,
    [
        new Validator([new Condition(ConditionFlag.TargetIsHighGround)]),
        new Validator([new Condition(ConditionFlag.TargetIsUnoccupied)])
    ]);

    protected static readonly Blueprint Content = new TestContent()
        .With(Passive, Instant, BuildSmall, BuiltOverTurns)
        .With(Plain, Large, WithPassive, WithInstant, Builder)
        .With(Big, Small)
        .With(StartingBuildable, SmallBuildable, TeleportWait)
        .With(TeleportToHighGround)
        .With(new Data.Faction(FactionId.Uee, "", "", [ResourceId.Scraps, ResourceId.Celestium], 
            [Plain.Id, Big.Id]))
        .Build();

    protected readonly Game Sut = new(Content, [CoreTestData.Uee, CoreTestData.Revelators], CoreTestData.Uee);
    protected const int MapSize = 8;
    protected readonly FakeHost Host = new();
    protected readonly FakeMapView View = new();

    protected GameTestBed()
    {
        Sut.CreateMap(new Vector2Int(MapSize, MapSize), View).Initialize(GrassTiles(MapSize));
    }

    protected static List<(Vector2Int, TileId)> GrassTiles(int size) => IterateVector2Int
        .Positions(new Vector2Int(size, size))
        .Select(position => (position, TileId.Grass))
        .ToList();

    protected LowAgeCore.Unit PlacedUnit(Player player, int health = 10, int meleeAttack = 0, Vector2Int? at = null, 
        bool onHighGround = false, int meleeDistance = 1)
    {
        List<Data.Stat> stats = [new Data.CombatStat(health, true, StatType.Health), 
            new Data.CombatStat(3, true, StatType.Movement)];
        if (meleeAttack > 0)
            stats.Add(new Data.AttackStat("Claw", meleeAttack, AttackType.Melee, 1, meleeDistance));
        var unit = (LowAgeCore.Unit)Sut.Entities.Create(new Data.Unit(new UnitId("test-unit"), "test-unit", "", "",
            Vector2Int.Zero, stats, FactionId.Uee, [], [], 1), player, Guid.NewGuid());
        unit.IsOnHighGround = onHighGround;
        unit.ForceCandidate(at ?? Vector2Int.Zero, 1);
        unit.TryPlace();
        return unit;
    }

    /// <summary>
    /// A completed actor of the blueprint placed at the position, seeing around it, with its actions for the
    /// planning phase.
    /// </summary>
    protected LowAgeCore.Actor ReadyActor(Data.Actor blueprint, Player player, Vector2Int at)
    {
        var actor = (LowAgeCore.Actor)Sut.CreateEntity(blueprint, player, Guid.NewGuid(), []);
        actor.ForceCandidate(at, 1);
        actor.TryPlace();
        Sut.Map!.UpdateVision(Sut.Entities.All.OfType<LowAgeCore.Actor>().ToList(), View);
        actor.RestoreActionEconomy(TurnPhase.Planning, false);
        return actor;
    }

    /// <summary>
    /// A completed structure of the size whose tiles are all high ground; with an ascendable, they are also a path of
    /// one step up from the low ground (like an outpost).
    /// </summary>
    protected LowAgeCore.Structure HighGroundStructure(Vector2Int at, Vector2Int size, bool ascendable)
    {
        var structure = (LowAgeCore.Structure)ReadyActor(TestBlueprints.Structure($"test-high-ground-{size}",
            size: size), CoreTestData.Uee, at);
        var area = new HighGroundArea(new Area(Vector2Int.Zero, size), new Vector2Int(0, 5));
        structure.ApplyBehaviour(new LowAgeCore.HighGround(new Data.HighGround(
            new BehaviourId("test-high-ground"), "", "", "", [area])), null, false);
        if (ascendable)
            structure.ApplyBehaviour(new LowAgeCore.Ascendable(new Data.Ascendable(
                new BehaviourId("test-ascendable"), "", "", "", [area], closingEnabled: true)), null, false);
        return structure;
    }

    /// <summary>A placed 2×2 unit (with a melee attack).</summary>
    protected LowAgeCore.Unit LargeUnit(Player player, Vector2Int at, bool onHighGround = false)
    {
        var unit = (LowAgeCore.Unit)Sut.Entities.Create(Large, player, Guid.NewGuid());
        unit.IsOnHighGround = onHighGround;
        unit.ForceCandidate(at, 1);
        unit.TryPlace();
        return unit;
    }

    /// <summary>The action phase starts with only this actor in the initiative queue: it is its action.</summary>
    protected void StartActionOf(LowAgeCore.Actor actor)
    {
        Sut.SetInitiativeOrder(() => [actor]);
        Sut.Apply(new ActionPhaseStartedEvent { Turn = 1 }, Host);
    }

    protected class FakeHost : IGameHost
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
