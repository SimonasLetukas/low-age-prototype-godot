using System;

namespace LowAgeCore;

/// <summary>
/// A player's statistics for one turn (see <see cref="Metrics"/>); they are written in the order of the properties
/// (<see cref="MetricsFiles"/>), so new ones go to the end.
/// </summary>
public sealed class MetricsRow : IMetricsRecord
{
    public required int PlayerStableId { get; init; }
    public required int Turn { get; init; }
    public required string PlayerName { get; init; }
    public required string FactionId { get; init; }

    public int ResourcesScrapsSpent { get; set; }
    public int ResourcesMeleeWeaponsSpent { get; set; }
    public int ResourcesRangedWeaponsSpent { get; set; }
    public int ResourcesSpecialWeaponsSpent { get; set; }

    public int ResourcesScrapsGained { get; set; }
    public int ResourcesCelestiumGained { get; set; }
    public int ResourcesPopulationGained { get; set; }
    public int ResourcesMeleeWeaponsGained { get; set; }
    public int ResourcesRangedWeaponsGained { get; set; }
    public int ResourcesSpecialWeaponsGained { get; set; }
    public int ResourcesWeaponStorageGained { get; set; }
    public int ResourcesFaithGained { get; set; }

    public int ResourcesWeaponsSpaceRemaining { get; set; }

    public int NumberOfUnits { get; set; }
    public int UnitHpSum { get; set; }
    public int NumberOfStructures { get; set; }
    public int StructureHpSum { get; set; }

    public int RawMeleeDamageDone { get; set; }
    public int FinalMeleeDamageDone { get; set; }
    public int MeleeDamageReceived { get; set; }
    public int RawRangedDamageDone { get; set; }
    public int FinalRangedDamageDone { get; set; }
    public int RangedDamageReceived { get; set; }
    public int FinalPureDamageDone { get; set; }
    public int PureDamageReceived { get; set; }

    public int HealingDone { get; set; }
    public float MovedAmount { get; set; }
    public int KilledAmount { get; set; }
    public float InitiativeSumAtActionPhaseStart { get; set; }
    public int ActorsWithActionAtActionPhaseStart { get; set; }
    public int TilesVisibleStartOfTurn { get; set; }

    /// <summary>What the player hasn't spent when the turn ends.</summary>
    public int ResourcesScrapsUnspent { get; set; }

    /// <summary>
    /// What the player's fighters count in Scraps at the turn's start, less when hurt
    /// (<see cref="ScrapsWorth.WorthInAFight"/>).
    /// </summary>
    public int ArmyScraps { get; set; }

    /// <summary>Whether the computer plays for the player.</summary>
    public bool IsAi { get; set; }

    /// <summary>None in a row from before everything here was recorded.</summary>
    public string GameVersion { get; set; } = "";

    /// <summary>The content the game is played with (<see cref="Data.Blueprint.ComputeHash"/>); known by who writes the row.</summary>
    public string DataHash { get; set; } = "";

    /// <summary>The map's name; known by who writes the row.</summary>
    public string Map { get; set; } = "";

    /// <summary>When it was written, or the game saved that it comes from.</summary>
    public DateTimeOffset PlayedAtUtc { get; set; }
}
