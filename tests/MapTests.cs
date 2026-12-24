using FluentAssertions;

namespace LowAgeTests;

/// <summary>The map node as the game's <see cref="ITurnQueries"/>.</summary>
public class MapTests
{
    private static (Map Map, LowAgeCore.Game Game) Create()
    {
        var game = new LowAgeCore.Game(Core.TestContent.Default, [Core.CoreTestData.Uee], Core.CoreTestData.Uee);
        var map = new Map();
        map.SetGame(game);
        return (map, game);
    }

    [GodotFact]
    public void CurrentPhase_ShouldBePlanning_InTheFirstPlanningPhase()
    {
        var (sut, _) = Create();

        // The first planning phase starts with the game, without a phase-start notification
        sut.CurrentPhase.Should().Be(TurnPhase.Planning);

        sut.Free();
    }

    [GodotFact]
    public void CurrentPhase_ShouldFollowTheCoreTurnFlow()
    {
        var (sut, game) = Create();
        var seenAtPhaseStarts = new List<TurnPhase>();
        game.Turns.WhenPhaseStarted += (_, _) => seenAtPhaseStarts.Add(sut.CurrentPhase);

        // Turn 0 only initializes the game: its action phase starts and ends at once, then turn 1's planning starts
        game.Turns.HandleEvent(new ActionPhaseStartedEvent { Turn = 0 });

        seenAtPhaseStarts.Should().Equal(TurnPhase.Action, TurnPhase.Planning);
        sut.CurrentPhase.Should().Be(game.Turns.CurrentPhase);

        sut.Free();
    }
}
