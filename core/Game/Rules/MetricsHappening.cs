using System;

namespace LowAgeCore;

/// <summary>What is written per player and turn (<see cref="MetricsFiles"/>).</summary>
public interface IMetricsRecord
{
    int PlayerStableId { get; }
    int Turn { get; }
}

public enum MetricsHappeningKind
{
    /// <summary>The player placed it (a unit: its training started), or started the game with it (turn 0).</summary>
    Placed,

    /// <summary>One of the player's was upgraded; <see cref="MetricsHappening.Id"/> is the ability that did it.</summary>
    Upgraded,

    /// <summary>The player finished the research.</summary>
    Researched,

    /// <summary>One of the player's was destroyed, by <see cref="MetricsHappening.OtherId"/> if somebody did it.</summary>
    Lost,

    /// <summary>One of the player's hurt the other this turn; the amount is all of the turn's damage.</summary>
    Hit,

    /// <summary>The player lost the game.</summary>
    Defeated,

    /// <summary>The player lost the game by giving up.</summary>
    Resigned
}

/// <summary>
/// Something that happened to a player in a turn (see <see cref="Metrics"/>), beside the turn's numbers
/// (<see cref="MetricsRow"/>).
/// </summary>
public sealed class MetricsHappening : IMetricsRecord
{
    public required int PlayerStableId { get; init; }
    public required int Turn { get; init; }
    public required MetricsHappeningKind Kind { get; init; }

    /// <summary>What it is about, by the content's id.</summary>
    public string Id { get; init; } = "";
    public Guid InstanceId { get; init; }

    /// <summary>Where: the entity itself, or whom it hurt.</summary>
    public int X { get; init; }
    public int Y { get; init; }

    /// <summary>
    /// Placed or upgraded: its price in Scraps (0: nobody sells it). Lost: what it counted (<see cref="ScrapsWorth"/>). Hit:
    /// the damage.
    /// </summary>
    public int Amount { get; set; }

    public string OtherId { get; init; } = "";
    public Guid OtherInstanceId { get; init; }

    /// <summary>Whether the other one is an enemy's.</summary>
    public bool IsAgainstEnemy { get; init; }

    /// <summary>Whether the player saw the other one.</summary>
    public bool SawOther { get; init; }
}
