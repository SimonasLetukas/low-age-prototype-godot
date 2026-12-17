using FluentAssertions;
using LowAgeCommon;
using MultipurposePathfinding;

namespace LowAgeTests.Core;

/// <summary>
/// Core validation, filters and triggers over core targets.
/// </summary>
public class LogicTests
{
    private static readonly Data.Buff Buff = new(new BehaviourId("test-buff"), "", "", "");
    private static readonly Blueprint Content = new TestContent().With(Buff).Build();

    private readonly ResourceLedger _resources = new(Content, [CoreTestData.Uee, CoreTestData.Revelators]);
    private readonly ResearchState _research = new(Content, [CoreTestData.Uee, CoreTestData.Revelators]);

    private sealed class History : IEffectHistory
    {
        public Player LastInitiatorPlayer { get; init; } = CoreTestData.Uee;
        public IList<ITarget> LastFoundTargets { get; init; } = [];
        public LowAgeCore.Entity? SourceEntityOrNull { get; init; }
        public LowAgeCore.Entity? OriginEntityOrNull { get; init; }
    }

    private ValidationHandler Validate(params Condition[] conditions) =>
        ValidationHandler.Validate([new Validator(conditions)], _resources, _research, Content);

    private ValidationHandler NoValidators() =>
        ValidationHandler.Validate([], _resources, _research, Content);

    private static LowAgeCore.Unit Unit(Player player, bool completed = true)
    {
        var unit = new LowAgeCore.Unit(TestBlueprints.Unit(), player, Guid.NewGuid());
        if (completed)
        {
            unit.Lifecycle.ForceCandidate();
            unit.Lifecycle.MarkPlaced();
            unit.Lifecycle.MarkCompleted();
        }
        return unit;
    }

    private static LowAgeCore.Tile Tile(TileId id)
    {
        var grid = new TileGrid(Vector2Int.One, TestContent.DefaultTiles);
        var tile = grid.AddGroundTile(Vector2Int.Zero, id);
        grid.SetPoint(new Point { Id = 1, Position = Vector2Int.Zero, HighGroundAscensionLevel = 0, IsHighGround = false });
        return tile;
    }

    [Fact]
    public void BehaviourCondition_ShouldCountTheTargetsBehaviours()
    {
        var unit = Unit(CoreTestData.Uee);
        var buffId = Buff.Id;
        var buff = new LowAgeCore.Behaviour(Buff);

        Validate(new BehaviourCondition(ConditionFlag.Exists, buffId)).With([unit]).Handle().IsValid.Should().BeFalse();

        unit.AddBehaviour(buff);
        Validate(new BehaviourCondition(ConditionFlag.Exists, buffId)).With([unit]).Handle().IsValid.Should().BeTrue();
        Validate(new BehaviourCondition(ConditionFlag.DoesNotExist, buffId)).With([unit]).Handle().IsValid.Should().BeFalse();

        unit.RemoveBehaviour(buff);
        Validate(new BehaviourCondition(ConditionFlag.DoesNotExist, buffId)).With([unit]).Handle().IsValid.Should().BeTrue();
    }

    [Fact]
    public void Validators_ShouldPassWhenAnyConditionPasses_AndAllValidatorsPass()
    {
        var notCompleted = Unit(CoreTestData.Uee, completed: false);

        Validate(new Condition(ConditionFlag.TargetIsCompleted), new Condition(ConditionFlag.TargetIsLowGround))
            .With([notCompleted]).Handle().IsValid.Should().BeTrue("any condition of a validator is enough");

        ValidationHandler.Validate([
                new Validator([new Condition(ConditionFlag.TargetIsLowGround)]),
                new Validator([new Condition(ConditionFlag.TargetIsCompleted)])
            ], _resources, _research, Content)
            .With([notCompleted]).Handle().Message.Should().Be("Target is not yet completed.");
    }

    [Fact]
    public void TileAndOccupationConditions_ShouldLookAtTheTargetTiles()
    {
        var grass = Tile(TileId.Grass);

        Validate(new TileCondition(ConditionFlag.Exists, TileId.Grass)).With([grass]).Handle().IsValid.Should().BeTrue();
        Validate(new TileCondition(ConditionFlag.Exists, TileId.Marsh)).With([grass]).Handle().IsValid.Should().BeFalse();
        Validate(new Condition(ConditionFlag.TargetIsUnoccupied)).With([grass]).Handle().IsValid.Should().BeTrue();

        Validate(new Condition(ConditionFlag.TargetIsHighGround)).With([grass]).Handle().Message.Should()
            .Be("Target was not high ground.");

        var unit = Unit(CoreTestData.Uee);
        grass.Reservation = new Reservation { Tile = grass, For = unit, HoverTarget = unit };
        Validate(new Condition(ConditionFlag.TargetIsUnoccupied)).With([grass]).Handle().IsValid.Should()
            .BeFalse("it is held for an entity coming there");
        grass.Reservation = null;

        grass.AddOccupant(unit);
        Validate(new Condition(ConditionFlag.TargetIsUnoccupied)).With([grass]).Handle().IsValid.Should().BeFalse();
        Validate(new Condition(ConditionFlag.NoActorTargetsFound)).With([grass]).Handle().IsValid.Should().BeTrue();
    }

    [Fact]
    public void TargetIsHighGround_ShouldPassForAHighGroundTile_AndAUnitOnHighGround()
    {
        var grid = new TileGrid(Vector2Int.One, TestContent.DefaultTiles);
        grid.AddGroundTile(Vector2Int.Zero, TileId.Grass);
        grid.OnHighGroundPointCreated(new Point
        {
            Id = 2, Position = Vector2Int.Zero, HighGroundAscensionLevel = 100, IsHighGround = true
        });
        var high = grid.GetTile(Vector2Int.Zero, true)!;
        var unit = Unit(CoreTestData.Uee);

        Validate(new Condition(ConditionFlag.TargetIsHighGround)).With([high]).Handle().IsValid.Should().BeTrue();
        Validate(new Condition(ConditionFlag.TargetIsHighGround)).With([unit]).Handle().IsValid.Should().BeFalse();
        unit.IsOnHighGround = true;
        Validate(new Condition(ConditionFlag.TargetIsHighGround)).With([unit]).Handle().IsValid.Should().BeTrue();
    }

    [Fact]
    public void ResultValidator_ShouldUseTheSearchResult_AndFailWithoutAHistory()
    {
        var unit = Unit(CoreTestData.Uee);
        var validators = new List<Validator>
        {
            new ResultValidator(new EffectId("search"), [new Condition(ConditionFlag.NoActorTargetsFound)])
        };

        ValidationHandler.Validate(validators, _resources, _research, Content).Handle()
            .Message.Should().Be("Result could not be validated.");

        ValidationHandler.Validate(validators, _resources, _research, Content)
            .With(new History(), _ => null).Handle()
            .Message.Should().Be("Result could not be validated: incorrect configuration.");

        ValidationHandler.Validate(validators, _resources, _research, Content)
            .With(new History(), _ => [unit]).Handle().IsValid.Should().BeFalse("the search found an actor");
    }

    [Fact]
    public void Filters_ShouldSelectByFlags_FromTheInitiatorsPerspective()
    {
        var self = Unit(CoreTestData.Uee);
        var ally = Unit(CoreTestData.Uee);
        var enemy = Unit(CoreTestData.Revelators);
        var context = new FilterContext
        {
            Initiator = self, InitiatorPlayer = CoreTestData.Uee, Chain = new History { OriginEntityOrNull = enemy }
        };
        IList<ITarget> all = [self, ally, enemy];

        FilterEvaluator.Apply(all, [new SpecificFlag(FilterFlag.Enemy)], context).Should().Equal(enemy);
        FilterEvaluator.Apply(all, [new SpecificFlag(FilterFlag.Self)], context).Should().Equal(self);
        FilterEvaluator.Apply(all, [new SpecificFlag(FilterFlag.Origin)], context).Should().Equal(enemy);
        FilterEvaluator.Apply(all, [new SpecificFlag(FilterFlag.Unit)], context).Should().Equal(all);
        FilterEvaluator.Apply(all, [new SpecificFlag(FilterFlag.Structure)], context).Should().BeEmpty();
        FilterEvaluator.Matches(ally, [new SpecificFlag(FilterFlag.Player)], context).Should().BeTrue();
    }

    [Fact]
    public void Triggers_ShouldFireOnTheirPhase_AndOnTheOriginsDestruction_WhenValid()
    {
        var origin = Unit(CoreTestData.Uee);
        var other = Unit(CoreTestData.Uee);
        var phaseTrigger = TriggerHandler.Setup(new Trigger(Event.EntityStartedPlanningPhase), NoValidators());
        var destroyTrigger = TriggerHandler.Setup(new Trigger(Event.OriginIsDestroyed), NoValidators())
            .With(new History { OriginEntityOrNull = origin }, _ => null);
        var log = new List<string>();
        phaseTrigger.Triggered += () => log.Add("phase");
        destroyTrigger.Triggered += () => log.Add("destroyed");

        phaseTrigger.OnPhaseStarted(TurnPhase.Action);
        phaseTrigger.OnPhaseStarted(TurnPhase.Planning);
        destroyTrigger.OnEntityDestroyed(other);
        destroyTrigger.OnEntityDestroyed(origin);

        log.Should().Equal("phase", "destroyed");
    }
}
