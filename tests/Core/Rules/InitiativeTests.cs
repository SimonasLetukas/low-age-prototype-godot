using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core.Rules;

using Game = LowAgeCore.Game;

/// <summary>
/// The action phase's initiative order.
/// </summary>
[Collection(SharedRandomCollection.Name)]
public class InitiativeTests : GameTestBed
{
    [Fact]
    public void ActorsSortedByInitiative_ShouldSkipActorsWorkingOnPlanningAbilitiesThatConsumeTheAction()
    {
        var blueprint = WithInstant;
        List<LowAgeCore.Actor> actors = [];
        for (var i = 0; i < 2; i++)
        {
            var actor = (LowAgeCore.Actor)Sut.CreateEntity(blueprint, CoreTestData.Uee, Guid.NewGuid(), []);
            actor.Complete();
            actors.Add(actor);
        }
        var ability = actors[1].Abilities.FirstOrDefault() 
                      ?? throw new InvalidOperationException("The test unit needs an ability.");
        actors[1].AddWorkingOnAbility(ability, TurnPhase.Planning, true);

        Sut.Initiative.GetActorsSortedByInitiative().Should().Equal(actors[0]);
    }
}
