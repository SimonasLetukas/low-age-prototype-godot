using FluentAssertions;
using LowAgeCommon;
using MultipurposePathfinding;

namespace LowAgeTests.Core;

/// <summary>
/// Core validation, filters and triggers over core targets.
/// </summary>
public class LogicTests
{
    private static readonly Data.Buff Buff = new(new BehaviourId("test-buff"), "", "");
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
    public void ValidatorFilters_ShouldNarrowWhatItsConditionsLookAt_AndFailItWhenTheyAcceptNone()
    {
        var unfinishedEnemy = Unit(CoreTestData.Revelators, completed: false);
        var own = Unit(CoreTestData.Uee);
        ValidationHandler Filtered(params IFilterItem[] filters) => ValidationHandler.Validate(
            [new Validator([new Condition(ConditionFlag.TargetIsCompleted)], filters)], _resources, _research, Content);

        Filtered().With(CoreTestData.Uee).With(new History(), _ => null).With([unfinishedEnemy, own]).Handle().IsValid
            .Should().BeFalse("without filters its condition looks at every target");
        Filtered(new SpecificFlag(FilterFlag.Player)).With(CoreTestData.Uee).With(new History(), _ => null)
            .With([unfinishedEnemy, own]).Handle().IsValid.Should().BeTrue("it looks only at the player's own");
        Filtered(new SpecificFlag(FilterFlag.Structure)).With(CoreTestData.Uee).With(new History(), _ => null)
            .With([unfinishedEnemy, own]).Handle().Message.Should().Be("No target passes the validator's filters.");
        Filtered(new SpecificFlag(FilterFlag.Player)).With([own]).Handle().IsValid.Should()
            .BeFalse("without a player and a chain its filters can't be judged");
        ValidationHandler.Validate([new Validator(
                    [new BehaviourCondition(ConditionFlag.DoesNotExist, Buff.Id, behaviourOwner: Location.Self)],
                    [new SpecificFlag(FilterFlag.Player)])], _resources, _research, Content)
            .WithInitiator(own).With(CoreTestData.Uee).With(new History(), _ => null).Handle().Message.Should()
            .Be("No target passes the validator's filters.", "with no targets, even a condition looking elsewhere");
    }

    [Fact]
    public void TargetIsDifferentTypeThanOrigin_ShouldPassOnlyForEntitiesOfAnotherBlueprintThanTheOrigin()
    {
        var origin = Unit(CoreTestData.Uee);
        var sameKind = Unit(CoreTestData.Revelators);
        var otherKind = new LowAgeCore.Unit(TestBlueprints.Unit("test-other"), CoreTestData.Uee, Guid.NewGuid());
        ValidationHandler Different() => Validate(new Condition(ConditionFlag.TargetIsDifferentTypeThanOrigin))
            .With(new History { OriginEntityOrNull = origin }, _ => null);

        Different().With([otherKind]).Handle().IsValid.Should().BeTrue();
        Different().With([sameKind]).Handle().Message.Should().Be("Target is of the same type as the origin.");
        Different().With([otherKind, sameKind]).Handle().IsValid.Should().BeFalse("every target must be of another kind");
        Validate(new Condition(ConditionFlag.TargetIsDifferentTypeThanOrigin)).With([otherKind]).Handle().IsValid
            .Should().BeFalse("without a chain there is no origin");
    }

    [Fact]
    public void AnAttackTrigger_ShouldBeValidatedOnTheAttacker_InPlaceOfItsOwnTargets()
    {
        var owner = Unit(CoreTestData.Uee);
        var trigger = new Trigger(Event.EntityIsAttacked,
            [new Validator([new Condition(ConditionFlag.TargetIsCompleted)], [new SpecificFlag(FilterFlag.Enemy)])]);
        var handler = TriggerHandler.Setup(trigger, ValidationHandler
                .Validate(trigger.Validators, _resources, _research, Content).WithInitiator(owner))
            .With(owner.Player).With([owner]).With(new History(), _ => null);

        handler.WouldFireOnAttackBy(Unit(CoreTestData.Revelators)).Should().BeTrue("an enemy attacks it");
        handler.WouldFireOnAttackBy(Unit(CoreTestData.Uee)).Should().BeFalse("its filters take its enemies only");
        handler.WouldFireOnAttackBy(Unit(CoreTestData.Revelators, completed: false)).Should()
            .BeFalse("its condition looks at the attacker");
        TriggerHandler.Setup(new Trigger(Event.EntityStartedAction), NoValidators())
            .WouldFireOnAttackBy(Unit(CoreTestData.Revelators)).Should().BeFalse("it listens to something else");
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
        phaseTrigger.Triggered += _ => log.Add("phase");
        destroyTrigger.Triggered += _ => log.Add("destroyed");

        phaseTrigger.OnPhaseStarted(TurnPhase.Action);
        phaseTrigger.OnPhaseStarted(TurnPhase.Planning);
        destroyTrigger.OnEntityDestroyed(other);
        destroyTrigger.OnEntityDestroyed(origin);

        log.Should().Equal("phase", "destroyed");
    }

    [Fact]
    public void AGameEventTrigger_ShouldFireOnceEachTimeItsValidatorsComeToPass_OnItsTargetsAsTheyAreThen()
    {
        var grid = new TileGrid(new Vector2Int(2, 1), TestContent.DefaultTiles);
        var grass = grid.AddGroundTile(Vector2Int.Zero, TileId.Grass);
        var marsh = grid.AddGroundTile(new Vector2Int(1, 0), TileId.Marsh);
        var standingOn = grass;
        var trigger = new Trigger(Event.GameEventApplied,
            [new Validator([new TileCondition(ConditionFlag.Exists, TileId.Marsh)])]);
        var handler = TriggerHandler.Setup(trigger,
                ValidationHandler.Validate(trigger.Validators, _resources, _research, Content))
            .With(() => [standingOn]);
        var fired = 0;
        handler.Triggered += _ => fired++;

        handler.OnGameEventApplied();
        fired.Should().Be(0, "on grass");
        standingOn = marsh;
        handler.OnGameEventApplied();
        fired.Should().Be(1, "its targets as they are now: on marsh");
        handler.OnGameEventApplied();
        fired.Should().Be(1, "not again while they keep passing");
        standingOn = grass;
        handler.OnGameEventApplied();
        standingOn = marsh;
        handler.OnGameEventApplied();
        fired.Should().Be(2, "again once they came to pass again");
    }
}
