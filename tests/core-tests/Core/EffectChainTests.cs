using FluentAssertions;
using LowAgeCommon;
using MultipurposePathfinding;

namespace LowAgeTests.Core;

/// <summary>
/// The core effect chain: target locations, searches, filters and execution through the host.
/// </summary>
public class EffectChainTests
{
    private sealed class FakeHost : IEffectHost
    {
        public List<string> Log { get; } = [];

        public (int Damage, bool IsLethal) ReceiveDamage(LowAgeCore.Entity target, LowAgeCore.Actor source, int amount,
            DamageType type, bool ignoreArmour, bool ignoreShields, bool isSimulation,
            LowAgeCore.ActorStats? dealtWith = null, DryRun? dryRun = null)
        {
            Log.Add($"damage {amount} to {target.CreationToken} from {source.CreationToken} sim {isSimulation}");
            return (amount, false);
        }

        public void Heal(LowAgeCore.Entity target, int amount, bool isShields) => Log.Add($"heal {amount} {target.CreationToken}");

        public void Destroy(LowAgeCore.Entity target, LowAgeCore.Entity? source, bool triggersOnDeathBehaviours)
            => Log.Add($"destroy {target.CreationToken}");

        public void Depart(LowAgeCore.Entity target, LowAgeCore.Entity? source, LowAgeCore.Ability? through)
            => Log.Add($"depart {target.CreationToken}");

        public IList<LowAgeCore.Tile> GetAttackTargetTiles(LowAgeCore.Actor attacker, AttackType attackType) => [];

        public void AddBehaviours(LowAgeCore.Entity target, IEnumerable<BehaviourId> behaviours, EffectChain history,
            LowAgeCore.Entity? belongsTo = null)
            => Log.Add($"behaviours {string.Join(",", behaviours)} on {target.CreationToken} origin {history.OriginEntityOrNull?.CreationToken}");

        public LowAgeCore.Doodad CreateDoodad(Data.Doodad blueprint, Player player, Vector2Int centre,
            bool isOnHighGround, EffectChain createdBy)
        {
            Log.Add($"doodad {blueprint.Id} at {centre} high {isOnHighGround}");
            return new LowAgeCore.Doodad(blueprint, player, Guid.NewGuid());
        }

        public LowAgeCore.ValidationResult CanTether(Data.Tether tether, LowAgeCore.Entity owner,
            LowAgeCore.Entity source) => LowAgeCore.ValidationResult.Valid;

        public void JoinTether(Data.Tether tether, LowAgeCore.Entity owner, LowAgeCore.Entity source)
        {
        }

        public void Reserve(LowAgeCore.Reservation reservation) => Log.Add($"reserve {reservation.Tile.Position}");

        public void Release(LowAgeCore.Reservation reservation) => Log.Add($"release {reservation.Tile.Position}");

        public bool IsFree(LowAgeCommon.Area area, bool isOnHighGround) => true;

        public bool CanStandOn(LowAgeCore.Unit unit, LowAgeCore.Tile tile) => true;

        public LowAgeCore.Unit CreateUnit(Data.Unit blueprint, Player player, LowAgeCore.Tile tile,
            EffectChain createdBy) => throw new NotSupportedException();

        public LowAgeCore.Structure CreateStructure(Data.Structure blueprint, Player player,
            LowAgeCommon.Vector2Int position, IsometricRotation rotation, EffectChain createdBy)
            => throw new NotSupportedException();

        public bool CanCreateStructureOn(Data.Structure blueprint, LowAgeCommon.Vector2Int position,
            IsometricRotation rotation, LowAgeCore.Entity? replacing = null) => true;

        public void KeepWork(LowAgeCore.Actor of, Data.Actor forReplacement)
            => Log.Add($"keep the work of {of.Blueprint.Id} for {forReplacement.Id}");

        public void AnnounceReplacement(LowAgeCore.Entity replaced, LowAgeCore.Entity by, bool takesOverWork = false)
            => Log.Add($"replaced {replaced.Blueprint.Id} by {by.Blueprint.Id}");

        public bool CanCreateUnitOn(Data.Unit blueprint, LowHighGroundConnector climbing, Player player,
            LowAgeCore.Tile tile, LowAgeCore.Entity? replacing = null)
        {
            Log.Add($"can create {blueprint.Id} at {tile.Position} climbing {climbing}");
            return true;
        }

        public void ReplaceAbility(LowAgeCore.Actor actor, LowAgeCore.Ability replaced, Data.Ability by)
            => Log.Add($"replace {replaced.Blueprint.Id} by {by.Id}");

        public void Teleport(LowAgeCore.Unit unit, LowAgeCore.Tile to) => Log.Add($"teleport to {to.Position}");

        public bool Push(LowAgeCore.Entity entity, LowAgeCommon.Vector2Int direction, int length)
        {
            Log.Add($"push {direction} {length}");
            return false;
        }

        public LowAgeCore.PushPlan? PlanPush(LowAgeCore.Entity entity, LowAgeCommon.Vector2Int direction, int length,
            IReadOnlyCollection<MultipurposePathfinding.MovedEntity> moved) => null;

        public IList<LowAgeCore.Search> CollisionsOnEntering(LowAgeCore.Entity entity,
            IReadOnlyCollection<LowAgeCore.Tile> tiles) => [];
    }

    private static readonly EffectId Hit = new("test-hit");
    private static readonly EffectId Mend = new("test-mend");
    private static readonly EffectId Burst = new("test-burst");
    private static readonly EffectId Mark = new("test-mark");
    private static readonly EffectId Lose = new("test-lose");
    private static readonly EffectId Hatch = new("test-hatch");
    private static readonly Data.Buff Marked = new(new BehaviourId("test-marked"), "", "");
    private static readonly Data.Buff Clinging = new(new BehaviourId("test-clinging"), "", "",
        initialModifications: [new ClimbingModification(null, 2)]);
    private static readonly Data.Unit Hatchling = TestBlueprints.Unit("test-hatchling");
    private static readonly EffectId Scatter = new("test-scatter");
    private static readonly EffectId Settle = new("test-settle");
    private static readonly EffectId LayMote = new("test-lay-mote");
    private static readonly EffectId LayHaze = new("test-lay-haze");
    private static readonly Data.Doodad Mote = new(new DoodadId("test-mote"), "Mote", "");
    private static readonly Data.Doodad Haze = new(new DoodadId("test-haze"), "Haze", "", alliesCanStack: true);
    private static readonly Data.Doodad Spark = new(new DoodadId("test-spark"), "Spark", "", onlyOneCanExist: true);

    private readonly FakeHost _host = new();
    private readonly EntityRegistry _registry = new();
    private readonly TileGrid _grid = new(new Vector2Int(9, 9), TestContent.DefaultTiles);
    private readonly EffectContext _context;
    private int _nextToken = 1;

    public EffectChainTests()
    {
        var content = new Blueprint
        {
            Behaviours = [Marked, Clinging],
            Abilities = [],
            Entities = new EntityBlueprint { Units = [Hatchling], Structures = [], Doodads = [Spark, Mote, Haze] },
            Tiles = TestContent.DefaultTiles,
            Effects =
            [
                new Data.Damage(Hit, DamageType.Melee, new Data.Amount(3), target: Location.Entity),
                new Data.Heal(Mend, StatType.Health, new Data.Amount(2), target: Location.Self),
                new Data.Search(Burst, new Circle(1), SearchHeight.OnlyLowGround,
                    [new SpecificFlag(FilterFlag.Enemy)], effects: [Hit, Mark], target: Location.Self),
                new Data.ApplyBehaviour(Mark, [Marked.Id], target: Location.Entity),
                new Data.ModifyPlayer(Lose, Location.Self, [PlayerModificationFlag.GameLost]),
                new Data.CreateEntity(Hatch, Hatchling.Id, [Marked.Id, Clinging.Id], target: Location.Point),
                new Data.CreateEntity(Scatter, Spark.Id, target: Location.Point),
                new Data.CreateEntity(Settle, Spark.Id, target: Location.Entity),
                new Data.CreateEntity(LayMote, Mote.Id, target: Location.Point),
                new Data.CreateEntity(LayHaze, Haze.Id, target: Location.Point),
            ]
        };
        foreach (var position in IterateVector2Int.Positions(new Vector2Int(9, 9)))
        {
            _grid.AddGroundTile(position, TileId.Grass);
            _grid.SetPoint(new Point { Id = position.X * 9 + position.Y, Position = position,
                HighGroundAscensionLevel = 0, IsHighGround = false });
        }

        var resources = new ResourceLedger(TestContent.Default, [CoreTestData.Uee, CoreTestData.Revelators]);
        _context = new EffectContext
        {
            Content = content, Resources = resources,
            Research = new ResearchState(TestContent.Default, [CoreTestData.Uee, CoreTestData.Revelators]),
            Entities = _registry, Tiles = _grid, MapSize = new Vector2Int(9, 9), Host = _host
        };
    }

    private LowAgeCore.Unit Place(Player player, int x, int y)
    {
        var unit = new LowAgeCore.Unit(TestBlueprints.Unit(), player,
            Guid.NewGuid()) { CreationToken = _nextToken++, PrimaryPosition = new Vector2Int(x, y) };
        _registry.Add(unit);
        _grid.GetTile(unit.PrimaryPosition, false)!.AddOccupant(unit);
        unit.Lifecycle.MarkCompleted();
        return unit;
    }

    [Fact]
    public void Damage_ShouldHitTheTargetEntity_DealtByTheInitiator()
    {
        var attacker = Place(CoreTestData.Uee, 0, 0);
        var target = Place(CoreTestData.Revelators, 1, 0);

        var chain = new EffectChain(_context, Hit, [target], CoreTestData.Uee, attacker);
        chain.ValidateLast().IsValid.Should().BeTrue();
        chain.ExecuteLast();

        chain.Last.FoundTargets.Should().Equal(target);
        _host.Log.Should().Equal("damage 3 to 2 from 1 sim False");
    }

    [Fact]
    public void CreatingAUnit_ShouldAskWhetherItFits_ClimbingAsItsInitialBehavioursMakeIt()
    {
        var initiator = Place(CoreTestData.Uee, 0, 0);
        var tile = _grid.GetTile(new Vector2Int(1, 0), false)!;

        var chain = new EffectChain(_context, Hatch, [tile], CoreTestData.Uee, initiator);

        chain.ValidateLast().IsValid.Should().BeTrue();
        _host.Log.Should().Equal($"can create test-hatchling at {tile.Position} climbing Inf, 2");
    }

    [Theory]
    [InlineData("test-lay-mote", true, false)] // by default one of each team
    [InlineData("test-lay-mote", false, true)]
    [InlineData("test-lay-haze", true, true)] // stacking: any number, whoever's
    [InlineData("test-lay-haze", false, true)]
    [InlineData("test-scatter", true, false)] // the only one of its type, across all teams
    [InlineData("test-scatter", false, false)]
    public void CreatingADoodad_WhereOneOfItsTypeLies_ShouldBeUpToItsStacking_NeverToOtherTypes(string effect,
        bool isOwnTeams, bool expected)
    {
        var initiator = Place(CoreTestData.Uee, 0, 0);
        var tile = _grid.GetTile(new Vector2Int(1, 0), false)!;
        var created = new[] { Mote, Haze, Spark }.Single(doodad => doodad.Id.Equals(((Data.CreateEntity)_context.Content
            .Effects.Single(each => each.Id.Equals(new EffectId(effect)))).EntityToCreate));
        foreach (var other in new[] { Mote, Haze, Spark }.Where(doodad => doodad != created))
            tile.AddDoodad(new LowAgeCore.Doodad(other, CoreTestData.Uee, Guid.NewGuid()));
        LowAgeCore.ValidationResult Validated() => new EffectChain(_context, new EffectId(effect), [tile],
            CoreTestData.Uee, initiator).ValidateLast();
        Validated().IsValid.Should().BeTrue("only other types lie there");

        tile.AddDoodad(new LowAgeCore.Doodad(created, isOwnTeams ? CoreTestData.Uee : CoreTestData.Revelators,
            Guid.NewGuid()));

        Validated().IsValid.Should().Be(expected);
    }

    [Theory]
    [InlineData(false, true)] // its point on the ground, the tile in its centre up on a step
    [InlineData(true, false)] // the other way round
    public void ADoodadCreatedOnALargerUnit_ShouldLieOnTheTileInItsCentre_AtThatTilesLevel(bool isPointUp,
        bool isCentreUp)
    {
        var at = new Vector2Int(3, 3);
        var centre = at + Vector2Int.One;
        var up = isPointUp ? at : centre;
        _grid.EnsureHighGroundTile(up);
        _grid.OnHighGroundPointCreated(new Point { Id = 900, Position = up, HighGroundAscensionLevel = 100,
            IsHighGround = true });
        var unit = new LowAgeCore.Unit(TestBlueprints.Unit(size: 2), CoreTestData.Revelators, Guid.NewGuid())
            { PrimaryPosition = at, IsPointOnHighGround = isPointUp };
        _registry.Add(unit);

        var chain = new EffectChain(_context, Settle, [unit], CoreTestData.Uee, Place(CoreTestData.Uee, 0, 0));

        chain.ValidateLast().IsValid.Should().BeTrue();
        chain.ExecuteLast();
        _host.Log.Should().Contain($"doodad {Spark.Id} at {centre} high {isCentreUp}");
    }

    [Fact]
    public void ARefusedCreation_ShouldTellItsPlayerWhy_OnlyWhenItCreatesAUnit()
    {
        var initiator = Place(CoreTestData.Uee, 0, 0);
        var tile = _grid.GetTile(new Vector2Int(1, 0), false)!;
        var refusal = LowAgeCore.ValidationResult.Invalid("There is something in the way already.");

        new EffectChain(_context, Hatch, [tile], CoreTestData.Uee, initiator).Last.RefusalToTell(refusal).Should()
            .Be("test-hatchling couldn't be created: There is something in the way already.");
        new EffectChain(_context, Scatter, [tile], CoreTestData.Uee, initiator).Last.RefusalToTell(refusal).Should()
            .BeNull("a doodad left out (e.g. where one that can't stack lies, as Pyre's flames) is no news");
    }

    [Fact]
    public void ModifyPlayer_ShouldTellThatThePlayerLost()
    {
        var initiator = Place(CoreTestData.Revelators, 0, 0);
        var lost = new List<Player>();
        _context.GameLost += lost.Add;

        var chain = new EffectChain(_context, Lose, [initiator], CoreTestData.Revelators, initiator);
        chain.ValidateLast().IsValid.Should().BeTrue();
        chain.ExecuteLast();

        lost.Should().Equal(CoreTestData.Revelators);
    }

    [Fact]
    public void Execute_ShouldDoNothing_WithoutValidation()
    {
        var attacker = Place(CoreTestData.Uee, 0, 0);
        var target = Place(CoreTestData.Revelators, 1, 0);

        new EffectChain(_context, Hit, [target], CoreTestData.Uee, attacker).ExecuteLast();

        _host.Log.Should().BeEmpty();
    }

    [Fact]
    public void Heal_ShouldTargetTheInitiator_WhenItsLocationIsSelf()
    {
        var healer = Place(CoreTestData.Uee, 0, 0);

        var chain = new EffectChain(_context, Mend, [], CoreTestData.Uee, healer);
        chain.ValidateLast();
        chain.ExecuteLast();

        _host.Log.Should().Equal("heal 2 1");
    }

    [Fact]
    public void Search_ShouldRunItsEffectsOnFilteredEntitiesAround_ContinuingTheChain()
    {
        var caster = Place(CoreTestData.Uee, 4, 4);
        var enemyNear = Place(CoreTestData.Revelators, 5, 4);
        Place(CoreTestData.Uee, 4, 5);
        Place(CoreTestData.Revelators, 8, 8);
        Place(CoreTestData.Revelators, 3, 4).Lifecycle.ForceCandidate(); // only its player's peer has it

        var chain = new EffectChain(_context, Burst, [], CoreTestData.Uee, caster);
        chain.ValidateLast();
        chain.ExecuteLast();

        chain.Last.FoundTargets.Should().Equal(enemyNear);
        _host.Log.Should().Equal(
            "damage 3 to 2 from 1 sim False",
            "behaviours test-marked on 2 origin 1");
    }

    [Fact]
    public void Chain_ShouldExposeOriginAndSource_AndResolveAmountTargetsFromIt()
    {
        var origin = Place(CoreTestData.Uee, 0, 0);
        var source = Place(CoreTestData.Uee, 1, 0);
        var target = Place(CoreTestData.Revelators, 2, 0);

        var first = new EffectChain(_context, Mend, [], CoreTestData.Uee, origin);
        var second = new EffectChain(first, Hit, [target], CoreTestData.Uee, source);

        ((IEffectHistory)second).OriginEntityOrNull.Should().Be(origin);
        second.SourceEntityOrNull.Should().Be(origin);
        second.StatsAt(source, target)(Location.Entity).Should().BeSameAs(target.Stats);
        second.StatsAt(source, target)(Location.Self).Should().BeSameAs(source.Stats);
        second.StatsAt(source, target)(Location.Origin).Should().BeSameAs(origin.Stats);
    }

    [Fact]
    public void AppliedChain_ShouldSeeWhoAppliedIt_AsItsSource()
    {
        var origin = Place(CoreTestData.Uee, 0, 0);
        var source = Place(CoreTestData.Uee, 1, 0);
        var target = Place(CoreTestData.Revelators, 2, 0);
        var first = new EffectChain(_context, Mend, [], CoreTestData.Uee, origin);
        var second = new EffectChain(first, Hit, [target], CoreTestData.Uee, source);

        var appliedByFirst = new AppliedEffectChain(first);
        var appliedBySecond = new AppliedEffectChain(second);

        appliedByFirst.SourceEntityOrNull.Should().Be(origin, "the first effect's initiator applied it");
        appliedBySecond.SourceEntityOrNull.Should().Be(source);
        appliedBySecond.OriginEntityOrNull.Should().Be(origin);
        appliedBySecond.StatsAt(null, target)(Location.Source).Should().BeSameAs(source.Stats);
    }
}
