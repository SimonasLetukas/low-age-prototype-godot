using System.Reflection;

namespace LowAgeAI;

/// <summary>
/// How likely the random bot (<see cref="RandomBot"/>) is to make each decision (each a probability between 0 and 1,
/// never 0 or 1, but for <see cref="Resign"/>). A choice among several options is a chain of probabilities: the first option's, then the next one's
/// if the first wasn't taken.
/// </summary>
public sealed record BotWeights
{
    // Planning phase
    /// <summary>An own actor (complete or not) is used in the planning phase at all.</summary>
    public double UseActor { get; init; } = 0.6;
    /// <summary>After using an ability, the actor tries another one (up to <see cref="MaximumAbilities"/>).</summary>
    public double AnotherAbility { get; init; } = 0.35;
    /// <summary>A candidate the player placed this planning phase is cancelled again.</summary>
    public double CancelOwnProgress { get; init; } = 0.05;
    /// <summary>An actor used is put to sleep (or more deeply, or woken), which cancels what it plans.</summary>
    public double Sleep { get; init; } = 0.03;

    // Building
    /// <summary>A builder helps building something of the player's (instead of placing something new).</summary>
    public double Help { get; init; } = 0.25;
    /// <summary>A builder helps building something nobody builds anymore (checked first).</summary>
    public double HelpWithoutHelpers { get; init; } = 0.6;
    /// <summary>A builder working on something stops (cancels its build).</summary>
    public double StopBuilding { get; init; } = 0.05;
    /// <summary>A placement is confirmed once a valid tile is found.</summary>
    public double ConfirmPlacement { get; init; } = 0.9;
    /// <summary>The preview is rotated before confirming.</summary>
    public double Rotate { get; init; } = 0.4;
    /// <summary>After a failed placement, another tile (and rotation) is tried instead of cancelling it.</summary>
    public double RetryPlacement { get; init; } = 0.4;

    // Targeting
    /// <summary>A picked toggle is switched (otherwise it is left as it is).</summary>
    public double SwitchToggle { get; init; } = 0.3;
    /// <summary>A targeted ability targets a random tile instead of a seen entity.</summary>
    public double TargetTile { get; init; } = 0.25;
    /// <summary>That tile is in the ability's reach, instead of anywhere on the map.</summary>
    public double TargetTileInReach { get; init; } = 0.6;
    /// <summary>The tile of an ability's second aim is in its area, instead of anywhere on the map.</summary>
    public double SecondAimInReach { get; init; } = 0.9;

    // Action phase
    /// <summary>The actor attacks a valid target when it has one (each attack it could make).</summary>
    public double Attack { get; init; } = 0.75;
    /// <summary>
    /// The actor attacks a random tile in its reach first, with an attack aimed at tiles (an ability standing in for it).
    /// </summary>
    public double AttackTile { get; init; } = 0.3;
    /// <summary>The actor tries to attack an entity of its own team (usually refused).</summary>
    public double AttackAlly { get; init; } = 0.02;
    /// <summary>The actor uses an action ability before moving (otherwise maybe after).</summary>
    public double AbilityBeforeMove { get; init; } = 0.25;
    /// <summary>The actor uses an action ability after moving.</summary>
    public double AbilityAfterMove { get; init; } = 0.35;
    /// <summary>A unit moves at all.</summary>
    public double Move { get; init; } = 0.85;
    /// <summary>A moving unit heads as close as it can to the nearest seen enemy (or where the enemy started).</summary>
    public double MoveToward { get; init; } = 0.6;
    /// <summary>Otherwise, it moves to a random tile next to a seen enemy (if it can reach one).</summary>
    public double MoveNextTo { get; init; } = 0.4;
    // Otherwise it moves to a random reachable tile.

    // Giving up
    /// <summary>The player gives up, at the end of a planning phase (0: never, so an opponent to play against doesn't).</summary>
    public double Resign { get; init; }

    /// <summary>Abilities an actor tries in one go at most.</summary>
    public int MaximumAbilities { get; init; } = 3;

    public static BotWeights Default { get; } = new();

    /// <summary>
    /// These weights, each varied at random: its odds (p / (1 − p)) multiplied by a factor between 1/spread and spread,
    /// so a probability never reaches 0 or 1.
    /// </summary>
    public BotWeights Vary(Random random, double spread = 3)
    {
        var varied = this with { };
        foreach (var property in Probabilities)
        {
            var p = (double)property.GetValue(this)!;
            var factor = Math.Exp((random.NextDouble() * 2 - 1) * Math.Log(spread));
            var odds = p / (1 - p) * factor;
            property.SetValue(varied, odds / (1 + odds));
        }

        return varied;
    }

    public override string ToString() => string.Join(", ", Probabilities
        .Select(property => $"{property.Name} {(double)property.GetValue(this)!:0.###}"));

    private static IEnumerable<PropertyInfo> Probabilities => typeof(BotWeights)
        .GetProperties(BindingFlags.Public | BindingFlags.Instance)
        .Where(property => property.PropertyType == typeof(double));
}
