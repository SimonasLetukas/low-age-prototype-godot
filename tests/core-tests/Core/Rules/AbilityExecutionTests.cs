using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core.Rules;

using Game = LowAgeCore.Game;

/// <summary>
/// Executing abilities and requesting their execution through the game.
/// </summary>
public class AbilityExecutionTests : GameTestBed
{
    [Fact]
    public void AbilityExecution_ShouldExecuteTheFocus_AndAcknowledgeIt()
    {
        var unit = PlacedUnit(CoreTestData.Uee);
        var requestId = Guid.NewGuid();
        Sut.EventRequested += gameEvent => Host.Log.Add($"sent {gameEvent.GetType().Name}");

        Sut.Apply(new AbilityExecutionRequestedEvent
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
        }, Host);
        Host.Log.Should().Equal([$"sent {nameof(AbilityExecutionCompletedEvent)}"],
            "an unknown ability is skipped, but acknowledged (the server waits for every peer)");
        Host.Log.Clear();

        unit.PopulateAbilities(WithInstant.Abilities, Content, new AbilityServices
            {
                Resources = Sut.Resources, Research = Sut.Research, CurrentPhase = () => Sut.Turns.CurrentPhase,
                Effects = () => throw new InvalidOperationException("Not executed in this test."),
                Perspective = () => Sut.Perspective, LoadingSavedGame = () => false,
                TrackedEntitiesByPassive = new Dictionary<LowAgeCore.Passive, HashSet<LowAgeCore.Entity>>()
            });
        var ability = unit.Abilities.First(a => a is not LowAgeCore.Passive);
        Sut.Apply(new AbilityExecutionRequestedEvent
        {
            Id = requestId, SourceActorId = unit.InstanceId, AbilityId = ability.Blueprint.Id,
            // A focus of another type is ignored by the ability; the execution is still acknowledged
            Focus = new PassiveFocus { TargetEntities = [], TargetTiles = [], EffectToExecute = new EffectId("none") }
        }, Host);

        Host.Log.Should().Equal($"sent {nameof(AbilityExecutionCompletedEvent)}");
    }

    [Fact]
    public void AttachedAbility_ShouldRequestItsExecutionThroughTheGame()
    {
        var actor = (LowAgeCore.Actor)Sut.CreateEntity(WithPassive, CoreTestData.Uee, Guid.NewGuid(), []);
        var passive = actor.Abilities.OfType<LowAgeCore.Passive>().First();
        var requested = new List<IGameEvent>();
        Sut.EventRequested += requested.Add;
        var focus = new PassiveFocus { TargetEntities = [], TargetTiles = [], EffectToExecute = new EffectId("none") };

        passive.RequestExecution(focus);

        requested.Should().ContainSingle().Which.Should().BeOfType<AbilityExecutionRequestedEvent>()
            .Which.Should().Match<AbilityExecutionRequestedEvent>(e => e.SourceActorId == actor.InstanceId 
                && e.AbilityId.Equals(passive.Blueprint.Id) && e.Focus == focus);
    }
}
